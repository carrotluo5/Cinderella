using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public sealed class RunningSession : IDisposable
    {
        public string ServerId { get; init; } = "";
        public int ProcessId { get; init; }
        public string ExecutablePath { get; init; } = "";
        public DateTime StartedAtUtc { get; init; }
        public MemoryMappedFile SharedMapping { get; init; }

        public void Dispose()
        {
            try { SharedMapping?.Dispose(); } catch { }
        }
    }

    public static class GameProcessService
    {
        private static readonly ConcurrentDictionary<string, RunningSession> Sessions = new(StringComparer.OrdinalIgnoreCase);

        public static event Action<string, bool> StatusChanged;
        public static event Action<string> AccountsChanged;
        public static event Action<string> PlaytimeChanged;

        static GameProcessService()
        {
            HeSdkAccountService.IsServerRunningProbe = IsRunning;
        }

        public static bool IsRunning(string serverId)
        {
            if (TryGetActiveSession(serverId, out _)) return true;
            return FindExternalProcessId(serverId) > 0;
        }

        public static (bool IsRunning, bool CanStop, int ProcessId) GetProcessState(string serverId)
        {
            if (TryGetActiveSession(serverId, out var session))
                return (true, true, session.ProcessId);

            var extPid = FindExternalProcessId(serverId);
            return extPid > 0 ? (true, true, extPid) : (false, false, 0);
        }

        public static async Task<ServerSummaryDto> LaunchAsync(string serverId, string accountId = null)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var cfg = ConfigStore.Load();
            var server = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"未找到区服配置：{def.DisplayName}");

            var inspected = SilverPalaceDiscoveryService.InspectConfigured(def, server.GameRootPath, server.LauncherRootPath);
            if (string.IsNullOrEmpty(inspected.ShippingExePath))
                throw new InvalidOperationException($"尚未找到{def.ShortLabel}游戏本体，请先在区服设置中绑定目录。");

            if (IsRunning(def.ServerId))
                throw new InvalidOperationException($"{def.ShortLabel}正在运行中，请勿重复启动。");

            // Apply selected account snapshot before starting either direct or official launcher.
            var appliedExplicit = false;
            if (!string.IsNullOrWhiteSpace(accountId) && server.AccountSwitchEnabled &&
                HeSdkAccountService.HasCompleteSnapshot(def.ServerId, accountId))
            {
                await HeSdkAccountService.ApplySnapshotAsync(def.ServerId, accountId, setAsDefault: true).ConfigureAwait(false);
                AccountsChanged?.Invoke(def.ServerId);
                appliedExplicit = true;
            }
            if (!appliedExplicit && def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
            {
                if (BilibiliAccountService.EnsureRestoredIfLiveMissing(def, server))
                    AccountsChanged?.Invoke(def.ServerId);
            }

            if (string.Equals(server.LaunchMode, "official", StringComparison.OrdinalIgnoreCase))
            {
                OpenOfficialLauncher(def.ServerId);
                return BuildServerSummary(def.ServerId);
            }

            if (string.IsNullOrEmpty(inspected.VersionedLauncherExePath))
            {
                LogHelper.LogWarn($"Versioned launcher exe missing for {def.ServerId}; falling back to official Launcher.exe.");
                OpenOfficialLauncher(def.ServerId);
                return BuildServerSummary(def.ServerId);
            }

            MemoryMappedFile mmf = null;
            try
            {
                using var constants = SilverPalaceHandshake.ExtractConstantsFromFile(
                    inspected.VersionedLauncherExePath, def.UpdaterPrefix);
                var udid = SilverPalaceHandshake.ResolveDeviceUdid(
                    def, server.DeviceUdidOverride, inspected.VersionedLauncherExePath);
                var mac = SilverPalaceHandshake.ResolveMacAddress();
                var handoff = SilverPalaceHandshake.BuildHandoff(
                    constants, inspected.GameRootPath, udid, def.SubPlatform, mac);

                mmf = MemoryMappedFile.CreateNew(handoff.MappingName, SilverPalaceHandshake.MappingSize);
                using (var accessor = mmf.CreateViewAccessor(0, SilverPalaceHandshake.MappingSize, MemoryMappedFileAccess.Write))
                {
                    var zero = new byte[SilverPalaceHandshake.MappingSize];
                    accessor.WriteArray(0, zero, 0, zero.Length);
                    var payloadBytes = Encoding.ASCII.GetBytes(handoff.SealedJsonBase64);
                    accessor.WriteArray(0, payloadBytes, 0, payloadBytes.Length);
                }

                var args = BuildLaunchArguments(handoff.KeyArgument, server.GraphicsApi, server.CustomLaunchArgs);
                var psi = new ProcessStartInfo
                {
                    FileName = inspected.ShippingExePath,
                    Arguments = args,
                    WorkingDirectory = Path.GetDirectoryName(inspected.ShippingExePath)!,
                    UseShellExecute = false
                };

                var proc = Process.Start(psi) ?? throw new InvalidOperationException("启动游戏进程失败。");
                var session = new RunningSession
                {
                    ServerId = def.ServerId,
                    ProcessId = proc.Id,
                    ExecutablePath = Path.GetFullPath(inspected.ShippingExePath),
                    StartedAtUtc = DateTime.UtcNow,
                    SharedMapping = mmf
                };
                mmf = null;

                Sessions[def.ServerId] = session;
                LogHelper.Log($"Direct-launched {def.ServerId} PID={proc.Id} env={constants.Env}");
                StatusChanged?.Invoke(def.ServerId, true);
                _ = MonitorProcessAsync(proc, session);
            }
            catch
            {
                mmf?.Dispose();
                throw;
            }

            return BuildServerSummary(def.ServerId);
        }

        public static void OpenOfficialLauncher(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var cfg = ConfigStore.Load();
            var server = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"未找到区服配置：{def.DisplayName}");

            var inspected = SilverPalaceDiscoveryService.InspectConfigured(def, server.GameRootPath, server.LauncherRootPath);
            if (string.IsNullOrEmpty(inspected.LauncherExePath))
                throw new InvalidOperationException($"未找到{def.ShortLabel}官方启动器 Launcher.exe，请在区服设置中指定。");

            Process.Start(new ProcessStartInfo
            {
                FileName = inspected.LauncherExePath,
                Arguments = "--from-shortcut",
                WorkingDirectory = Path.GetDirectoryName(inspected.LauncherExePath)!,
                UseShellExecute = true
            });
            LogHelper.Log($"Opened official launcher for {def.ServerId}: {inspected.LauncherExePath}");
        }

        public static async Task<bool> StopGameAsync(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var (_, _, pid) = GetProcessState(def.ServerId);
            if (pid <= 0) return false;

            try
            {
                using var proc = Process.GetProcessById(pid);
                if (proc.HasExited) return false;
                if (!VerifyProcessExecutable(proc, def.ServerId))
                    throw new InvalidOperationException("目标进程路径与当前区服游戏不一致，已取消结束操作。");

                proc.CloseMainWindow();
                var exited = await Task.Run(() => proc.WaitForExit(5000)).ConfigureAwait(false);
                if (!exited && !proc.HasExited)
                {
                    proc.Kill(entireProcessTree: false);
                    await Task.Run(() => proc.WaitForExit(3000)).ConfigureAwait(false);
                }
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public static List<ServerSummaryDto> BuildAllServerSummaries() =>
            ServerCatalog.All.Select(d => BuildServerSummary(d.ServerId)).ToList();

        public static ServerSummaryDto BuildServerSummary(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var cfg = ConfigStore.Load();
            var entry = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase))
                        ?? new ServerEntry { ServerId = def.ServerId, DisplayName = def.DisplayName };
            var info = SilverPalaceDiscoveryService.InspectConfigured(def, entry.GameRootPath, entry.LauncherRootPath);
            var (isRunning, canStop, pid) = GetProcessState(def.ServerId);
            var (mediaUrl, mediaType) = MediaService.DescribeCustomMedia(entry.CustomMediaPath);
            var pt = PlaytimeService.GetStats(def.ServerId, 7);

            return new ServerSummaryDto
            {
                ServerId = def.ServerId,
                DisplayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? def.DisplayName : entry.DisplayName,
                ShortLabel = def.ShortLabel,
                RegionCode = def.RegionCode,
                GameRootPath = info.GameRootPath,
                LauncherRootPath = info.LauncherRootPath,
                LauncherExePath = info.LauncherExePath,
                VersionedLauncherExePath = info.VersionedLauncherExePath,
                ShippingExePath = info.ShippingExePath,
                PackageVersion = info.Metadata.PackageVersion,
                HotfixVersion = info.Metadata.HotfixVersion,
                GameRegion = info.Metadata.Region,
                GameEnvironment = info.Metadata.Environment,
                InstallDate = info.Metadata.InstallDate,
                LaunchMode = entry.LaunchMode,
                GraphicsApi = entry.GraphicsApi,
                CustomLaunchArgs = entry.CustomLaunchArgs,
                CustomMediaPath = entry.CustomMediaPath,
                CustomMediaUrl = mediaUrl,
                CustomMediaType = mediaType,
                AccountSwitchEnabled = entry.AccountSwitchEnabled,
                DefaultAccountId = entry.DefaultAccountId,
                DeviceUdidOverride = entry.DeviceUdidOverride,
                IsInstalled = !string.IsNullOrEmpty(info.ShippingExePath),
                HasOfficialLauncher = !string.IsNullOrEmpty(info.LauncherExePath),
                IsRunning = isRunning,
                CanStop = canStop,
                ProcessId = pid,
                TotalPlaytimeHours = Math.Round(pt.TotalSeconds / 3600.0, 1),
                WeekPlaytimeHours = Math.Round(pt.WeekSeconds / 3600.0, 1),
                TodayPlaytimeHours = Math.Round(pt.TodaySeconds / 3600.0, 1)
            };
        }

        private static string BuildLaunchArguments(string keyArg, string graphicsApi, string customArgs)
        {
            var parts = new List<string> { "SilverPalace", $"-Key={keyArg}" };
            if (string.Equals(graphicsApi, "dx11", StringComparison.OrdinalIgnoreCase)) parts.Add("-dx11");
            else if (string.Equals(graphicsApi, "dx12", StringComparison.OrdinalIgnoreCase)) parts.Add("-dx12");
            if (!string.IsNullOrWhiteSpace(customArgs)) parts.Add(customArgs.Trim());
            return string.Join(' ', parts);
        }

        private static async Task MonitorProcessAsync(Process proc, RunningSession session)
        {
            using (proc)
            {
                try
                {
                    await proc.WaitForExitAsync().ConfigureAwait(false);
                }
                catch { }
                finally
                {
                    var elapsed = Math.Max(0, (DateTime.UtcNow - session.StartedAtUtc).TotalSeconds);
                    if (elapsed >= 5)
                    {
                        PlaytimeService.AddSeconds(session.ServerId, elapsed);
                        PlaytimeChanged?.Invoke(session.ServerId);
                    }

                    if (Sessions.TryGetValue(session.ServerId, out var current) && ReferenceEquals(current, session))
                        Sessions.TryRemove(session.ServerId, out _);

                    session.Dispose();
                    LogHelper.Log($"Game exited: {session.ServerId} PID={session.ProcessId} elapsed={elapsed:F1}s");
                    StatusChanged?.Invoke(session.ServerId, false);

                    if (await HeSdkAccountService.TryAutoRefreshActiveSlotAsync(session.ServerId).ConfigureAwait(false))
                        AccountsChanged?.Invoke(session.ServerId);
                }
            }
        }

        private static bool TryGetActiveSession(string serverId, out RunningSession session)
        {
            session = null;
            if (!Sessions.TryGetValue(serverId, out var found)) return false;
            try
            {
                using var proc = Process.GetProcessById(found.ProcessId);
                if (!proc.HasExited)
                {
                    session = found;
                    return true;
                }
            }
            catch { }
            Sessions.TryRemove(serverId, out _);
            found.Dispose();
            return false;
        }

        private static int FindExternalProcessId(string serverId)
        {
            var cfg = ConfigStore.Load();
            var entry = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
            if (entry == null || string.IsNullOrWhiteSpace(entry.GameRootPath)) return 0;

            var expected = Path.GetFullPath(SilverPalaceDiscoveryService.GetShippingExePath(entry.GameRootPath));
            var procs = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ServerCatalog.ShippingExeName));
            try
            {
                foreach (var p in procs)
                {
                    try
                    {
                        var path = p.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(path) && string.Equals(Path.GetFullPath(path), expected, StringComparison.OrdinalIgnoreCase))
                            return p.Id;
                    }
                    catch { }
                }
            }
            finally
            {
                foreach (var p in procs) p.Dispose();
            }
            return 0;
        }

        private static bool VerifyProcessExecutable(Process proc, string serverId)
        {
            var cfg = ConfigStore.Load();
            var entry = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
            if (entry == null || string.IsNullOrWhiteSpace(entry.GameRootPath)) return false;
            var expected = Path.GetFullPath(SilverPalaceDiscoveryService.GetShippingExePath(entry.GameRootPath));
            try
            {
                var actual = proc.MainModule?.FileName;
                return !string.IsNullOrEmpty(actual) && string.Equals(Path.GetFullPath(actual), expected, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}

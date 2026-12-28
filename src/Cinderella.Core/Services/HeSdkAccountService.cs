using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public static class HeSdkAccountService
    {
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> ServerLocks = new(StringComparer.OrdinalIgnoreCase);
        private static readonly string[] RequiredDataFiles = { "HeSDK", "HeSDK.crc", ".kv_mk.bin" };
        private static readonly string[] OptionalDataFiles = { ".migration_v1.done" };
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        public static Func<string, bool> IsServerRunningProbe { get; set; } = _ => false;

        public static AccountStateDto GetState(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var cfg = ConfigStore.Load();
            var server = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase));
            var enabled = server?.AccountSwitchEnabled ?? true;
            var defaultId = server?.DefaultAccountId ?? "";
            var slots = server?.Accounts ?? new List<AccountSlot>();

            HeSdkInspection inspection = new();
            if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
            {
                inspection = BilibiliAccountService.Inspect(def, server?.GameRootPath ?? "");
            }
            else if (server != null && !string.IsNullOrWhiteSpace(server.GameRootPath))
            {
                inspection = HeSdkInspector.Inspect(SilverPalaceDiscoveryService.GetHeSdkDir(def, server.GameRootPath));
            }

            var activeUidHash = inspection.ActiveAccount?.SdkUidHash ?? "";
            var activeSlotId = "";
            var slotByUid = slots
                .Where(s => !string.IsNullOrEmpty(s.SdkUidHash))
                .GroupBy(s => s.SdkUidHash, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

            var accountDtos = new List<AccountInfoDto>(slots.Count);
            foreach (var slot in slots)
            {
                var hasSnapshot = HasCompleteSnapshot(def.ServerId, slot.Id);
                var isActiveNow = !string.IsNullOrEmpty(activeUidHash) &&
                                  string.Equals(slot.SdkUidHash, activeUidHash, StringComparison.OrdinalIgnoreCase);
                if (isActiveNow && string.IsNullOrEmpty(activeSlotId))
                    activeSlotId = slot.Id;

                accountDtos.Add(new AccountInfoDto
                {
                    Id = slot.Id,
                    Remark = slot.Remark,
                    Enabled = slot.Enabled,
                    IsDefault = string.Equals(slot.Id, defaultId, StringComparison.Ordinal),
                    IsActiveNow = isActiveNow,
                    HasSnapshot = hasSnapshot,
                    SdkUidHash = slot.SdkUidHash,
                    Nickname = slot.Nickname,
                    ChannelName = slot.ChannelName,
                    GameServerId = slot.GameServerId,
                    RoleId = slot.RoleId,
                    UserLoginTime = slot.UserLoginTime,
                    ExpireTime = slot.ExpireTime,
                    IsExpired = slot.ExpireTime > 0 && slot.ExpireTime <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    LastCapturedAt = slot.LastCapturedAt
                });
            }

            DetectedHeSdkAccountDto activeDto = null;
            if (inspection.ActiveAccount != null)
            {
                slotByUid.TryGetValue(inspection.ActiveAccount.SdkUidHash, out var matchedId);
                activeDto = inspection.ActiveAccount.ToDto(matchedId ?? "");
            }

            var cachedDtos = inspection.CachedAccounts
                .Select(c =>
                {
                    slotByUid.TryGetValue(c.SdkUidHash, out var matchedId);
                    return c.ToDto(matchedId ?? "");
                })
                .ToList();

            return new AccountStateDto
            {
                ServerId = def.ServerId,
                Enabled = enabled,
                SdkDirExists = inspection.SdkDirExists,
                HasMasterKey = inspection.HasMasterKey,
                IsGameRunning = IsServerRunningProbe(def.ServerId),
                DefaultAccountId = defaultId,
                ActiveSlotId = activeSlotId,
                InspectionError = inspection.Error,
                ActiveDetected = activeDto,
                CachedDetected = cachedDtos,
                Accounts = accountDtos
            };
        }

        public static AccountStateDto AddSlot(string serverId, string remark)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var trimmed = (remark ?? "").Trim();
            if (string.IsNullOrEmpty(trimmed))
                throw new ArgumentException("账号备注不能为空。", nameof(remark));

            ConfigStore.Update(cfg =>
            {
                var server = RequireServer(cfg, def);
                var id = GenerateSlotId(server.Accounts);
                server.Accounts.Add(new AccountSlot { Id = id, Remark = trimmed, Enabled = true });
                if (string.IsNullOrEmpty(server.DefaultAccountId))
                    server.DefaultAccountId = id;
            });

            return GetState(def.ServerId);
        }

        public static AccountStateDto RenameSlot(string serverId, string accountId, string newRemark)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var trimmed = (newRemark ?? "").Trim();
            if (string.IsNullOrEmpty(trimmed))
                throw new ArgumentException("账号备注不能为空。", nameof(newRemark));

            ConfigStore.Update(cfg =>
            {
                var slot = RequireSlot(RequireServer(cfg, def), accountId);
                slot.Remark = trimmed;
            });
            return GetState(def.ServerId);
        }

        public static AccountStateDto SetEnabled(string serverId, string accountId, bool enabled)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ConfigStore.Update(cfg =>
            {
                var slot = RequireSlot(RequireServer(cfg, def), accountId);
                slot.Enabled = enabled;
            });
            return GetState(def.ServerId);
        }

        public static AccountStateDto SetDefault(string serverId, string accountId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ConfigStore.Update(cfg =>
            {
                var server = RequireServer(cfg, def);
                _ = RequireSlot(server, accountId);
                server.DefaultAccountId = accountId;
            });
            return GetState(def.ServerId);
        }

        public static AccountStateDto Reorder(string serverId, IReadOnlyList<string> orderedIds)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ConfigStore.Update(cfg =>
            {
                var server = RequireServer(cfg, def);
                var map = server.Accounts.ToDictionary(a => a.Id, StringComparer.Ordinal);
                var reordered = new List<AccountSlot>(server.Accounts.Count);
                foreach (var id in orderedIds ?? Array.Empty<string>())
                {
                    if (map.Remove(id, out var item)) reordered.Add(item);
                }
                reordered.AddRange(map.Values);
                server.Accounts = reordered;
            });
            return GetState(def.ServerId);
        }

        public static AccountStateDto DeleteSlot(string serverId, string accountId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ValidateSlotId(accountId);

            ConfigStore.Update(cfg =>
            {
                var server = RequireServer(cfg, def);
                server.Accounts.RemoveAll(a => string.Equals(a.Id, accountId, StringComparison.Ordinal));
                if (string.Equals(server.DefaultAccountId, accountId, StringComparison.Ordinal))
                    server.DefaultAccountId = server.Accounts.FirstOrDefault()?.Id ?? "";
            });

            var slotDir = GetSlotDirectory(def.ServerId, accountId);
            if (Directory.Exists(slotDir))
            {
                try { Directory.Delete(slotDir, true); }
                catch (Exception ex) { LogHelper.LogError(ex, $"DeleteAccountSlot({def.ServerId}/{accountId})"); }
            }

            return GetState(def.ServerId);
        }

        public static async Task<AccountStateDto> ImportActiveAccountAsync(string serverId, string customRemark = null)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var sem = GetLock(def.ServerId);
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                var cfg = ConfigStore.Load();
                var server = RequireServer(cfg, def);
                var inspection = InspectForServer(def, server.GameRootPath, requireLiveExists: true);
                if (inspection.ActiveAccount == null)
                    throw new InvalidOperationException(
                        def.AccountProvider == AccountProviderKind.BilibiliPcSdk
                            ? "当前 B 服客户端没有检测到已登录的 Bilibili 活跃账号。"
                            : "当前游戏客户端没有检测到已登录的 HeSDK 活跃账号（onekey）。");

                var active = inspection.ActiveAccount;
                var remark = (customRemark ?? "").Trim();
                if (string.IsNullOrEmpty(remark))
                {
                    remark = !string.IsNullOrWhiteSpace(active.Nickname)
                        ? active.Nickname
                        : $"{FormatChannel(active.ChannelName)}-{active.SdkUidHash[..Math.Min(6, active.SdkUidHash.Length)]}";
                }

                string targetSlotId = null;
                ConfigStore.Update(c =>
                {
                    var s = RequireServer(c, def);
                    var existing = s.Accounts.FirstOrDefault(a =>
                        !string.IsNullOrEmpty(a.SdkUidHash) &&
                        string.Equals(a.SdkUidHash, active.SdkUidHash, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        targetSlotId = existing.Id;
                        if (!string.IsNullOrWhiteSpace(customRemark)) existing.Remark = remark;
                    }
                    else
                    {
                        targetSlotId = GenerateSlotId(s.Accounts);
                        s.Accounts.Add(new AccountSlot { Id = targetSlotId, Remark = remark, Enabled = true });
                        if (string.IsNullOrEmpty(s.DefaultAccountId))
                            s.DefaultAccountId = targetSlotId;
                    }
                });

                await Task.Run(() => CaptureSnapshotUnlocked(def, server.GameRootPath, targetSlotId, active)).ConfigureAwait(false);
                LogHelper.Log($"Imported active account into {def.ServerId}/{targetSlotId} (provider={def.AccountProvider}, uidHash={active.SdkUidHash}).");
                return GetState(def.ServerId);
            }
            finally
            {
                sem.Release();
            }
        }

        public static async Task<AccountStateDto> BackupCurrentToSlotAsync(string serverId, string accountId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ValidateSlotId(accountId);
            var sem = GetLock(def.ServerId);
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                var cfg = ConfigStore.Load();
                var server = RequireServer(cfg, def);
                _ = RequireSlot(server, accountId);

                var inspection = InspectForServer(def, server.GameRootPath, requireLiveExists: true);
                if (inspection.ActiveAccount == null)
                    throw new InvalidOperationException("当前游戏客户端尚未检测到有效登录态，请先登录账号后再记录。");

                await Task.Run(() => CaptureSnapshotUnlocked(def, server.GameRootPath, accountId, inspection.ActiveAccount)).ConfigureAwait(false);
                LogHelper.Log($"Backed up current account state to {def.ServerId}/{accountId} (provider={def.AccountProvider}, uidHash={inspection.ActiveAccount.SdkUidHash}).");
                return GetState(def.ServerId);
            }
            finally
            {
                sem.Release();
            }
        }

        public static async Task<AccountStateDto> ApplySnapshotAsync(string serverId, string accountId, bool setAsDefault = true)
        {
            var def = ServerCatalog.GetRequired(serverId);
            ValidateSlotId(accountId);
            var sem = GetLock(def.ServerId);
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                EnsureGameClosed(def);
                var cfg = ConfigStore.Load();
                var server = RequireServer(cfg, def);
                _ = RequireSlot(server, accountId);

                var slotDir = GetSlotDirectory(def.ServerId, accountId);
                if (!HasCompleteSnapshot(def.ServerId, accountId))
                    throw new InvalidOperationException("该账号槽位尚未保存完整的登录凭证快照。");

                await Task.Run(() =>
                {
                    if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
                    {
                        TryRefreshOutgoingSlotUnlocked(def, server, excludeSlotId: accountId);
                        BilibiliAccountService.SwapLiveCacheFromSlot(def, slotDir);
                    }
                    else
                    {
                        var heSdkDir = RequireLiveHeSdkDir(def);
                        TryRefreshOutgoingSlotUnlocked(def, server, excludeSlotId: accountId);
                        SwapLiveHeSdkDirectory(heSdkDir, slotDir);
                    }
                }).ConfigureAwait(false);

                if (setAsDefault)
                {
                    ConfigStore.Update(c => RequireServer(c, def).DefaultAccountId = accountId);
                }

                LogHelper.Log($"Applied account snapshot {def.ServerId}/{accountId} (provider={def.AccountProvider}).");
                return GetState(def.ServerId);
            }
            finally
            {
                sem.Release();
            }
        }

        public static async Task<AccountStateDto> PrepareNewAccountLoginAsync(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var sem = GetLock(def.ServerId);
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                EnsureGameClosed(def);
                var cfg = ConfigStore.Load();
                var server = RequireServer(cfg, def);

                await Task.Run(() =>
                {
                    // Safety backup before clearing so tokens are never lost accidentally.
                    TryRefreshOutgoingSlotUnlocked(def, server, excludeSlotId: null);
                    var safetyDir = Path.Combine(GetServerAccountsRoot(def.ServerId), "_last_before_clear");
                    if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
                    {
                        BilibiliAccountService.ClearLiveForNewLogin(def, safetyDir);
                    }
                    else
                    {
                        var heSdkDir = RequireLiveHeSdkDir(def);
                        CopyLiveToFolderAtomic(heSdkDir, safetyDir, metadata: null);

                        var dataDir = Path.Combine(heSdkDir, "Data");
                        foreach (var name in new[] { "HeSDK", "HeSDK.crc" })
                        {
                            var p = Path.Combine(dataDir, name);
                            if (File.Exists(p)) File.Delete(p);
                        }

                        var userDataDir = Path.Combine(heSdkDir, "UserData");
                        if (Directory.Exists(userDataDir))
                        {
                            foreach (var u in Directory.GetFiles(userDataDir, "*.u"))
                            {
                                File.Delete(u);
                            }
                        }
                    }
                }).ConfigureAwait(false);

                LogHelper.Log($"Cleared active login files for {def.ServerId} (provider={def.AccountProvider}, safety copy saved to _last_before_clear).");
                return GetState(def.ServerId);
            }
            finally
            {
                sem.Release();
            }
        }

        public static async Task<bool> TryAutoRefreshActiveSlotAsync(string serverId)
        {
            var def = ServerCatalog.Find(serverId);
            if (def == null) return false;
            var sem = GetLock(def.ServerId);
            if (!await sem.WaitAsync(0).ConfigureAwait(false)) return false;
            try
            {
                if (IsServerRunningProbe(def.ServerId)) return false;
                var cfg = ConfigStore.Load();
                if (!cfg.Preferences.AutoRefreshAccountOnExit) return false;
                var server = cfg.Servers.FirstOrDefault(s => s.ServerId == def.ServerId);
                if (server == null) return false;
                if (def.AccountProvider != AccountProviderKind.BilibiliPcSdk && string.IsNullOrWhiteSpace(server.GameRootPath))
                    return false;

                var inspection = InspectForServer(def, server.GameRootPath, requireLiveExists: false);
                if (inspection.ActiveAccount == null) return false;

                var matched = server.Accounts.FirstOrDefault(a =>
                    !string.IsNullOrEmpty(a.SdkUidHash) &&
                    string.Equals(a.SdkUidHash, inspection.ActiveAccount.SdkUidHash, StringComparison.OrdinalIgnoreCase));
                if (matched == null) return false;

                await Task.Run(() => CaptureSnapshotUnlocked(def, server.GameRootPath, matched.Id, inspection.ActiveAccount)).ConfigureAwait(false);
                LogHelper.Log($"Auto-refreshed account snapshot on exit for {def.ServerId}/{matched.Id}.");
                return true;
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, $"TryAutoRefreshActiveSlot({serverId})");
                return false;
            }
            finally
            {
                sem.Release();
            }
        }

        public static string GetServerAccountsRoot(string serverId) =>
            Path.Combine(LauncherPaths.AccountsDir, serverId);

        public static string GetSlotDirectory(string serverId, string accountId) =>
            Path.Combine(GetServerAccountsRoot(serverId), accountId);

        public static bool HasCompleteSnapshot(string serverId, string accountId)
        {
            var def = ServerCatalog.Find(serverId);
            if (def?.AccountProvider == AccountProviderKind.BilibiliPcSdk)
                return BilibiliAccountService.HasCompleteSnapshot(def.ServerId, accountId);

            var dataDir = Path.Combine(GetSlotDirectory(serverId, accountId), "Data");
            return RequiredDataFiles.All(f =>
            {
                var p = Path.Combine(dataDir, f);
                return File.Exists(p) && new FileInfo(p).Length > 0;
            });
        }

        private static HeSdkInspection InspectForServer(ServerDefinition def, string gameRoot, bool requireLiveExists)
        {
            if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
            {
                if (requireLiveExists)
                {
                    var liveDir = BilibiliAccountService.GetLiveCacheDir(def);
                    if (!Directory.Exists(liveDir))
                        throw new InvalidOperationException($"找不到 B 服账号缓存目录：{liveDir}。请先启动并登录一次 B 服客户端。");
                }
                return BilibiliAccountService.Inspect(def, gameRoot ?? "");
            }

            var heSdkDir = requireLiveExists
                ? RequireLiveHeSdkDir(def)
                : SilverPalaceDiscoveryService.GetHeSdkDir(def, gameRoot);
            return HeSdkInspector.Inspect(heSdkDir);
        }

        private static void TryRefreshOutgoingSlotUnlocked(ServerDefinition def, ServerEntry server, string excludeSlotId)
        {
            try
            {
                var inspection = InspectForServer(def, server.GameRootPath, requireLiveExists: false);
                if (inspection.ActiveAccount == null) return;
                var match = server.Accounts.FirstOrDefault(a =>
                    !string.Equals(a.Id, excludeSlotId, StringComparison.Ordinal) &&
                    !string.IsNullOrEmpty(a.SdkUidHash) &&
                    string.Equals(a.SdkUidHash, inspection.ActiveAccount.SdkUidHash, StringComparison.OrdinalIgnoreCase));
                if (match == null) return;
                if (inspection.ActiveAccount.UserLoginTime >= match.UserLoginTime)
                    CaptureSnapshotUnlocked(def, server.GameRootPath, match.Id, inspection.ActiveAccount);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, $"RefreshOutgoingSlot({def.ServerId})");
            }
        }

        private static void CaptureSnapshotUnlocked(ServerDefinition def, string gameRoot, string accountId, HeSdkAccountRecord meta)
        {
            var slotDir = GetSlotDirectory(def.ServerId, accountId);
            var capturedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            var snapshotMeta = new
            {
                serverId = def.ServerId,
                accountId,
                sdkUidHash = meta.SdkUidHash,
                nickname = meta.Nickname,
                channelName = meta.ChannelName,
                gameServerId = meta.GameServerId,
                roleId = meta.RoleId,
                userLoginTime = meta.UserLoginTime,
                expireTime = meta.ExpireTime,
                capturedAt
            };

            if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
                BilibiliAccountService.CopyLiveToSlotAtomic(def, slotDir, snapshotMeta);
            else
                CopyLiveToFolderAtomic(SilverPalaceDiscoveryService.GetHeSdkDir(def, gameRoot), slotDir, snapshotMeta);

            ConfigStore.Update(cfg =>
            {
                var slot = RequireSlot(RequireServer(cfg, def), accountId);
                slot.HasSnapshot = true;
                slot.SdkUidHash = meta.SdkUidHash;
                slot.ChannelUid = meta.ChannelUid;
                slot.Nickname = meta.Nickname;
                slot.ChannelName = meta.ChannelName;
                slot.GameServerId = meta.GameServerId;
                slot.RoleId = meta.RoleId;
                slot.UserLoginTime = meta.UserLoginTime;
                slot.ExpireTime = meta.ExpireTime;
                slot.LastCapturedAt = capturedAt;
            });
        }

        private static void CopyLiveToFolderAtomic(string heSdkDir, string destinationDir, object metadata)
        {
            var parentDir = Path.GetDirectoryName(destinationDir)!;
            Directory.CreateDirectory(parentDir);

            var liveDataDir = Path.Combine(heSdkDir, "Data");
            foreach (var required in RequiredDataFiles)
            {
                var src = Path.Combine(liveDataDir, required);
                if (!File.Exists(src) || new FileInfo(src).Length == 0)
                    throw new InvalidOperationException($"缺少有效的登录文件：{required}");
            }

            var stagingDir = Path.Combine(parentDir, $".stage-{Guid.NewGuid():N}");
            var backupDir = Path.Combine(parentDir, $".bak-{Guid.NewGuid():N}");
            var preserveBackup = false;
            try
            {
                var stageDataDir = Path.Combine(stagingDir, "Data");
                Directory.CreateDirectory(stageDataDir);
                foreach (var file in RequiredDataFiles)
                    CopyFileShared(Path.Combine(liveDataDir, file), Path.Combine(stageDataDir, file));
                foreach (var file in OptionalDataFiles)
                {
                    var src = Path.Combine(liveDataDir, file);
                    if (File.Exists(src))
                        CopyFileShared(src, Path.Combine(stageDataDir, file));
                }

                var liveUserData = Path.Combine(heSdkDir, "UserData");
                if (Directory.Exists(liveUserData))
                {
                    var uFiles = Directory.GetFiles(liveUserData, "*.u");
                    if (uFiles.Length > 0)
                    {
                        var stageUserData = Path.Combine(stagingDir, "UserData");
                        Directory.CreateDirectory(stageUserData);
                        foreach (var u in uFiles)
                            CopyFileShared(u, Path.Combine(stageUserData, Path.GetFileName(u)));
                    }
                }

                if (metadata != null)
                {
                    File.WriteAllText(
                        Path.Combine(stagingDir, "snapshot.json"),
                        JsonSerializer.Serialize(metadata, JsonOptions),
                        new UTF8Encoding(false));
                }

                if (Directory.Exists(destinationDir))
                    Directory.Move(destinationDir, backupDir);
                try
                {
                    Directory.Move(stagingDir, destinationDir);
                }
                catch
                {
                    if (Directory.Exists(backupDir) && !Directory.Exists(destinationDir))
                    {
                        try { Directory.Move(backupDir, destinationDir); }
                        catch { preserveBackup = true; }
                    }
                    throw;
                }
            }
            finally
            {
                TryDeleteDirectory(stagingDir);
                if (!preserveBackup) TryDeleteDirectory(backupDir);
            }
        }

        private static void SwapLiveHeSdkDirectory(string heSdkDir, string slotDir)
        {
            var srcDataDir = Path.Combine(slotDir, "Data");
            var srcUserDataDir = Path.Combine(slotDir, "UserData");
            var liveDataDir = Path.Combine(heSdkDir, "Data");
            var liveUserDataDir = Path.Combine(heSdkDir, "UserData");
            Directory.CreateDirectory(liveDataDir);

            var opId = Guid.NewGuid().ToString("N");
            var stageRoot = Path.Combine(heSdkDir, $".cinderella-stage-{opId}");
            var backupRoot = Path.Combine(heSdkDir, $".cinderella-backup-{opId}");
            var preserveBackup = false;

            try
            {
                var stageData = Path.Combine(stageRoot, "Data");
                Directory.CreateDirectory(stageData);
                foreach (var file in RequiredDataFiles)
                    CopyFileShared(Path.Combine(srcDataDir, file), Path.Combine(stageData, file));
                foreach (var file in OptionalDataFiles)
                {
                    var src = Path.Combine(srcDataDir, file);
                    if (File.Exists(src))
                        CopyFileShared(src, Path.Combine(stageData, file));
                }

                var hasStagedUserData = false;
                if (Directory.Exists(srcUserDataDir))
                {
                    var uFiles = Directory.GetFiles(srcUserDataDir, "*.u");
                    if (uFiles.Length > 0)
                    {
                        hasStagedUserData = true;
                        var stageUserData = Path.Combine(stageRoot, "UserData");
                        Directory.CreateDirectory(stageUserData);
                        foreach (var u in uFiles)
                            CopyFileShared(u, Path.Combine(stageUserData, Path.GetFileName(u)));
                    }
                }

                // Back up existing live files.
                var bakData = Path.Combine(backupRoot, "Data");
                Directory.CreateDirectory(bakData);
                foreach (var name in RequiredDataFiles.Concat(OptionalDataFiles))
                {
                    var liveFile = Path.Combine(liveDataDir, name);
                    if (File.Exists(liveFile))
                        File.Move(liveFile, Path.Combine(bakData, name), overwrite: true);
                }
                if (Directory.Exists(liveUserDataDir))
                {
                    Directory.Move(liveUserDataDir, Path.Combine(backupRoot, "UserData"));
                }

                // Promote staged files into live directory, rolling back on any failure.
                try
                {
                    foreach (var file in Directory.GetFiles(stageData))
                        File.Move(file, Path.Combine(liveDataDir, Path.GetFileName(file)), overwrite: true);

                    if (hasStagedUserData)
                        Directory.Move(Path.Combine(stageRoot, "UserData"), liveUserDataDir);
                }
                catch
                {
                    try
                    {
                        foreach (var name in RequiredDataFiles.Concat(OptionalDataFiles))
                        {
                            var dst = Path.Combine(liveDataDir, name);
                            if (File.Exists(dst)) File.Delete(dst);
                            var bak = Path.Combine(bakData, name);
                            if (File.Exists(bak)) File.Move(bak, dst, overwrite: true);
                        }
                        if (Directory.Exists(liveUserDataDir)) Directory.Delete(liveUserDataDir, true);
                        var bakUser = Path.Combine(backupRoot, "UserData");
                        if (Directory.Exists(bakUser)) Directory.Move(bakUser, liveUserDataDir);
                    }
                    catch
                    {
                        preserveBackup = true;
                    }
                    throw;
                }
            }
            finally
            {
                TryDeleteDirectory(stageRoot);
                if (!preserveBackup) TryDeleteDirectory(backupRoot);
            }
        }

        private static void CopyFileShared(string source, string destination)
        {
            using var inStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var outStream = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 8192, FileOptions.WriteThrough);
            inStream.CopyTo(outStream);
            outStream.Flush(flushToDisk: true);
        }

        private static string RequireLiveHeSdkDir(ServerDefinition def)
        {
            var server = RequireServer(ConfigStore.Load(), def);
            if (string.IsNullOrWhiteSpace(server.GameRootPath))
                throw new InvalidOperationException($"尚未绑定{def.ShortLabel}游戏目录。");
            var dir = SilverPalaceDiscoveryService.GetHeSdkDir(def, server.GameRootPath);
            if (!Directory.Exists(dir))
                throw new InvalidOperationException($"找不到{def.ShortLabel}的 HeSDK 目录：{dir}。请先启动游戏一次。");
            return dir;
        }

        private static void EnsureGameClosed(ServerDefinition def)
        {
            if (IsServerRunningProbe(def.ServerId))
                throw new InvalidOperationException($"请先关闭正在运行的{def.ShortLabel}游戏客户端后再切换或清空账号。");
        }

        private static ServerEntry RequireServer(AppConfig cfg, ServerDefinition def)
        {
            var server = cfg.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase));
            if (server == null)
                throw new InvalidOperationException($"未找到区服配置：{def.DisplayName}");
            return server;
        }

        private static AccountSlot RequireSlot(ServerEntry server, string accountId)
        {
            ValidateSlotId(accountId);
            var slot = server.Accounts.FirstOrDefault(a => string.Equals(a.Id, accountId, StringComparison.Ordinal));
            if (slot == null)
                throw new InvalidOperationException("找不到指定的账号槽位。");
            return slot;
        }

        private static void ValidateSlotId(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId) || accountId is "." or ".." || accountId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("无效的账号 ID。", nameof(accountId));
        }

        private static string GenerateSlotId(ICollection<AccountSlot> existing)
        {
            var ids = existing.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
            var id = "A" + DateTime.UtcNow.Ticks.ToString()[^6..];
            while (ids.Contains(id))
                id = "A" + (DateTime.UtcNow.Ticks + Random.Shared.Next(1, 9999)).ToString()[^6..];
            return id;
        }

        private static SemaphoreSlim GetLock(string serverId) =>
            ServerLocks.GetOrAdd(serverId, _ => new SemaphoreSlim(1, 1));

        private static string FormatChannel(string ch) => ch?.ToLowerInvariant() switch
        {
            "mobile" => "官服手机",
            "bilibili" => "B站账号",
            "email" => "邮箱账号",
            _ => string.IsNullOrWhiteSpace(ch) ? "账号" : ch
        };

        private static void TryDeleteDirectory(string dir)
        {
            if (!Directory.Exists(dir)) return;
            try { Directory.Delete(dir, true); }
            catch { }
        }
    }
}

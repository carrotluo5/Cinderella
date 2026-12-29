using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class ServersBridgeHandler : IBridgeMethodHandler<BridgeExecutionContext>
    {
        public bool CanHandle(string method) =>
            method.StartsWith("servers.", StringComparison.Ordinal) ||
            method.StartsWith("playtime.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "servers.list":
                    return GameProcessService.BuildAllServerSummaries();

                case "servers.rescan":
                    return await Task.Run(() =>
                    {
                        SilverPalaceDiscoveryService.RescanAllServers();
                        return GameProcessService.BuildAllServerSummaries();
                    }).ConfigureAwait(false);

                case "servers.launch":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var accountId = BridgeArgReader.GetString(args, "accountId");
                    var summary = await GameProcessService.LaunchAsync(serverId, accountId).ConfigureAwait(false);
                    var prefs = ConfigStore.Load().Preferences;
                    if (prefs.CloseAfterLaunch)
                        ctx.ApplyCloseAfterLaunch();
                    else if (prefs.HideToTrayOnLaunch)
                        ctx.ApplyHideToTrayOnLaunch();
                    return summary;
                }

                case "servers.stop":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var stopped = await GameProcessService.StopGameAsync(serverId).ConfigureAwait(false);
                    return new { stopped, server = GameProcessService.BuildServerSummary(serverId) };
                }

                case "servers.openOfficialLauncher":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    GameProcessService.OpenOfficialLauncher(serverId);
                    return new { ok = true };
                }

                case "servers.openFolder":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var kind = BridgeArgReader.GetString(args, "kind") ?? "game";
                    var summary = GameProcessService.BuildServerSummary(serverId);
                    var target = kind == "launcher" ? summary.LauncherRootPath : summary.GameRootPath;
                    if (kind == "hesdk")
                    {
                        var def = ServerCatalog.GetRequired(serverId);
                        if (def.AccountProvider == AccountProviderKind.BilibiliPcSdk)
                        {
                            var biliDir = BilibiliAccountService.GetLiveCacheDir(def);
                            if (Directory.Exists(biliDir))
                                target = biliDir;
                            else if (!string.IsNullOrEmpty(summary.GameRootPath))
                                target = SilverPalaceDiscoveryService.GetHeSdkDir(def, summary.GameRootPath);
                        }
                        else if (!string.IsNullOrEmpty(summary.GameRootPath))
                        {
                            target = SilverPalaceDiscoveryService.GetHeSdkDir(def, summary.GameRootPath);
                        }
                    }
                    if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target))
                        throw new DirectoryNotFoundException("目录不存在，请先绑定有效的安装路径。");
                    ctx.OpenFolder(target);
                    return new { ok = true };
                }

                case "servers.clearWebCache":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    if (GameProcessService.IsRunning(serverId))
                        throw new InvalidOperationException("请先关闭游戏再清理网页缓存。");
                    var summary = GameProcessService.BuildServerSummary(serverId);
                    if (string.IsNullOrWhiteSpace(summary.GameRootPath))
                        throw new InvalidOperationException("尚未绑定游戏目录。");
                    var savedDir = Path.Combine(summary.GameRootPath, "SilverPalace", "Saved");
                    var removed = 0;
                    if (Directory.Exists(savedDir))
                    {
                        foreach (var dir in Directory.GetDirectories(savedDir, "webcache_*"))
                        {
                            Directory.Delete(dir, true);
                            removed++;
                        }
                    }
                    LogHelper.Log($"Cleared {removed} webcache directories for {serverId}.");
                    return new { removed };
                }

                case "servers.pickGamePath":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var picked = await ctx.PickFolderAsync("选择《白银之城》安装目录（含 Silver Palace 或 SilverPalaceClient.exe）").ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(picked)) return null;
                    var normalized = SilverPalaceDiscoveryService.NormalizeGameRoot(picked);
                    if (string.IsNullOrEmpty(normalized))
                        throw new InvalidOperationException("所选目录中未找到 SilverPalaceClient-Win64-Shipping.exe。");

                    var parentLauncher = SilverPalaceDiscoveryService.NormalizeLauncherRoot(Path.GetDirectoryName(normalized));
                    ConfigStore.Update(cfg =>
                    {
                        var s = cfg.Servers.FirstOrDefault(x => string.Equals(x.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
                        if (s == null) return;
                        s.GameRootPath = normalized;
                        if (string.IsNullOrEmpty(s.LauncherRootPath) && !string.IsNullOrEmpty(parentLauncher))
                            s.LauncherRootPath = parentLauncher;
                    });
                    return GameProcessService.BuildServerSummary(serverId);
                }

                case "servers.pickLauncherPath":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var picked = await ctx.PickFolderAsync("选择官方启动器目录（含 Launcher.exe）").ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(picked)) return null;
                    var normalized = SilverPalaceDiscoveryService.NormalizeLauncherRoot(picked);
                    if (string.IsNullOrEmpty(normalized))
                        throw new InvalidOperationException("所选目录中未找到官方 Launcher.exe。");

                    ConfigStore.Update(cfg =>
                    {
                        var s = cfg.Servers.FirstOrDefault(x => string.Equals(x.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
                        if (s != null) s.LauncherRootPath = normalized;
                    });
                    return GameProcessService.BuildServerSummary(serverId);
                }

                case "servers.updateSettings":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var launchMode = BridgeArgReader.GetString(args, "launchMode");
                    var graphicsApi = BridgeArgReader.GetString(args, "graphicsApi");
                    var customArgs = BridgeArgReader.GetString(args, "customLaunchArgs");
                    var gameRoot = BridgeArgReader.GetString(args, "gameRootPath");
                    var launcherRoot = BridgeArgReader.GetString(args, "launcherRootPath");
                    var accEnabled = BridgeArgReader.GetBool(args, "accountSwitchEnabled");
                    var udidOverride = BridgeArgReader.GetString(args, "deviceUdidOverride");

                    return await ctx.RunPreferenceAsync(() =>
                    {
                        ConfigStore.Update(cfg =>
                        {
                            var s = cfg.Servers.FirstOrDefault(x => string.Equals(x.ServerId, serverId, StringComparison.OrdinalIgnoreCase))
                                    ?? throw new InvalidOperationException($"未找到区服配置：{serverId}");
                            if (launchMode is "direct" or "official") s.LaunchMode = launchMode;
                            if (graphicsApi is "auto" or "dx11" or "dx12") s.GraphicsApi = graphicsApi;
                            if (customArgs != null) s.CustomLaunchArgs = customArgs.Trim();
                            if (gameRoot != null)
                            {
                                var trimmed = gameRoot.Trim();
                                if (string.IsNullOrEmpty(trimmed)) s.GameRootPath = "";
                                else
                                {
                                    s.GameRootPath = SilverPalaceDiscoveryService.NormalizeGameRoot(trimmed)
                                                     ?? throw new InvalidOperationException("无效的游戏目录，未找到 Shipping 可执行文件。");
                                }
                            }
                            if (launcherRoot != null)
                            {
                                var trimmed = launcherRoot.Trim();
                                if (string.IsNullOrEmpty(trimmed)) s.LauncherRootPath = "";
                                else
                                {
                                    s.LauncherRootPath = SilverPalaceDiscoveryService.NormalizeLauncherRoot(trimmed)
                                                         ?? throw new InvalidOperationException("无效的启动器目录，未找到 Launcher.exe。");
                                }
                            }
                            if (accEnabled.HasValue) s.AccountSwitchEnabled = accEnabled.Value;
                            if (udidOverride != null) s.DeviceUdidOverride = udidOverride.Trim();
                        });
                        return GameProcessService.BuildServerSummary(serverId);
                    }).ConfigureAwait(false);
                }

                case "playtime.getStats":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var range = BridgeArgReader.GetInt(args, "rangeDays") ?? 7;
                    return PlaytimeService.GetStats(serverId, range);
                }

                default:
                    throw new NotSupportedException($"Unknown server RPC method: {method}");
            }
        }
    }
}

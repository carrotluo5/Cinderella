using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Bridge;
using Cinderella.Core.Bridge.Handlers;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;
using LauncherKit.Core.WebView;
using Xunit;

namespace Cinderella.Core.Tests
{
    [Collection("ConfigAndLogs")]
    public sealed class PolicyAndBridgeTests : IDisposable
    {
        private readonly string _configDir;
        private readonly string _prevEnv;

        public PolicyAndBridgeTests()
        {
            _configDir = Path.Combine(Path.GetTempPath(), "cinderella-rpc-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_configDir);
            _prevEnv = Environment.GetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar);
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _configDir);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _prevEnv);
            if (Directory.Exists(_configDir)) Directory.Delete(_configDir, true);
        }

        [Fact]
        public void GhostWindowPolicyPatchesOnlyTransparentHelperWindows()
        {
            var ex = WebViewGhostWindowPolicy.WsExLayered | WebViewGhostWindowPolicy.WsExToolWindow | WebViewGhostWindowPolicy.WsExNoActivate;
            var d = WebViewGhostWindowPolicy.EvaluateExStyleUpdate(
                WebViewGhostWindowPolicy.TargetClassName, true, ex, true, 0, WebViewGhostWindowPolicy.LwaAlpha, false);
            Assert.True(d.ShouldUpdate);
            Assert.True((d.NewExStyle & WebViewGhostWindowPolicy.WsExTransparent) != 0);
            Assert.True(d.TrackAsPatched);

            var visibleReal = WebViewGhostWindowPolicy.EvaluateExStyleUpdate(
                WebViewGhostWindowPolicy.TargetClassName, true, ex, true, 255, WebViewGhostWindowPolicy.LwaAlpha, false);
            Assert.False(visibleReal.ShouldUpdate);
        }

        [Fact]
        public async Task ResourcePolicySuspendsOnlyWhenHiddenOrMinimizedLowResource()
        {
            using var policy = new WebViewResourcePolicy();
            var suspended = 0;
            var resumed = 0;
            await policy.ApplyAsync(false, true, false, true, () => { suspended++; return Task.FromResult(true); }, () => resumed++);
            Assert.False(policy.ShouldSuspend);
            Assert.Equal(0, suspended);

            await policy.ApplyAsync(false, true, true, true, () => { suspended++; return Task.FromResult(true); }, () => resumed++);
            Assert.True(policy.ShouldSuspend);
            Assert.Equal(1, suspended);

            await policy.ApplyAsync(false, false, true, true, () => { suspended++; return Task.FromResult(true); }, () => resumed++);
            Assert.False(policy.ShouldSuspend);
            Assert.Equal(1, resumed);
        }

        [Fact]
        public async Task BridgeProcessorDispatchesSettingsAndPlaytime()
        {
            var ctx = new BridgeExecutionContext();
            var proc = new BridgeRpcProcessor<BridgeExecutionContext>(ctx, new IBridgeMethodHandler<BridgeExecutionContext>[]
            {
                new ServersBridgeHandler(),
                new ToolsBridgeHandler(),
                new SettingsLogsBridgeHandler()
            }, ctx.JsonOptions, LogHelper.LogError);

            PlaytimeService.AddSeconds("cn", 3600, new DateTime(2026, 12, 25, 12, 0, 0));
            var stats = PlaytimeService.GetStats("cn", 7, new DateTime(2026, 12, 25, 12, 0, 0));
            Assert.Equal(3600, stats.TodaySeconds);
            Assert.Equal(7, stats.Days.Count);

            var res = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "t1",
                method = "settings.update",
                @params = new { accentMode = "azure", lowResourceMode = true }
            }));
            Assert.True(res.Ok);
            Assert.Equal("azure", ConfigStore.Load().Preferences.AccentMode);
            Assert.True(ConfigStore.Load().Preferences.LowResourceMode);

            var bad = await proc.ProcessJsonAsync("{\"id\":\"t2\",\"method\":\"unknown.op\"}");
            Assert.False(bad.Ok);
            Assert.Contains("Unknown RPC method", bad.Error);

            var wrapped = await proc.ProcessJsonAsync(JsonSerializer.Serialize("{\"id\":\"t3\",\"method\":\"settings.get\",\"params\":{}}"));
            Assert.NotNull(wrapped);
            Assert.True(wrapped.Ok);
            Assert.Equal("t3", wrapped.Id);
        }

        [Fact]
        public void ConfigStoreMigratesLegacyToolKeysAndScopes()
        {
            var cfg = new Cinderella.Core.Models.AppConfig
            {
                Tools = new()
                {
                    new() { Id = "sp-cn-site", Name = "国服官网", Url = "https://silverpalace.leyuansu.com/", BuiltIn = true, Visible = true, IconKey = "globe-gold" },
                    new() { Id = "sp-global-pay", Name = "国际服商店", Url = "https://store.elementagames.com/store/silver/index#/", BuiltIn = true, Visible = true, IconKey = "wallet-silver" },
                    new() { Id = "sp-bwg-wiki", Name = "B站 Wiki", Url = "https://wiki.biligame.com/silverpalace/", BuiltIn = true, Visible = true, IconKey = "book" },
                    new() { Id = "sp-cn-pay", Name = "国服充值中心", Url = "https://pay.leyuansu.com/store/silver/index#/", BuiltIn = true, Visible = true, IconKey = "store" },
                    new() { Id = "sp-bwiki", Name = "白银之城 BWIKI", Url = "https://wiki.biligame.com/byzc/", BuiltIn = true, Visible = true, IconKey = "bwiki", ServerId = "cn" },
                    new() { Id = "sp-tooltip-map", Name = "Tooltip 互动地图", Url = "https://tooltip.gg/silver-palace/map/", BuiltIn = true, Visible = true, IconKey = "tooltip-map", ServerId = "" }
                }
            };
            ConfigStore.Save(cfg);
            var loaded = ConfigStore.Load();
            Assert.Equal("cn,bilibili", loaded.Tools.Find(t => t.Id == "sp-cn-site")?.ServerId);
            Assert.Equal("official-site", loaded.Tools.Find(t => t.Id == "sp-cn-site")?.IconKey);
            Assert.Equal("global", loaded.Tools.Find(t => t.Id == "sp-tooltip-map")?.ServerId);
            Assert.DoesNotContain(loaded.Tools, t => t.Id is "sp-cn-pay" or "sp-global-pay" or "sp-bwg-wiki" or "sp-bwiki");
            Assert.Equal(6, loaded.Tools.Count);

            var cnTools = loaded.Tools.Where(t => ConfigStore.MatchesServerScope(t.ServerId, "cn")).Select(t => t.Id).ToArray();
            var biliTools = loaded.Tools.Where(t => ConfigStore.MatchesServerScope(t.ServerId, "bilibili")).Select(t => t.Id).ToArray();
            var glTools = loaded.Tools.Where(t => ConfigStore.MatchesServerScope(t.ServerId, "global")).Select(t => t.Id).ToArray();
            Assert.Equal(new[] { "sp-cn-site", "sp-wiki", "sp-gucia-map" }, cnTools);
            Assert.Equal(new[] { "sp-cn-site", "sp-wiki", "sp-gucia-map" }, biliTools);
            Assert.Equal(new[] { "sp-tooltip-map", "sp-global-site", "sp-prydwen", "sp-wiki" }, glTools);
            Assert.Equal(
                new[] { "sp-global-site", "sp-prydwen", "sp-wiki", "sp-tooltip-map" },
                ConfigStore.DefaultTools().Where(t => ConfigStore.MatchesServerScope(t.ServerId, "global")).Select(t => t.Id).ToArray());
        }

        [Fact]
        public void EnsureServersInitializedUpgradesTwoServerConfigToCanonicalOrder()
        {
            ConfigStore.Save(new Cinderella.Core.Models.AppConfig
            {
                Servers =
                {
                    new() { ServerId = "cn", DisplayName = "白银之城 · 国服" },
                    new() { ServerId = "global", DisplayName = "Silver Palace · 国际服" }
                }
            });

            SilverPalaceDiscoveryService.EnsureServersInitialized();
            var ids = ConfigStore.Load().Servers.Select(s => s.ServerId).ToArray();
            Assert.Equal(new[] { "cn", "bilibili", "global" }, ids);
        }

        [Fact]
        public void WebsiteIconServiceParsesHtmlAndImportsLocalIcons()
        {
            Assert.Equal("https://example.com/", WebsiteIconService.NormalizeHttpUrl("example.com"));
            Assert.Equal("Hello Wiki", WebsiteIconService.ExtractTitle("<html><head><title>  Hello &nbsp;Wiki </title></head></html>"));

            var html = "<link rel=\"icon\" href=\"/small.ico\" sizes=\"16x16\"><link rel=\"apple-touch-icon\" href=\"/big.png\" sizes=\"180x180\">";
            var candidates = WebsiteIconService.ExtractIconCandidates(html, new Uri("https://example.com/page"));
            Assert.True(candidates.Count > 0);
            Assert.Equal("https://example.com/big.png", candidates[0].Uri.AbsoluteUri);

            byte[] pngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
            Assert.Equal(".png", WebsiteIconService.DetectImageExtension(pngBytes));
            Assert.Equal(".svg", WebsiteIconService.DetectImageExtension(System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'></svg>")));

            var srcIcon = Path.Combine(_configDir, "sample.png");
            File.WriteAllBytes(srcIcon, pngBytes);
            var imported = WebsiteIconService.ImportLocalIcon(srcIcon);
            Assert.True(File.Exists(imported.IconPath));
            Assert.True(WebsiteIconService.IsPathInsideCustomToolIconsDir(imported.IconPath));
            Assert.StartsWith("https://toolicons.cinderella.local/", imported.IconUrl, StringComparison.Ordinal);
        }

        [Fact]
        public async Task ToolsBridgeSupportsScopedReorderInsertCleanupAndReset()
        {
            byte[] pngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
            var srcIcon = Path.Combine(_configDir, "custom.png");
            File.WriteAllBytes(srcIcon, pngBytes);
            var imported = WebsiteIconService.ImportLocalIcon(srcIcon);

            var ctx = new BridgeExecutionContext();
            var proc = new BridgeRpcProcessor<BridgeExecutionContext>(ctx, new IBridgeMethodHandler<BridgeExecutionContext>[] { new ToolsBridgeHandler() }, ctx.JsonOptions, LogHelper.LogError);

            // Add custom tool for CN with preFetchedIconPath at slot 0.
            var addRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "a1",
                method = "tools.add",
                @params = new { name = "CN Map", url = "https://map.example.com", serverId = "cn", preFetchedIconPath = imported.IconPath, insertIndex = 0 }
            }));
            Assert.True(addRes.Ok);
            var cfg = ConfigStore.Load();
            var added = Assert.Single(cfg.Tools, t => !t.BuiltIn);
            Assert.Equal("cn", added.ServerId);
            Assert.Equal(imported.IconPath, added.CustomIconFile);
            Assert.Equal(added.Id, cfg.Tools[0].Id);

            // Reorder subset for CN only; global built-ins stay untouched in place.
            var glBefore = cfg.Tools.Where(t => t.ServerId == "global").Select(t => t.Id).ToArray();
            var reorderRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "a2",
                method = "tools.reorder",
                @params = new { orderedIds = new[] { "sp-gucia-map", "sp-cn-site", added.Id } }
            }));
            Assert.True(reorderRes.Ok);
            var afterReorder = ConfigStore.Load().Tools;
            Assert.Equal(glBefore, afterReorder.Where(t => t.ServerId == "global").Select(t => t.Id).ToArray());
            var cnSubset = afterReorder.Where(t => t.Id == "sp-gucia-map" || t.Id == "sp-cn-site" || t.Id == added.Id).Select(t => t.Id).ToArray();
            Assert.Equal(new[] { "sp-gucia-map", "sp-cn-site", added.Id }, cnSubset);

            // Hide and re-show built-in at insertIndex 0 for CN.
            var hideRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "a3",
                method = "tools.setVisible",
                @params = new { id = "sp-wiki", visible = false }
            }));
            Assert.True(hideRes.Ok);
            Assert.False(ConfigStore.Load().Tools.Find(t => t.Id == "sp-wiki")!.Visible);

            var showRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "a4",
                method = "tools.setVisible",
                @params = new { id = "sp-wiki", visible = true, serverId = "cn", insertIndex = 0 }
            }));
            Assert.True(showRes.Ok);
            var cnVisible = ConfigStore.Load().Tools.Where(t => t.Visible && ConfigStore.MatchesServerScope(t.ServerId, "cn")).ToList();
            Assert.Equal("sp-wiki", cnVisible[0].Id);

            // Hide sp-cn-site, then scoped reset CN restores built-ins while preserving custom tool.
            await proc.ProcessJsonAsync(JsonSerializer.Serialize(new { id = "a5", method = "tools.setVisible", @params = new { id = "sp-cn-site", visible = false } }));
            var resetRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new { id = "a6", method = "tools.reset", @params = new { serverId = "cn" } }));
            Assert.True(resetRes.Ok);
            var afterReset = ConfigStore.Load().Tools;
            Assert.True(afterReset.Find(t => t.Id == "sp-cn-site")!.Visible);
            Assert.Contains(afterReset, t => t.Id == added.Id);

            // Delete custom tool cleans up unreferenced icon file.
            var delRes = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new { id = "a7", method = "tools.delete", @params = new { id = added.Id } }));
            Assert.True(delRes.Ok);
            Assert.False(File.Exists(imported.IconPath));
        }

        [Fact]
        public async Task SettingsUpdateEnforcesPostLaunchAndTrayDependencyInvariants()
        {
            var trayChanges = new System.Collections.Generic.List<bool>();
            var ctx = new BridgeExecutionContext { ApplyTrayVisibility = trayChanges.Add };
            var proc = new BridgeRpcProcessor<BridgeExecutionContext>(ctx, new IBridgeMethodHandler<BridgeExecutionContext>[] { new SettingsLogsBridgeHandler() }, ctx.JsonOptions, LogHelper.LogError);

            var toTray = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "s1",
                method = "settings.update",
                @params = new { hideToTrayOnLaunch = true, closeAfterLaunch = false, showTrayIcon = true }
            }));
            Assert.True(toTray.Ok);
            var p1 = ConfigStore.Load().Preferences;
            Assert.True(p1.HideToTrayOnLaunch);
            Assert.False(p1.CloseAfterLaunch);
            Assert.True(p1.ShowTrayIcon);

            var toClose = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "s2",
                method = "settings.update",
                @params = new { closeAfterLaunch = true }
            }));
            Assert.True(toClose.Ok);
            var p2 = ConfigStore.Load().Preferences;
            Assert.True(p2.CloseAfterLaunch);
            Assert.False(p2.HideToTrayOnLaunch);

            var enableTrayAndCloseToTray = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "s3",
                method = "settings.update",
                @params = new { hideToTrayOnLaunch = true, closeToTray = true }
            }));
            Assert.True(enableTrayAndCloseToTray.Ok);

            var disableTray = await proc.ProcessJsonAsync(JsonSerializer.Serialize(new
            {
                id = "s4",
                method = "settings.update",
                @params = new { showTrayIcon = false }
            }));
            Assert.True(disableTray.Ok);
            var p4 = ConfigStore.Load().Preferences;
            Assert.False(p4.ShowTrayIcon);
            Assert.False(p4.CloseToTray);
            Assert.False(p4.HideToTrayOnLaunch);
            Assert.Contains(false, trayChanges);

            // Verify WeekPlaytimeHours is surfaced on ServerSummaryDto.
            PlaytimeService.AddSeconds("cn", 7200, DateTime.Now);
            var summary = GameProcessService.BuildServerSummary("cn");
            Assert.True(summary.WeekPlaytimeHours >= 2.0);
            Assert.True(summary.TotalPlaytimeHours >= 2.0);
        }
    }
}

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Bridge;
using Cinderella.Core.Bridge.Handlers;
using Cinderella.Core.Services;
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
            var proc = new BridgeRpcProcessor(ctx, new IBridgeMethodHandler[]
            {
                new ServersBridgeHandler(),
                new ToolsSettingsBridgeHandler()
            });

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
                    new() { Id = "sp-bwg-wiki", Name = "B站 Wiki", Url = "https://wiki.biligame.com/silverpalace/", BuiltIn = true, Visible = true, IconKey = "book" }
                }
            };
            ConfigStore.Save(cfg);
            var loaded = ConfigStore.Load();
            Assert.Equal("cn", loaded.Tools.Find(t => t.Id == "sp-cn-site")?.ServerId);
            Assert.Equal("site", loaded.Tools.Find(t => t.Id == "sp-cn-site")?.IconKey);
            Assert.Equal("global", loaded.Tools.Find(t => t.Id == "sp-global-pay")?.ServerId);
            Assert.Equal("store", loaded.Tools.Find(t => t.Id == "sp-global-pay")?.IconKey);
            Assert.Equal("", loaded.Tools.Find(t => t.Id == "sp-bwg-wiki")?.ServerId);
            Assert.Equal("wiki", loaded.Tools.Find(t => t.Id == "sp-bwg-wiki")?.IconKey);
            Assert.Equal(5, loaded.Tools.Count);
        }
    }
}

using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class SettingsLogsBridgeHandler : IBridgeMethodHandler<BridgeExecutionContext>
    {
        public bool CanHandle(string method) =>
            method.StartsWith("settings.", StringComparison.Ordinal) ||
            method.StartsWith("logs.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "settings.get":
                    return ConfigStore.Load().Preferences;

                case "settings.update":
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var selected = BridgeArgReader.GetString(args, "selectedServerId");
                        var accent = BridgeArgReader.GetString(args, "accentMode");
                        var closeToTray = BridgeArgReader.GetBool(args, "closeToTray");
                        var showTray = BridgeArgReader.GetBool(args, "showTrayIcon");
                        var hideToTrayOnLaunch = BridgeArgReader.GetBool(args, "hideToTrayOnLaunch");
                        var closeAfterLaunch = BridgeArgReader.GetBool(args, "closeAfterLaunch");
                        var lowResource = BridgeArgReader.GetBool(args, "lowResourceMode");
                        var requireAdmin = BridgeArgReader.GetBool(args, "requireAdminOnStartup");
                        var autoRefresh = BridgeArgReader.GetBool(args, "autoRefreshAccountOnExit");
                        var useUpdateMirror = BridgeArgReader.GetBool(args, "useUpdateMirror");

                        var cfg = ConfigStore.Update(c =>
                        {
                            var p = c.Preferences;
                            if (!string.IsNullOrWhiteSpace(selected) && ServerCatalog.Find(selected) != null)
                                p.SelectedServerId = selected.ToLowerInvariant();
                            if (accent is "server" or "azure" or "champagne") p.AccentMode = accent;
                            if (closeAfterLaunch.HasValue)
                            {
                                p.CloseAfterLaunch = closeAfterLaunch.Value;
                                if (closeAfterLaunch.Value) p.HideToTrayOnLaunch = false;
                            }
                            if (hideToTrayOnLaunch.HasValue)
                            {
                                p.HideToTrayOnLaunch = hideToTrayOnLaunch.Value;
                                if (hideToTrayOnLaunch.Value)
                                {
                                    p.CloseAfterLaunch = false;
                                    p.ShowTrayIcon = true;
                                }
                            }
                            if (closeToTray.HasValue)
                            {
                                p.CloseToTray = closeToTray.Value;
                                if (closeToTray.Value) p.ShowTrayIcon = true;
                            }
                            if (showTray.HasValue)
                            {
                                p.ShowTrayIcon = showTray.Value;
                                if (!showTray.Value)
                                {
                                    p.CloseToTray = false;
                                    p.HideToTrayOnLaunch = false;
                                }
                            }
                            if (lowResource.HasValue) p.LowResourceMode = lowResource.Value;
                            if (requireAdmin.HasValue) p.RequireAdminOnStartup = requireAdmin.Value;
                            if (autoRefresh.HasValue) p.AutoRefreshAccountOnExit = autoRefresh.Value;
                            if (useUpdateMirror.HasValue) p.UseUpdateMirror = useUpdateMirror.Value;
                        });

                        if (showTray.HasValue || closeToTray.HasValue || hideToTrayOnLaunch.HasValue)
                            ctx.ApplyTrayVisibility(cfg.Preferences.ShowTrayIcon);
                        if (lowResource.HasValue) ctx.ApplyLowResourceMode(lowResource.Value);
                        return cfg.Preferences;
                    }).ConfigureAwait(false);

                case "logs.get":
                {
                    var maxLines = BridgeArgReader.GetInt(args, "maxLines") ?? 300;
                    return new { text = LogHelper.ReadAllText(maxLines) };
                }

                case "logs.clear":
                    LogHelper.Clear();
                    return new { text = "" };

                case "logs.openFolder":
                    ctx.OpenFolder(LauncherPaths.LogsDir);
                    return new { ok = true };

                default:
                    throw new NotSupportedException($"Unknown settings/logs RPC method: {method}");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Models;
using Cinderella.Core.Services;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class ToolsSettingsBridgeHandler : IBridgeMethodHandler
    {
        public bool CanHandle(string method) =>
            method.StartsWith("tools.", StringComparison.Ordinal) ||
            method.StartsWith("settings.", StringComparison.Ordinal) ||
            method.StartsWith("logs.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "tools.list":
                    return BuildToolDtos(ConfigStore.Load().Tools);

                case "tools.add":
                {
                    var name = BridgeArgReader.RequireString(args, "name").Trim();
                    var url = BridgeArgReader.RequireString(args, "url").Trim();
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
                        throw new ArgumentException("请输入有效的 http/https 网址。");
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            c.Tools.Add(new QuickToolEntry
                            {
                                Id = "tool-" + Guid.NewGuid().ToString("N")[..8],
                                Name = name,
                                Url = uri.AbsoluteUri,
                                BuiltIn = false,
                                Visible = true,
                                IconKey = "link"
                            });
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.delete":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c => c.Tools.RemoveAll(t => t.Id == id && !t.BuiltIn));
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.setVisible":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var visible = BridgeArgReader.GetBool(args, "visible") ?? true;
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            var tool = c.Tools.FirstOrDefault(t => t.Id == id);
                            if (tool != null) tool.Visible = visible;
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.reorder":
                {
                    var ids = BridgeArgReader.GetStringList(args, "orderedIds");
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            var map = c.Tools.ToDictionary(t => t.Id, StringComparer.Ordinal);
                            var next = new List<QuickToolEntry>(c.Tools.Count);
                            foreach (var id in ids)
                                if (map.Remove(id, out var t)) next.Add(t);
                            next.AddRange(map.Values);
                            c.Tools = next;
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.reset":
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c => c.Tools = ConfigStore.DefaultTools());
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);

                case "settings.get":
                    return ConfigStore.Load().Preferences;

                case "settings.update":
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var selected = BridgeArgReader.GetString(args, "selectedServerId");
                        var accent = BridgeArgReader.GetString(args, "accentMode");
                        var closeToTray = BridgeArgReader.GetBool(args, "closeToTray");
                        var showTray = BridgeArgReader.GetBool(args, "showTrayIcon");
                        var lowResource = BridgeArgReader.GetBool(args, "lowResourceMode");
                        var requireAdmin = BridgeArgReader.GetBool(args, "requireAdminOnStartup");
                        var autoRefresh = BridgeArgReader.GetBool(args, "autoRefreshAccountOnExit");

                        var cfg = ConfigStore.Update(c =>
                        {
                            var p = c.Preferences;
                            if (!string.IsNullOrWhiteSpace(selected) && ServerCatalog.Find(selected) != null)
                                p.SelectedServerId = selected.ToLowerInvariant();
                            if (accent is "server" or "azure" or "champagne") p.AccentMode = accent;
                            if (closeToTray.HasValue) p.CloseToTray = closeToTray.Value;
                            if (showTray.HasValue) p.ShowTrayIcon = showTray.Value;
                            if (lowResource.HasValue) p.LowResourceMode = lowResource.Value;
                            if (requireAdmin.HasValue) p.RequireAdminOnStartup = requireAdmin.Value;
                            if (autoRefresh.HasValue) p.AutoRefreshAccountOnExit = autoRefresh.Value;
                        });

                        if (showTray.HasValue) ctx.ApplyTrayVisibility(showTray.Value);
                        if (lowResource.HasValue) ctx.ApplyLowResourceMode(lowResource.Value);
                        return cfg.Preferences;
                    }).ConfigureAwait(false);

                case "logs.get":
                {
                    var maxLines = BridgeArgReader.GetInt(args, "maxLines") ?? 300;
                    return new { text = LogHelper.ReadAllText(maxLines), revision = LogHelper.Revision };
                }

                case "logs.clear":
                    LogHelper.Clear();
                    return new { text = "", revision = LogHelper.Revision };

                case "logs.openFolder":
                    ctx.OpenFolder(LauncherPaths.LogsDir);
                    return new { ok = true };

                default:
                    throw new NotSupportedException($"Unknown tools/settings/logs RPC method: {method}");
            }
        }

        private static List<QuickToolDto> BuildToolDtos(List<QuickToolEntry> tools) =>
            tools.Select(t => new QuickToolDto
            {
                Id = t.Id,
                Name = t.Name,
                Url = t.Url,
                BuiltIn = t.BuiltIn,
                Visible = t.Visible,
                IconKey = t.IconKey,
                CustomIconUrl = "",
                ServerId = t.ServerId
            }).ToList();
    }
}

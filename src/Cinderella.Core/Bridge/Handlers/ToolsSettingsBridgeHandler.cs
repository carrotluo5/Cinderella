using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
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

                case "tools.probeWebsite":
                    return await WebsiteIconService.ProbeWebsiteAsync(BridgeArgReader.RequireString(args, "url")).ConfigureAwait(false);

                case "tools.pickAndImportIcon":
                {
                    var filePath = await ctx.PickFileAsync(
                        "选择自定义工具图标",
                        "图标与图片 (*.png;*.ico;*.jpg;*.jpeg;*.webp;*.gif;*.svg)|*.png;*.ico;*.jpg;*.jpeg;*.webp;*.gif;*.svg").ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(filePath))
                        return null;
                    return await Task.Run(() => WebsiteIconService.ImportLocalIcon(filePath)).ConfigureAwait(false);
                }

                case "tools.add":
                {
                    var name = BridgeArgReader.RequireString(args, "name").Trim();
                    var rawUrl = BridgeArgReader.RequireString(args, "url").Trim();
                    var normalizedUrl = WebsiteIconService.NormalizeHttpUrl(rawUrl);
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId ?? "";
                    var localIconPath = BridgeArgReader.GetString(args, "localIconPath");
                    var preFetchedIconPath = BridgeArgReader.GetString(args, "preFetchedIconPath");
                    var insertIndex = BridgeArgReader.GetInt(args, "insertIndex");

                    string resolvedIconPath = "";
                    if (!string.IsNullOrWhiteSpace(localIconPath))
                    {
                        resolvedIconPath = WebsiteIconService.ImportLocalIcon(localIconPath).IconPath;
                    }
                    else if (!string.IsNullOrWhiteSpace(preFetchedIconPath) &&
                             WebsiteIconService.IsPathInsideCustomToolIconsDir(preFetchedIconPath) &&
                             File.Exists(preFetchedIconPath))
                    {
                        resolvedIconPath = Path.GetFullPath(preFetchedIconPath);
                    }
                    else
                    {
                        try
                        {
                            using var probeCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(4500));
                            var probed = await WebsiteIconService.ProbeWebsiteAsync(normalizedUrl, probeCts.Token).ConfigureAwait(false);
                            if (!string.IsNullOrWhiteSpace(probed.IconPath) && File.Exists(probed.IconPath))
                                resolvedIconPath = probed.IconPath;
                        }
                        catch
                        {
                            // Keep monogram fallback when icon probe fails or times out.
                        }
                    }

                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            var entry = new QuickToolEntry
                            {
                                Id = "tool-" + Guid.NewGuid().ToString("N")[..8],
                                Name = name,
                                Url = normalizedUrl,
                                BuiltIn = false,
                                Visible = true,
                                IconKey = "link",
                                CustomIconFile = resolvedIconPath,
                                ServerId = serverId
                            };
                            InsertToolAtVisibleSlot(c.Tools, entry, serverId, insertIndex);
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.delete":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var removedIcons = new List<string>();
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            foreach (var t in c.Tools.Where(t => t.Id == id && !t.BuiltIn))
                            {
                                if (!string.IsNullOrWhiteSpace(t.CustomIconFile))
                                    removedIcons.Add(t.CustomIconFile);
                            }
                            c.Tools.RemoveAll(t => t.Id == id && !t.BuiltIn);
                        });
                        WebsiteIconService.CleanupUnusedIconFiles(cfg, removedIcons);
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.setVisible":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var visible = BridgeArgReader.GetBool(args, "visible") ?? true;
                    var insertIndex = BridgeArgReader.GetInt(args, "insertIndex");
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId ?? "";

                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            var tool = c.Tools.FirstOrDefault(t => t.Id == id);
                            if (tool == null) return;
                            tool.Visible = visible;
                            if (visible && insertIndex.HasValue)
                            {
                                c.Tools.Remove(tool);
                                InsertToolAtVisibleSlot(c.Tools, tool, serverId, insertIndex);
                            }
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.refreshIcon":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var current = ConfigStore.Load();
                    var target = current.Tools.FirstOrDefault(t => t.Id == id && !t.BuiltIn);
                    if (target == null || string.IsNullOrWhiteSpace(target.Url))
                        throw new InvalidOperationException("未找到对应的自定义工具。");

                    var probed = await WebsiteIconService.ProbeWebsiteAsync(target.Url).ConfigureAwait(false);
                    return await ctx.RunPreferenceAsync(() =>
                    {
                        if (string.IsNullOrWhiteSpace(probed.IconPath) || !File.Exists(probed.IconPath))
                            return BuildToolDtos(ConfigStore.Load().Tools);

                        var oldIcons = new List<string>();
                        var cfg = ConfigStore.Update(c =>
                        {
                            var match = c.Tools.FirstOrDefault(t => t.Id == id && !t.BuiltIn);
                            if (match == null) return;
                            if (!string.IsNullOrWhiteSpace(match.CustomIconFile))
                                oldIcons.Add(match.CustomIconFile);
                            match.CustomIconFile = probed.IconPath;
                        });
                        WebsiteIconService.CleanupUnusedIconFiles(cfg, oldIcons);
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
                            if (ids == null || ids.Count == 0) return;

                            var byId = c.Tools.ToDictionary(t => t.Id, StringComparer.Ordinal);
                            var orderedSubset = new List<QuickToolEntry>();
                            var subsetIds = new HashSet<string>(StringComparer.Ordinal);
                            foreach (var id in ids)
                            {
                                if (byId.TryGetValue(id, out var entry) && subsetIds.Add(id))
                                    orderedSubset.Add(entry);
                            }

                            if (orderedSubset.Count == 0) return;

                            var slotIndices = new List<int>(orderedSubset.Count);
                            for (int i = 0; i < c.Tools.Count; i++)
                            {
                                if (subsetIds.Contains(c.Tools[i].Id))
                                    slotIndices.Add(i);
                            }

                            for (int i = 0; i < slotIndices.Count && i < orderedSubset.Count; i++)
                                c.Tools[slotIndices[i]] = orderedSubset[i];
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

                case "tools.reset":
                {
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId;

                    return await ctx.RunPreferenceAsync(() =>
                    {
                        var cfg = ConfigStore.Update(c =>
                        {
                            if (string.IsNullOrEmpty(serverId))
                            {
                                c.Tools = ConfigStore.DefaultTools();
                                return;
                            }

                            var defaultInScope = ConfigStore.DefaultTools()
                                .Where(t => IsInServerScope(t, serverId))
                                .ToList();
                            var defaultIds = defaultInScope
                                .Select(t => t.Id)
                                .ToHashSet(StringComparer.OrdinalIgnoreCase);

                            var existingById = c.Tools.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
                            var orderedReset = new List<QuickToolEntry>(defaultInScope.Count);
                            foreach (var def in defaultInScope)
                            {
                                if (existingById.TryGetValue(def.Id, out var existing))
                                {
                                    existing.Visible = true;
                                    existing.ServerId = def.ServerId;
                                    existing.IconKey = def.IconKey;
                                    orderedReset.Add(existing);
                                }
                                else
                                {
                                    orderedReset.Add(def);
                                }
                            }

                            var slotIndices = new List<int>();
                            for (int i = 0; i < c.Tools.Count; i++)
                            {
                                if (c.Tools[i].BuiltIn && defaultIds.Contains(c.Tools[i].Id))
                                    slotIndices.Add(i);
                            }

                            int idx = 0;
                            foreach (var slot in slotIndices)
                            {
                                if (idx < orderedReset.Count)
                                    c.Tools[slot] = orderedReset[idx++];
                            }

                            while (idx < orderedReset.Count)
                                c.Tools.Add(orderedReset[idx++]);
                        });
                        return BuildToolDtos(cfg.Tools);
                    }).ConfigureAwait(false);
                }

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

        private static bool IsInServerScope(QuickToolEntry tool, string serverId) =>
            ConfigStore.MatchesServerScope(tool.ServerId, serverId);

        private static void InsertToolAtVisibleSlot(
            List<QuickToolEntry> list,
            QuickToolEntry entry,
            string serverId,
            int? insertIndex)
        {
            if (!insertIndex.HasValue)
            {
                list.Add(entry);
                return;
            }

            var visibleIndices = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Visible && IsInServerScope(list[i], serverId))
                    visibleIndices.Add(i);
            }

            if (visibleIndices.Count == 0)
            {
                list.Add(entry);
                return;
            }

            int slot = Math.Clamp(insertIndex.Value, 0, visibleIndices.Count);
            if (slot == visibleIndices.Count)
                list.Insert(visibleIndices[^1] + 1, entry);
            else
                list.Insert(visibleIndices[slot], entry);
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
                CustomIconUrl = WebsiteIconService.BuildCustomToolIconUrl(t.CustomIconFile),
                ServerId = t.ServerId
            }).ToList();
    }
}

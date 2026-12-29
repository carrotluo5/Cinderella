using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public static class ToolCatalogService
    {
        public static List<QuickToolDto> ListTools() =>
            BuildToolDtos(ConfigStore.Load().Tools);

        public static async Task<string> ResolveIconPathForAddAsync(
            string normalizedUrl,
            string localIconPath,
            string preFetchedIconPath)
        {
            if (!string.IsNullOrWhiteSpace(localIconPath))
                return WebsiteIconService.ImportLocalIcon(localIconPath).IconPath;

            if (!string.IsNullOrWhiteSpace(preFetchedIconPath) &&
                WebsiteIconService.IsPathInsideCustomToolIconsDir(preFetchedIconPath) &&
                File.Exists(preFetchedIconPath))
            {
                return Path.GetFullPath(preFetchedIconPath);
            }

            try
            {
                using var probeCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(4500));
                var probed = await WebsiteIconService.ProbeWebsiteAsync(normalizedUrl, probeCts.Token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(probed.IconPath) && File.Exists(probed.IconPath))
                    return probed.IconPath;
            }
            catch
            {
                // Keep monogram fallback when icon probe fails or times out.
            }

            return "";
        }

        public static List<QuickToolDto> AddToolEntry(
            string name,
            string normalizedUrl,
            string serverId,
            string resolvedIconPath,
            int? insertIndex)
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
        }

        public static List<QuickToolDto> DeleteTool(string id)
        {
            var removedIcons = new List<string>();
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
        }

        public static List<QuickToolDto> SetVisible(string id, bool visible, string serverId, int? insertIndex)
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
        }

        public static string RequireCustomToolUrl(string id)
        {
            var current = ConfigStore.Load();
            var target = current.Tools.FirstOrDefault(t => t.Id == id && !t.BuiltIn);
            if (target == null || string.IsNullOrWhiteSpace(target.Url))
                throw new InvalidOperationException("未找到对应的自定义工具。");
            return target.Url;
        }

        public static List<QuickToolDto> ApplyRefreshedIcon(string id, string iconPath)
        {
            if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
                return BuildToolDtos(ConfigStore.Load().Tools);

            var oldIcons = new List<string>();
            var cfg = ConfigStore.Update(c =>
            {
                var match = c.Tools.FirstOrDefault(t => t.Id == id && !t.BuiltIn);
                if (match == null) return;
                if (!string.IsNullOrWhiteSpace(match.CustomIconFile))
                    oldIcons.Add(match.CustomIconFile);
                match.CustomIconFile = iconPath;
            });
            WebsiteIconService.CleanupUnusedIconFiles(cfg, oldIcons);
            return BuildToolDtos(cfg.Tools);
        }

        public static List<QuickToolDto> Reorder(IReadOnlyList<string> orderedIds)
        {
            var cfg = ConfigStore.Update(c =>
            {
                if (orderedIds == null || orderedIds.Count == 0) return;

                var byId = c.Tools.ToDictionary(t => t.Id, StringComparer.Ordinal);
                var orderedSubset = new List<QuickToolEntry>();
                var subsetIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in orderedIds)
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
        }

        public static List<QuickToolDto> Reset(string serverId)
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

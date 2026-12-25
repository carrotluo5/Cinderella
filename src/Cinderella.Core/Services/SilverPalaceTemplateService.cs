using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public static class SilverPalaceTemplateService
    {
        public static string GetTemplateRoot(ServerDefinition def)
        {
            var appDataDir = SilverPalaceDiscoveryService.GetLauncherAppDataDir(def);
            return string.IsNullOrEmpty(appDataDir) ? "" : Path.Combine(appDataDir, "template");
        }

        public static ServerTemplateDto Load(string serverId)
        {
            var def = ServerCatalog.GetRequired(serverId);
            var templateRoot = GetTemplateRoot(def);
            var dto = new ServerTemplateDto { ServerId = def.ServerId };
            if (string.IsNullOrEmpty(templateRoot)) return dto;

            var manifestPath = Path.Combine(templateRoot, "manifest.json");
            if (!File.Exists(manifestPath)) return dto;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                var root = doc.RootElement;
                if (!root.TryGetProperty("modules", out var modules) || modules.ValueKind != JsonValueKind.Object)
                    return dto;

                var preferredLang = ResolveLanguage(root);
                dto.Language = preferredLang;

                // mainThumbnail
                if (modules.TryGetProperty("mainThumbnail", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in thumbs.EnumerateArray().OrderBy(GetSort))
                    {
                        var langObj = PickLang(item, preferredLang);
                        if (langObj == null) continue;
                        var url = ToTemplateUrl(def, templateRoot, GetString(langObj.Value, "local"));
                        if (!string.IsNullOrEmpty(url))
                        {
                            dto.HeroImageUrl = url;
                            break;
                        }
                    }
                }

                // rechargeEntry
                if (modules.TryGetProperty("rechargeEntry", out var recharge) && recharge.ValueKind == JsonValueKind.Object)
                {
                    var langArr = PickLang(recharge, preferredLang);
                    if (langArr?.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var r in langArr.Value.EnumerateArray())
                        {
                            var link = GetString(r, "jumpLink");
                            if (!string.IsNullOrEmpty(link)) { dto.RechargeUrl = link; break; }
                        }
                    }
                }

                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                // carousel
                if (modules.TryGetProperty("carousel", out var carousel) && carousel.ValueKind == JsonValueKind.Array)
                {
                    var all = new List<(TemplateCarouselItemDto Item, bool Expired)>();
                    foreach (var entry in carousel.EnumerateArray().OrderBy(GetSort))
                    {
                        var langObj = PickLang(entry, preferredLang);
                        if (langObj == null || !langObj.Value.TryGetProperty("image", out var img) || img.ValueKind != JsonValueKind.Object)
                            continue;
                        var url = ToTemplateUrl(def, templateRoot, GetString(img, "local"));
                        if (string.IsNullOrEmpty(url)) continue;
                        var endMs = GetLong(entry, "endTime");
                        all.Add((new TemplateCarouselItemDto
                        {
                            ImageUrl = url,
                            Link = GetString(img, "link"),
                            Sort = GetSort(entry)
                        }, endMs > 0 && endMs < nowMs));
                    }
                    var activeOnly = all.Where(x => !x.Expired).Select(x => x.Item).ToList();
                    dto.Carousel = activeOnly.Count > 0 ? activeOnly : all.Select(x => x.Item).ToList();
                }

                // active & announcements
                dto.Activities = ParseNoticeList(modules, "active", preferredLang, "活动", nowMs);
                dto.Announcements = ParseNoticeList(modules, "announcements", preferredLang, "公告", nowMs);

                // socialMedia
                if (modules.TryGetProperty("socialMedia", out var social) && social.ValueKind == JsonValueKind.Object)
                {
                    var socialArr = PickLang(social, preferredLang);
                    if (socialArr?.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in socialArr.Value.EnumerateArray())
                        {
                            if (item.ValueKind != JsonValueKind.Object) continue;
                            var url = GetString(item, "jumpLink");
                            if (string.IsNullOrWhiteSpace(url)) url = GetString(item, "shareUrl");
                            var iconUrl = item.TryGetProperty("icon", out var iconObj) && iconObj.ValueKind == JsonValueKind.Object
                                ? ToTemplateUrl(def, templateRoot, GetString(iconObj, "local"))
                                : "";
                            var qrUrl = item.TryGetProperty("qrcode", out var qrObj) && qrObj.ValueKind == JsonValueKind.Object
                                ? ToTemplateUrl(def, templateRoot, GetString(qrObj, "local"))
                                : "";
                            if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(qrUrl)) continue;
                            dto.SocialLinks.Add(new TemplateSocialItemDto
                            {
                                Name = GetString(item, "name").Trim(),
                                Url = url.Trim(),
                                IconUrl = iconUrl,
                                QrCodeUrl = qrUrl
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, $"SilverPalaceTemplateService.Load({serverId})");
            }

            return dto;
        }

        private static List<TemplateNoticeItemDto> ParseNoticeList(
            JsonElement modules, string key, string preferredLang, string kindLabel, long nowMs)
        {
            var all = new List<(TemplateNoticeItemDto Item, bool Expired)>();
            if (!modules.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array)
                return new List<TemplateNoticeItemDto>();

            foreach (var entry in arr.EnumerateArray().OrderBy(GetSort))
            {
                var langObj = PickLang(entry, preferredLang);
                if (langObj == null) continue;
                var title = GetString(langObj.Value, "content");
                if (string.IsNullOrWhiteSpace(title)) continue;
                var endMs = GetLong(entry, "endTime");
                all.Add((new TemplateNoticeItemDto
                {
                    Title = title.Trim(),
                    Date = GetString(langObj.Value, "date"),
                    Link = GetString(langObj.Value, "link"),
                    Kind = kindLabel
                }, endMs > 0 && endMs < nowMs));
            }

            var active = all.Where(x => !x.Expired).Select(x => x.Item).ToList();
            return (active.Count > 0 ? active : all.Select(x => x.Item).ToList()).Take(10).ToList();
        }

        private static string ResolveLanguage(JsonElement root)
        {
            if (root.TryGetProperty("i18n", out var i18n) && i18n.ValueKind == JsonValueKind.Object &&
                i18n.TryGetProperty("supportedLangs", out var langs) && langs.ValueKind == JsonValueKind.Array)
            {
                var list = langs.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString())
                    .ToList();
                foreach (var pref in new[] { "zh_CN", "zh_TW", "en_US" })
                {
                    if (list.Contains(pref, StringComparer.OrdinalIgnoreCase)) return pref;
                }
                if (list.Count > 0) return list[0] ?? "zh_CN";
            }
            return "zh_CN";
        }

        private static JsonElement? PickLang(JsonElement container, string preferredLang)
        {
            var langs = container;
            if (container.TryGetProperty("langs", out var inner) && inner.ValueKind == JsonValueKind.Object)
                langs = inner;
            if (langs.ValueKind != JsonValueKind.Object) return null;

            foreach (var candidate in new[] { preferredLang, "zh_CN", "zh_TW", "en_US" })
            {
                if (!string.IsNullOrEmpty(candidate) && langs.TryGetProperty(candidate, out var match))
                    return match;
            }

            foreach (var prop in langs.EnumerateObject())
                return prop.Value;
            return null;
        }

        private static string ToTemplateUrl(ServerDefinition def, string templateRoot, string localRel)
        {
            if (string.IsNullOrWhiteSpace(localRel)) return "";
            var normalized = localRel.Replace('\\', '/').TrimStart('/');
            if (normalized.Contains("..", StringComparison.Ordinal)) return "";
            var fullPath = Path.Combine(templateRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)) return "";

            var encodedSegments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString);
            return $"https://{def.TemplateVirtualHost}/{string.Join('/', encodedSegments)}";
        }

        private static int GetSort(JsonElement obj) =>
            obj.TryGetProperty("sort", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v) ? v : 999;

        private static long GetLong(JsonElement obj, string name) =>
            obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var v) ? v : 0;

        private static string GetString(JsonElement obj, string name) =>
            obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? "") : "";
    }
}

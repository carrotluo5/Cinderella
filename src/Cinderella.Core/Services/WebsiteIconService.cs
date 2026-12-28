using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cinderella.Core.Models;
using LauncherKit.Core.Icons;
using KitWebsiteIconService = LauncherKit.Core.Icons.WebsiteIconService;

namespace Cinderella.Core.Services
{
    public static class WebsiteIconService
    {
        private const string VirtualHostPrefix = "https://toolicons.cinderella.local/";

        private static WebsiteIconOptions Options =>
            new(LauncherPaths.CustomToolIconsDir, VirtualHostPrefix);

        public static string NormalizeHttpUrl(string rawUrl) =>
            KitWebsiteIconService.NormalizeHttpUrl(rawUrl);

        public static string ExtractTitle(string html) =>
            KitWebsiteIconService.ExtractTitle(html);

        public static List<(Uri Uri, int Score, string Source)> ExtractIconCandidates(string html, Uri baseUri) =>
            KitWebsiteIconService.ExtractIconCandidates(html, baseUri);

        public static string DetectImageExtension(ReadOnlySpan<byte> bytes) =>
            KitWebsiteIconService.DetectImageExtension(bytes);

        public static async Task<WebsiteIconProbeDto> ProbeWebsiteAsync(string rawUrl, CancellationToken ct = default)
        {
            var res = await KitWebsiteIconService.ProbeWebsiteAsync(rawUrl, Options, ct).ConfigureAwait(false);
            return new WebsiteIconProbeDto
            {
                NormalizedUrl = res.NormalizedUrl,
                SuggestedName = res.SuggestedName,
                IconUrl = res.IconUrl,
                IconPath = res.IconPath,
                Source = res.Source
            };
        }

        public static ImportedToolIconDto ImportLocalIcon(string sourceFilePath)
        {
            var res = KitWebsiteIconService.ImportLocalIcon(sourceFilePath, Options);
            return new ImportedToolIconDto
            {
                IconPath = res.IconPath,
                IconUrl = res.IconUrl
            };
        }

        public static string BuildCustomToolIconUrl(string iconPath) =>
            KitWebsiteIconService.BuildIconUrl(iconPath, Options);

        public static bool IsPathInsideCustomToolIconsDir(string filePath) =>
            KitWebsiteIconService.IsPathInsideDirectory(filePath, LauncherPaths.CustomToolIconsDir);

        public static void CleanupUnusedIconFiles(AppConfig cfg, IEnumerable<string> candidates)
        {
            var referenced = cfg?.Tools?
                .Where(t => !string.IsNullOrWhiteSpace(t?.CustomIconFile))
                .Select(t => t.CustomIconFile);
            KitWebsiteIconService.CleanupUnusedIconFiles(LauncherPaths.CustomToolIconsDir, referenced, candidates);
        }
    }
}

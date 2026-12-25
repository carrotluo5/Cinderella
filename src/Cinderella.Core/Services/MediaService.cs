using System;
using System.IO;
using System.Linq;

namespace Cinderella.Core.Services
{
    public static class MediaService
    {
        private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif" };
        private static readonly string[] VideoExtensions = { ".mp4", ".webm", ".mkv" };

        public static (string Url, string Type) DescribeCustomMedia(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return ("", "");

            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            var type = VideoExtensions.Contains(ext) ? "video" : ImageExtensions.Contains(ext) ? "image" : "";
            if (string.IsNullOrEmpty(type)) return ("", "");

            var dir = Path.GetFullPath(LauncherPaths.CustomMediaDir);
            var full = Path.GetFullPath(filePath);
            if (!full.StartsWith(dir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return ("", "");

            var name = Path.GetFileName(full);
            var ver = File.GetLastWriteTimeUtc(full).Ticks;
            return ($"https://media.cinderella.local/{Uri.EscapeDataString(name)}?v={ver}", type);
        }

        public static string ImportCustomMedia(string serverId, string sourceFilePath)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                throw new FileNotFoundException("找不到指定的媒体文件。", sourceFilePath);

            var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            if (!ImageExtensions.Contains(ext) && !VideoExtensions.Contains(ext))
                throw new InvalidOperationException("仅支持 PNG/JPG/WebP/GIF 图片或 MP4/WebM/MKV 视频文件。");

            Directory.CreateDirectory(LauncherPaths.CustomMediaDir);
            var safeServer = ServerCatalog.GetRequired(serverId).ServerId;
            var destName = $"bg-{safeServer}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
            var destPath = Path.Combine(LauncherPaths.CustomMediaDir, destName);
            File.Copy(sourceFilePath, destPath, overwrite: true);

            // Clean up previous custom media for the same server if stored inside CustomMediaDir.
            var cfg = ConfigStore.Load();
            var oldPath = cfg.Servers.FirstOrDefault(s => s.ServerId == safeServer)?.CustomMediaPath;
            ConfigStore.Update(c =>
            {
                var s = c.Servers.FirstOrDefault(x => x.ServerId == safeServer);
                if (s != null) s.CustomMediaPath = destPath;
            });

            TryDeleteOwnedMedia(oldPath, destPath);
            return destPath;
        }

        public static void ClearCustomMedia(string serverId)
        {
            var safeServer = ServerCatalog.GetRequired(serverId).ServerId;
            string oldPath = null;
            ConfigStore.Update(c =>
            {
                var s = c.Servers.FirstOrDefault(x => x.ServerId == safeServer);
                if (s != null)
                {
                    oldPath = s.CustomMediaPath;
                    s.CustomMediaPath = "";
                }
            });
            TryDeleteOwnedMedia(oldPath, null);
        }

        private static void TryDeleteOwnedMedia(string oldPath, string keepPath)
        {
            if (string.IsNullOrWhiteSpace(oldPath) || string.Equals(oldPath, keepPath, StringComparison.OrdinalIgnoreCase))
                return;
            try
            {
                var dir = Path.GetFullPath(LauncherPaths.CustomMediaDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var full = Path.GetFullPath(oldPath);
                if (full.StartsWith(dir, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    File.Delete(full);
            }
            catch { }
        }
    }
}

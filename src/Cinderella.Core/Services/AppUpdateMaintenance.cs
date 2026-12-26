using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Cinderella.Core.Services
{
    public sealed partial class AppUpdateService
    {
        private const long UpdateLogLimit = 5 * 1024 * 1024;

        public void CompleteSuccessfulStartup()
        {
            try
            {
                var installation = GetInstallationDirectory();
                RecoverCompletedStages(installation);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
            {
                LogHelper.LogError(ex, "AppUpdateStartupMaintenance");
            }
        }

        private static void RecoverCompletedStages(string installation)
        {
            foreach (var stage in Directory.EnumerateDirectories(installation, StagePrefix + "*"))
            {
                if (!Guid.TryParseExact(Path.GetFileName(stage)[StagePrefix.Length..], "N", out _)) continue;
                try
                {
                    var completed = Path.Combine(stage, CompletedMarker);
                    EnsureUnlinked(completed);
                    if (!File.Exists(completed)) continue;
                    for (var attempt = 0; attempt < 8 && !TryDeleteStage(stage); attempt++)
                        Thread.Sleep(500);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    WriteUpdateLog(installation, $"暂时无法清理更新暂存目录：{Path.GetFileName(stage)}", ex);
                }
            }
        }

        internal static bool WriteUpdateLog(string installation, string message, Exception error = null)
        {
            var line = $"[{DateTimeOffset.UtcNow:O}] {message}" + Environment.NewLine;
            if (error != null) line += error + Environment.NewLine;
            return TryWriteUpdateLog(installation, line) ||
                   TryWriteUpdateLog(LauncherPaths.ConfigDir, line);
        }

        private static bool TryWriteUpdateLog(string root, string line)
        {
            try
            {
                var directory = Path.Combine(root, "logs");
                var logPath = Path.Combine(directory, "update.log");
                EnsureUnlinked(logPath);
                Directory.CreateDirectory(directory);
                if (File.Exists(logPath) && new FileInfo(logPath).Length + Encoding.UTF8.GetByteCount(line) > UpdateLogLimit)
                {
                    var previous = Path.Combine(directory, "update.previous.log");
                    EnsureUnlinked(previous);
                    File.Move(logPath, previous, overwrite: true);
                }
                File.AppendAllText(logPath, line, Encoding.UTF8);
                return true;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}

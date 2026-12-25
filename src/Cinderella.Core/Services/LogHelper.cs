using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Cinderella.Core.Services
{
    public static class LogHelper
    {
        private const int MaxMemoryEntries = 1000;
        private const long MaxLogBytes = 5L * 1024 * 1024;
        private static readonly object Sync = new();
        private static readonly Queue<string> Ring = new(MaxMemoryEntries);
        private static long _revision;

        public static long Revision
        {
            get
            {
                lock (Sync) return _revision;
            }
        }

        public static void Log(string message) => Write("INFO", message);

        public static void LogWarn(string message) => Write("WARN", message);

        public static void LogError(Exception ex, string context = "")
        {
            var detail = ex == null ? "null" : $"{ex.GetType().Name}: {ex.Message}";
            Write("ERROR", string.IsNullOrWhiteSpace(context) ? detail : $"[{context}] {detail}");
        }

        public static string ReadAllText(int maxLines = 400)
        {
            lock (Sync)
            {
                var lines = Ring.ToArray();
                if (lines.Length == 0 && File.Exists(LauncherPaths.LogFilePath))
                {
                    try
                    {
                        var diskLines = File.ReadAllLines(LauncherPaths.LogFilePath, Encoding.UTF8);
                        var start = Math.Max(0, diskLines.Length - maxLines);
                        return string.Join(Environment.NewLine, diskLines[start..]);
                    }
                    catch
                    {
                        return "";
                    }
                }

                var takeStart = Math.Max(0, lines.Length - Math.Max(1, maxLines));
                return string.Join(Environment.NewLine, lines[takeStart..]);
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                Ring.Clear();
                _revision++;
                try
                {
                    if (File.Exists(LauncherPaths.LogFilePath))
                        File.WriteAllText(LauncherPaths.LogFilePath, "", new UTF8Encoding(false));
                }
                catch
                {
                    // Ignore log file lock errors on clear.
                }
            }
        }

        private static void Write(string level, string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
            lock (Sync)
            {
                if (Ring.Count >= MaxMemoryEntries) Ring.Dequeue();
                Ring.Enqueue(line);
                _revision++;

                try
                {
                    var path = LauncherPaths.LogFilePath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    if (File.Exists(path) && new FileInfo(path).Length >= MaxLogBytes)
                    {
                        var backup = path + ".bak";
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(path, backup);
                    }
                    File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
                }
                catch
                {
                    // Logging must never crash launcher operations.
                }
            }
        }
    }
}

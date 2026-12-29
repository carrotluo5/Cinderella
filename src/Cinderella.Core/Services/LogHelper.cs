using System;
using LauncherKit.Core.Logging;

namespace Cinderella.Core.Services
{
    public static class LogHelper
    {
        private static readonly RollingLogBuffer Buffer = new(() => LauncherPaths.LogFilePath);

        public static void Log(string message) => Buffer.Log(message);

        public static void LogWarn(string message) => Buffer.LogWarn(message);

        public static void LogError(Exception ex, string context = "") => Buffer.LogError(ex, context);

        public static string ReadAllText(int maxLines = 400) => Buffer.GetRecent(maxLines);

        public static void Clear() => Buffer.Clear();
    }
}

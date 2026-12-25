using System;
using System.IO;

namespace Cinderella.Core.Services
{
    public static class LauncherPaths
    {
        public const string ConfigDirEnvVar = "CINDERELLA_CONFIG_DIR";

        public static string DefaultConfigDir =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Cinderella");

        public static string ConfigDir
        {
            get
            {
                var overrideDir = Environment.GetEnvironmentVariable(ConfigDirEnvVar);
                return string.IsNullOrWhiteSpace(overrideDir) ? DefaultConfigDir : Path.GetFullPath(overrideDir.Trim());
            }
        }

        public static string ConfigFilePath => Path.Combine(ConfigDir, "config.json");
        public static string PlaytimeFilePath => Path.Combine(ConfigDir, "playtime.json");
        public static string LogsDir => Path.Combine(ConfigDir, "logs");
        public static string LogFilePath => Path.Combine(LogsDir, "cinderella.log");
        public static string AccountsDir => Path.Combine(ConfigDir, "accounts");
        public static string CustomMediaDir => Path.Combine(ConfigDir, "CustomMedia");
        public static string CustomToolIconsDir => Path.Combine(ConfigDir, "CustomToolIcons");
        public static string WebView2UserDataDir => Path.Combine(ConfigDir, "WebView2");

        public static void EnsureBaseDirectories()
        {
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(LogsDir);
            Directory.CreateDirectory(AccountsDir);
            Directory.CreateDirectory(CustomMediaDir);
            Directory.CreateDirectory(CustomToolIconsDir);
        }
    }
}

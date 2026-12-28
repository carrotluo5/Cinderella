using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public static class ConfigStore
    {
        private static readonly object Sync = new();
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        public static AppConfig Load()
        {
            lock (Sync)
            {
                var path = LauncherPaths.ConfigFilePath;
                if (!File.Exists(path))
                    return EnsureDefaults(new AppConfig());

                try
                {
                    var text = File.ReadAllText(path, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<AppConfig>(text, JsonOptions) ?? new AppConfig();
                    return EnsureDefaults(cfg);
                }
                catch (Exception ex)
                {
                    LogHelper.LogError(ex, "ConfigStore.Load");
                    var backup = path + ".bak";
                    if (File.Exists(backup))
                    {
                        try
                        {
                            var text = File.ReadAllText(backup, Encoding.UTF8);
                            var cfg = JsonSerializer.Deserialize<AppConfig>(text, JsonOptions) ?? new AppConfig();
                            return EnsureDefaults(cfg);
                        }
                        catch (Exception bakEx)
                        {
                            LogHelper.LogError(bakEx, "ConfigStore.LoadBackup");
                        }
                    }

                    QuarantineCorruptFile(path);
                    return EnsureDefaults(new AppConfig());
                }
            }
        }

        public static AppConfig Update(Action<AppConfig> mutate)
        {
            ArgumentNullException.ThrowIfNull(mutate);
            lock (Sync)
            {
                var cfg = LoadUnlocked();
                mutate(cfg);
                EnsureDefaults(cfg);
                SaveUnlocked(cfg);
                return cfg;
            }
        }

        public static void Save(AppConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            lock (Sync)
            {
                EnsureDefaults(config);
                SaveUnlocked(config);
            }
        }

        private static AppConfig LoadUnlocked()
        {
            var path = LauncherPaths.ConfigFilePath;
            if (!File.Exists(path))
                return EnsureDefaults(new AppConfig());

            try
            {
                var text = File.ReadAllText(path, Encoding.UTF8);
                return EnsureDefaults(JsonSerializer.Deserialize<AppConfig>(text, JsonOptions) ?? new AppConfig());
            }
            catch
            {
                return EnsureDefaults(new AppConfig());
            }
        }

        private static void SaveUnlocked(AppConfig cfg)
        {
            var path = LauncherPaths.ConfigFilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var json = JsonSerializer.Serialize(cfg, JsonOptions);
            WriteAtomicWithBackup(path, json);
        }

        public static void WriteAtomicWithBackup(string targetPath, string content)
        {
            var dir = Path.GetDirectoryName(targetPath)!;
            Directory.CreateDirectory(dir);
            var tempPath = Path.Combine(dir, $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");
            var backupPath = targetPath + ".bak";
            var bytes = new UTF8Encoding(false).GetBytes(content);

            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }

        private static AppConfig EnsureDefaults(AppConfig cfg)
        {
            cfg.Preferences ??= new UiPreferences();
            cfg.Servers ??= new List<ServerEntry>();
            cfg.Tools ??= new List<QuickToolEntry>();

            foreach (var server in cfg.Servers)
            {
                server.Accounts ??= new List<AccountSlot>();
                if (string.IsNullOrWhiteSpace(server.LaunchMode)) server.LaunchMode = "direct";
                if (string.IsNullOrWhiteSpace(server.GraphicsApi)) server.GraphicsApi = "auto";
            }

            if (cfg.Tools.Count == 0)
            {
                cfg.Tools = DefaultTools();
            }
            else
            {
                var retiredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "sp-cn-pay",
                    "sp-global-pay",
                    "sp-bwg-wiki",
                    "sp-bwiki"
                };
                cfg.Tools.RemoveAll(t => t.BuiltIn && retiredIds.Contains(t.Id));

                var defaults = DefaultTools();
                var defaultById = defaults.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
                foreach (var tool in cfg.Tools)
                {
                    if (tool.BuiltIn && defaultById.TryGetValue(tool.Id, out var def))
                    {
                        tool.ServerId = def.ServerId;
                        if (string.IsNullOrWhiteSpace(tool.Url))
                            tool.Url = def.Url;
                        tool.IconKey = tool.IconKey switch
                        {
                            "site" or "globe-gold" or "globe-silver" => "official-site",
                            "wiki" or "book" => def.IconKey,
                            "" or null => def.IconKey,
                            _ => tool.IconKey
                        };
                    }
                }

                var existingIds = cfg.Tools.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var tool in defaults)
                {
                    if (!existingIds.Contains(tool.Id))
                        cfg.Tools.Add(tool);
                }
            }

            return cfg;
        }

        public static bool MatchesServerScope(string toolServerId, string activeServerId)
        {
            if (string.IsNullOrWhiteSpace(toolServerId) || string.IsNullOrWhiteSpace(activeServerId))
                return true;
            var target = activeServerId.Trim();
            foreach (var part in toolServerId.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.Equals(part.Trim(), target, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static List<QuickToolEntry> DefaultTools() => new()
        {
            new QuickToolEntry
            {
                Id = "sp-cn-site",
                Name = "国服官网",
                Url = "https://silverpalace.leyuansu.com/",
                BuiltIn = true,
                Visible = true,
                IconKey = "official-site",
                ServerId = "cn,bilibili"
            },
            new QuickToolEntry
            {
                Id = "sp-global-site",
                Name = "国际服官网",
                Url = "https://silverpalace.elementagames.com/",
                BuiltIn = true,
                Visible = true,
                IconKey = "official-site",
                ServerId = "global"
            },
            new QuickToolEntry
            {
                Id = "sp-prydwen",
                Name = "Prydwen 攻略库",
                Url = "https://www.prydwen.gg/silver-palace/",
                BuiltIn = true,
                Visible = true,
                IconKey = "prydwen",
                ServerId = "global"
            },
            new QuickToolEntry
            {
                Id = "sp-wiki",
                Name = "白银之城 Wiki",
                Url = "https://sp.csxylic.com/",
                BuiltIn = true,
                Visible = true,
                IconKey = "spwiki",
                ServerId = ""
            },
            new QuickToolEntry
            {
                Id = "sp-gucia-map",
                Name = "Gucia 互动地图",
                Url = "https://gucia-library.pages.dev/",
                BuiltIn = true,
                Visible = true,
                IconKey = "gucia-map",
                ServerId = "cn,bilibili"
            },
            new QuickToolEntry
            {
                Id = "sp-tooltip-map",
                Name = "Tooltip 互动地图",
                Url = "https://tooltip.gg/silver-palace/map/",
                BuiltIn = true,
                Visible = true,
                IconKey = "tooltip-map",
                ServerId = "global"
            }
        };

        private static void QuarantineCorruptFile(string path)
        {
            try
            {
                var dest = $"{path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
                File.Move(path, dest);
            }
            catch
            {
                // Ignore quarantine error.
            }
        }
    }
}

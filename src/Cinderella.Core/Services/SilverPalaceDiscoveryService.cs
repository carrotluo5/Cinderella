using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public sealed class GameMetadata
    {
        public string PackageVersion { get; init; } = "";
        public string HotfixVersion { get; init; } = "";
        public string Region { get; init; } = "";
        public string Environment { get; init; } = "";
        public string Platform { get; init; } = "";
        public string InstallDate { get; init; } = "";
    }

    public sealed class DiscoveredServer
    {
        public string ServerId { get; init; } = "";
        public string GameRootPath { get; init; } = "";
        public string LauncherRootPath { get; init; } = "";
        public string LauncherExePath { get; init; } = "";
        public string VersionedLauncherExePath { get; init; } = "";
        public string ShippingExePath { get; init; } = "";
        public GameMetadata Metadata { get; init; } = new();
    }

    public static class SilverPalaceDiscoveryService
    {
        private static readonly Regex VersionRegex = new(@"^\d{1,6}(?:\.\d{1,6}){1,3}$", RegexOptions.Compiled);

        public static List<DiscoveredServer> DiscoverAll()
        {
            var results = new List<DiscoveredServer>();
            foreach (var def in ServerCatalog.All)
            {
                var found = DiscoverServer(def);
                if (found != null) results.Add(found);
            }
            return results;
        }

        public static DiscoveredServer DiscoverServer(ServerDefinition def)
        {
            var launcherSeeds = new List<string>();
            var gameSeeds = new List<string>();

            // 1. %APPDATA%\SilverPalaceLauncher{CN|Global}\game_install_binding.conf.dat
            var appDataDir = GetLauncherAppDataDir(def);
            if (!string.IsNullOrEmpty(appDataDir))
            {
                var bindingPath = Path.Combine(appDataDir, "game_install_binding.conf.dat");
                var boundPath = ReadInstallBindingPath(bindingPath);
                if (!string.IsNullOrWhiteSpace(boundPath))
                    gameSeeds.Add(boundPath);
            }

            // 2. Uninstall registry entries
            foreach (var regPath in ReadUninstallLocations(def.RegistryKeyName))
            {
                launcherSeeds.Add(regPath);
                foreach (var sub in def.GameSubfolders ?? Array.Empty<string>())
                    gameSeeds.Add(Path.Combine(regPath, sub));
                gameSeeds.Add(regPath);
            }

            // 3. Common root drives (D:\, C:\, E:\, Program Files)
            foreach (var root in EnumerateCandidateLauncherRoots(def.LauncherFolderName))
            {
                launcherSeeds.Add(root);
                foreach (var sub in def.GameSubfolders ?? Array.Empty<string>())
                    gameSeeds.Add(Path.Combine(root, sub));
            }

            var gameRoot = gameSeeds
                .Select(NormalizeGameRoot)
                .FirstOrDefault(p => !string.IsNullOrEmpty(p));

            var launcherRoot = launcherSeeds
                .Select(NormalizeLauncherRoot)
                .FirstOrDefault(p => !string.IsNullOrEmpty(p));

            if (string.IsNullOrEmpty(launcherRoot) && !string.IsNullOrEmpty(gameRoot))
            {
                var parent = Path.GetDirectoryName(gameRoot);
                launcherRoot = NormalizeLauncherRoot(parent);
            }

            if (string.IsNullOrEmpty(gameRoot) && string.IsNullOrEmpty(launcherRoot))
                return null;

            return BuildDiscovered(def, gameRoot ?? "", launcherRoot ?? "");
        }

        public static DiscoveredServer InspectConfigured(ServerDefinition def, string configuredGameRoot, string configuredLauncherRoot)
        {
            var gameRoot = NormalizeGameRoot(configuredGameRoot) ?? "";
            var launcherRoot = NormalizeLauncherRoot(configuredLauncherRoot) ?? "";
            if (string.IsNullOrEmpty(launcherRoot) && !string.IsNullOrEmpty(gameRoot))
                launcherRoot = NormalizeLauncherRoot(Path.GetDirectoryName(gameRoot)) ?? "";

            return BuildDiscovered(def, gameRoot, launcherRoot);
        }

        private static DiscoveredServer BuildDiscovered(ServerDefinition def, string gameRoot, string launcherRoot)
        {
            var shippingExe = string.IsNullOrEmpty(gameRoot) ? "" : GetShippingExePath(gameRoot);
            if (!File.Exists(shippingExe)) shippingExe = "";

            var launcherExe = string.IsNullOrEmpty(launcherRoot) ? "" : Path.Combine(launcherRoot, ServerCatalog.LauncherBootstrapExeName);
            if (!File.Exists(launcherExe)) launcherExe = "";

            var versionedExe = string.IsNullOrEmpty(launcherRoot) ? "" : FindNewestVersionedLauncherExe(launcherRoot, def.LauncherExeName) ?? "";
            var meta = string.IsNullOrEmpty(gameRoot) ? new GameMetadata() : ReadGameMetadata(gameRoot);

            return new DiscoveredServer
            {
                ServerId = def.ServerId,
                GameRootPath = gameRoot,
                LauncherRootPath = launcherRoot,
                LauncherExePath = launcherExe,
                VersionedLauncherExePath = versionedExe,
                ShippingExePath = shippingExe,
                Metadata = meta
            };
        }

        public static string GetLauncherAppDataDir(ServerDefinition def)
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return string.IsNullOrWhiteSpace(appData) ? "" : Path.Combine(appData, def.LauncherFolderName);
        }

        public static string GetShippingExePath(string gameRoot) =>
            Path.Combine(gameRoot, "SilverPalace", "Binaries", "Win64", ServerCatalog.ShippingExeName);

        public static string GetHeSdkDir(ServerDefinition def, string gameRoot) =>
            Path.Combine(gameRoot, def.SavedHeSdkRelativePath);

        public static string NormalizeGameRoot(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var cleaned = input.Trim().Trim('"', '\'');
            string path;
            try { path = Path.GetFullPath(cleaned); }
            catch { return null; }

            if (File.Exists(path))
                path = Path.GetDirectoryName(path) ?? path;

            var current = path;
            for (var depth = 0; depth < 6 && !string.IsNullOrEmpty(current); depth++)
            {
                var candidates = new[]
                {
                    current,
                    Path.Combine(current, "Silver Palace"),
                    Path.Combine(current, "Game", "Silver Palace BiliBili"),
                    Path.Combine(current, "Silver Palace BiliBili")
                };
                foreach (var c in candidates)
                {
                    if (File.Exists(GetShippingExePath(c)))
                        return c;
                }
                var parent = Path.GetDirectoryName(current);
                if (string.Equals(parent, current, StringComparison.OrdinalIgnoreCase)) break;
                current = parent;
            }

            return null;
        }

        public static string NormalizeLauncherRoot(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var cleaned = input.Trim().Trim('"', '\'');
            string path;
            try { path = Path.GetFullPath(cleaned); }
            catch { return null; }

            if (File.Exists(path))
                path = Path.GetDirectoryName(path) ?? path;

            var current = path;
            for (var depth = 0; depth < 3 && !string.IsNullOrEmpty(current); depth++)
            {
                if (File.Exists(Path.Combine(current, ServerCatalog.LauncherBootstrapExeName)))
                    return current;
                var parent = Path.GetDirectoryName(current);
                if (string.Equals(parent, current, StringComparison.OrdinalIgnoreCase)) break;
                current = parent;
            }
            return null;
        }

        public static string FindNewestVersionedLauncherExe(string launcherRoot, string exeName)
        {
            if (string.IsNullOrWhiteSpace(launcherRoot) || !Directory.Exists(launcherRoot)) return null;
            try
            {
                var matches = new List<(Version Ver, string DirName, string Path)>();
                foreach (var dir in Directory.GetDirectories(launcherRoot))
                {
                    var name = Path.GetFileName(dir);
                    var candidate = Path.Combine(dir, exeName);
                    if (!File.Exists(candidate)) continue;
                    var parsed = ParseNumericVersion(name);
                    matches.Add((parsed ?? new Version(0, 0), name, candidate));
                }

                return matches
                    .OrderByDescending(m => m.Ver)
                    .ThenByDescending(m => m.DirName, StringComparer.OrdinalIgnoreCase)
                    .Select(m => m.Path)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        public static string ReadInstallBindingPath(string bindingFilePath)
        {
            var dict = ReadChecksummedKeyValueArrayFile(bindingFilePath);
            if (dict != null && dict.TryGetValue("SilverPalacerPath", out var path) && !string.IsNullOrWhiteSpace(path))
                return path.Replace('/', Path.DirectorySeparatorChar);
            return null;
        }

        public static GameMetadata ReadGameMetadata(string gameRoot)
        {
            var confPath = Path.Combine(gameRoot, "SDKGamedata", "Version", "game.conf.dat");
            var dict = ReadChecksummedKeyValueArrayFile(confPath) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var hotfix = "";
            var versionTxtPath = Path.Combine(gameRoot, "SilverPalace", "Saved", "Version", "Version.txt");
            if (File.Exists(versionTxtPath))
            {
                try
                {
                    var txt = File.ReadAllText(versionTxtPath, Encoding.ASCII).Trim();
                    if (VersionRegex.IsMatch(txt)) hotfix = txt;
                }
                catch { }
            }

            dict.TryGetValue("gamePackageVersion", out var pkgVer);
            dict.TryGetValue("gamePackageRegion", out var region);
            dict.TryGetValue("gamePackageEnv", out var env);
            dict.TryGetValue("gamePackagePlatform", out var platform);
            dict.TryGetValue("GameInstallTime", out var installDate);

            // Fallback to LaunchEnv.ini if region/env absent.
            if (string.IsNullOrEmpty(region) || string.IsNullOrEmpty(env))
            {
                var iniPath = Path.Combine(gameRoot, "SilverPalace", "Saved", "Env", "LaunchEnv.ini");
                if (File.Exists(iniPath))
                {
                    try
                    {
                        foreach (var line in File.ReadAllLines(iniPath, Encoding.UTF8))
                        {
                            var idx = line.IndexOf('=');
                            if (idx <= 0) continue;
                            var k = line[..idx].Trim();
                            var v = line[(idx + 1)..].Trim();
                            if (string.IsNullOrEmpty(env) && k.Equals("LaunchEnv", StringComparison.OrdinalIgnoreCase)) env = v;
                            if (string.IsNullOrEmpty(region) && k.Equals("LaunchRegion", StringComparison.OrdinalIgnoreCase)) region = v;
                        }
                    }
                    catch { }
                }
            }

            return new GameMetadata
            {
                PackageVersion = pkgVer ?? "",
                HotfixVersion = hotfix,
                Region = region ?? "",
                Environment = env ?? "",
                Platform = platform ?? "",
                InstallDate = installDate ?? ""
            };
        }

        public static Dictionary<string, string> ReadChecksummedKeyValueArrayFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
            try
            {
                var fi = new FileInfo(filePath);
                if (fi.Length == 0 || fi.Length > 256 * 1024) return null;

                var raw = File.ReadAllText(filePath, Encoding.UTF8);
                if (raw.StartsWith('\uFEFF')) raw = raw[1..];
                var lines = raw.Split('\n');
                if (lines.Length < 2) return null;

                var jsonLine = lines[0];
                var trimmedLine = jsonLine.TrimEnd('\r');
                var expectedDigest = lines[1].Trim().ToLowerInvariant();
                if (expectedDigest.Length != 64) return null;

                var hashRaw = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jsonLine))).ToLowerInvariant();
                var hashTrim = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(trimmedLine))).ToLowerInvariant();
                if (hashRaw != expectedDigest && hashTrim != expectedDigest)
                    return null;

                using var doc = JsonDocument.Parse(trimmedLine);
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

                var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    foreach (var prop in item.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String)
                            result[prop.Name] = prop.Value.GetString() ?? "";
                        else if (prop.Value.ValueKind == JsonValueKind.Number)
                            result[prop.Name] = prop.Value.GetRawText();
                    }
                }
                return result;
            }
            catch
            {
                return null;
            }
        }

        public static void EnsureServersInitialized()
        {
            var cfg = ConfigStore.Load();
            var existingIds = cfg.Servers
                .Select(s => s.ServerId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missingDefs = ServerCatalog.All
                .Where(d => !existingIds.Contains(d.ServerId))
                .ToList();
            if (missingDefs.Count == 0) return;

            var discoveredById = new Dictionary<string, DiscoveredServer>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in missingDefs)
            {
                var found = DiscoverServer(def);
                if (found != null) discoveredById[def.ServerId] = found;
            }

            var isFresh = cfg.Servers.Count == 0;
            ConfigStore.Update(c =>
            {
                var present = c.Servers.ToDictionary(s => s.ServerId, StringComparer.OrdinalIgnoreCase);
                var addedAny = false;
                foreach (var def in ServerCatalog.All)
                {
                    if (present.ContainsKey(def.ServerId)) continue;
                    discoveredById.TryGetValue(def.ServerId, out var found);
                    present[def.ServerId] = new ServerEntry
                    {
                        ServerId = def.ServerId,
                        DisplayName = def.DisplayName,
                        GameRootPath = found?.GameRootPath ?? "",
                        LauncherRootPath = found?.LauncherRootPath ?? "",
                        LaunchMode = "direct",
                        GraphicsApi = "auto",
                        AccountSwitchEnabled = true
                    };
                    addedAny = true;
                }

                if (!addedAny) return;

                var ordered = new List<ServerEntry>(present.Count);
                foreach (var def in ServerCatalog.All)
                {
                    if (present.Remove(def.ServerId, out var entry))
                        ordered.Add(entry);
                }
                ordered.AddRange(present.Values);
                c.Servers = ordered;

                if (isFresh)
                {
                    var firstInstalled = c.Servers.FirstOrDefault(s => !string.IsNullOrEmpty(s.GameRootPath));
                    if (firstInstalled != null) c.Preferences.SelectedServerId = firstInstalled.ServerId;
                }
            });
        }

        public static void RescanAllServers()
        {
            var discovered = DiscoverAll();
            ConfigStore.Update(c =>
            {
                foreach (var def in ServerCatalog.All)
                {
                    var found = discovered.FirstOrDefault(d => d.ServerId == def.ServerId);
                    var existing = c.Servers.FirstOrDefault(s => string.Equals(s.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase));
                    if (existing == null)
                    {
                        c.Servers.Add(new ServerEntry
                        {
                            ServerId = def.ServerId,
                            DisplayName = def.DisplayName,
                            GameRootPath = found?.GameRootPath ?? "",
                            LauncherRootPath = found?.LauncherRootPath ?? "",
                            LaunchMode = "direct",
                            GraphicsApi = "auto",
                            AccountSwitchEnabled = true
                        });
                    }
                    else if (found != null)
                    {
                        if (string.IsNullOrEmpty(existing.GameRootPath) || !File.Exists(GetShippingExePath(existing.GameRootPath)))
                            existing.GameRootPath = found.GameRootPath;
                        if (string.IsNullOrEmpty(existing.LauncherRootPath) || !Directory.Exists(existing.LauncherRootPath))
                            existing.LauncherRootPath = found.LauncherRootPath;
                    }
                }
            });
        }

        private static Version ParseNumericVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var m = Regex.Match(text.Trim(), @"^(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success) return null;
            var major = int.Parse(m.Groups[1].Value);
            var minor = int.Parse(m.Groups[2].Value);
            var build = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
            var rev = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : 0;
            return new Version(major, minor, build, rev);
        }

        private static IEnumerable<string> EnumerateCandidateLauncherRoots(string folderName)
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                var root = drive.RootDirectory.FullName;
                yield return Path.Combine(root, folderName);
                yield return Path.Combine(root, "Games", folderName);
                yield return Path.Combine(root, "Program Files", folderName);
                yield return Path.Combine(root, "Program Files (x86)", folderName);
            }
        }

        private static IEnumerable<string> ReadUninstallLocations(string keyName)
        {
            var found = new List<string>();
            var views = new[]
            {
                (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + keyName),
                (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + keyName),
                (RegistryHive.CurrentUser, RegistryView.Default, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + keyName)
            };
            foreach (var (hive, view, subKey) in views)
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var key = baseKey.OpenSubKey(subKey);
                    var val = key?.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrWhiteSpace(val)) found.Add(val);
                }
                catch { }
            }
            return found;
        }
    }
}

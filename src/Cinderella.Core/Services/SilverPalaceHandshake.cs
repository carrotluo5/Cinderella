using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Cinderella.Core.Services
{
    public sealed class HandshakeConstants : IDisposable
    {
        public byte[] Key { get; }
        public byte[] Iv { get; }
        public string Env { get; }

        public HandshakeConstants(byte[] key, byte[] iv, string env)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Iv = iv ?? throw new ArgumentNullException(nameof(iv));
            Env = env ?? throw new ArgumentNullException(nameof(env));
        }

        public void Dispose()
        {
            CryptographicOperations.ZeroMemory(Key);
            CryptographicOperations.ZeroMemory(Iv);
        }
    }

    public sealed record HandshakePayload(string MappingName, string KeyArgument, string SealedJsonBase64);

    public static class SilverPalaceHandshake
    {
        public const string MappingPrefix = "SilverPalace_";
        public const int MappingSize = 2048;

        private static readonly Regex PrintableRunRegex = new(@"[\x20-\x7e]+", RegexOptions.Compiled);
        private static readonly Regex Base64RunRegex = new(@"[A-Za-z0-9+/]{32}", RegexOptions.Compiled);
        private static readonly Regex EnvIdRegex = new(@"^[a-z][a-z0-9_]{4,40}$", RegexOptions.Compiled);

        private static readonly JsonSerializerOptions PayloadJsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static HandshakeConstants ExtractConstantsFromFile(string launcherExePath, string updaterPrefix)
        {
            if (string.IsNullOrWhiteSpace(launcherExePath) || !File.Exists(launcherExePath))
                throw new FileNotFoundException("找不到官方启动器主程序。", launcherExePath);

            var data = File.ReadAllBytes(launcherExePath);
            return ExtractConstants(data, updaterPrefix);
        }

        public static HandshakeConstants ExtractConstants(byte[] launcherExeBytes, string updaterPrefix)
        {
            ArgumentNullException.ThrowIfNull(launcherExeBytes);
            var text = Encoding.Latin1.GetString(launcherExeBytes);

            var b64Candidates = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Base64RunRegex.Matches(text))
                b64Candidates.Add(m.Value);

            var runs = new List<(int Start, string Text)>();
            var keyRuns = new List<(int Start, string Text)>();
            var ivRuns = new List<(int Start, string Text)>();

            foreach (Match m in PrintableRunRegex.Matches(text))
            {
                var value = m.Value;
                runs.Add((m.Index, value));
                if (value.Length == 24)
                {
                    var encoded = Convert.ToBase64String(Encoding.ASCII.GetBytes(value));
                    if (b64Candidates.Contains(encoded))
                        keyRuns.Add((m.Index, value));
                }
                else if (value.Length == 16)
                {
                    ivRuns.Add((m.Index, value));
                }
            }

            var pairs = new List<(string Iv, string Key)>();
            foreach (var (keyStart, keyText) in keyRuns)
            {
                foreach (var (ivStart, ivText) in ivRuns)
                {
                    var gap = keyStart - (ivStart + 16);
                    if (gap > 0 && gap <= 16)
                        pairs.Add((ivText, keyText));
                }
            }

            if (pairs.Count != 1)
                throw new InvalidOperationException($"无法从官方启动器中定位唯一的握手参数对（匹配到 {pairs.Count} 组）。");

            var envSet = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 1; i < runs.Count; i++)
            {
                var (start, runText) = runs[i];
                if (!runText.StartsWith(updaterPrefix, StringComparison.Ordinal) ||
                    !runText.EndsWith("UpdateServer", StringComparison.Ordinal))
                    continue;
                var (prevStart, prevText) = runs[i - 1];
                if (start - (prevStart + prevText.Length) <= 8 && EnvIdRegex.IsMatch(prevText))
                    envSet.Add(prevText);
            }

            if (envSet.Count != 1)
                throw new InvalidOperationException($"无法从官方启动器中定位唯一的区服标识（匹配到 {envSet.Count} 个）。");

            return new HandshakeConstants(
                Encoding.ASCII.GetBytes(pairs[0].Key),
                Encoding.ASCII.GetBytes(pairs[0].Iv),
                envSet.Single());
        }

        public static string ResolveDeviceUdid(ServerDefinition def, string overrideUdid = null, string versionedLauncherExePath = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideUdid))
                return overrideUdid.Trim();

            var fromReg = TryReadDeviceUdidFromRegistry(def.RegistryKeyName);
            if (!string.IsNullOrWhiteSpace(fromReg))
                return fromReg;

            var fromMeta = TryReadUdidFromMonitorMeta(versionedLauncherExePath);
            if (!string.IsNullOrWhiteSpace(fromMeta))
                return fromMeta;

            if (string.Equals(def.ServerId, ServerCatalog.BilibiliId, StringComparison.OrdinalIgnoreCase))
            {
                var fromCnReg = TryReadDeviceUdidFromRegistry(ServerCatalog.Cn.RegistryKeyName);
                if (!string.IsNullOrWhiteSpace(fromCnReg))
                    return fromCnReg;
            }

            var generated = Convert.ToHexString(RandomNumberGenerator.GetBytes(18)).ToLowerInvariant();
            ConfigStore.Update(c =>
            {
                var s = c.Servers.FirstOrDefault(x => string.Equals(x.ServerId, def.ServerId, StringComparison.OrdinalIgnoreCase));
                if (s != null && string.IsNullOrWhiteSpace(s.DeviceUdidOverride))
                    s.DeviceUdidOverride = generated;
            });
            return generated;
        }

        internal static string TryReadUdidFromMonitorMeta(string versionedLauncherExePath)
        {
            if (string.IsNullOrWhiteSpace(versionedLauncherExePath)) return null;
            try
            {
                var dir = Path.GetDirectoryName(versionedLauncherExePath);
                if (string.IsNullOrEmpty(dir)) return null;
                var metaPath = Path.Combine(dir, "hesdk_monitor_meta.json");
                if (!File.Exists(metaPath)) return null;
                using var doc = JsonDocument.Parse(File.ReadAllText(metaPath, Encoding.UTF8));
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("udid", out var udidProp) &&
                    udidProp.ValueKind == JsonValueKind.String)
                {
                    var val = udidProp.GetString()?.Trim();
                    return string.IsNullOrWhiteSpace(val) ? null : val;
                }
            }
            catch { }
            return null;
        }

        private static string TryReadDeviceUdidFromRegistry(string registryKeyName)
        {
            if (string.IsNullOrWhiteSpace(registryKeyName)) return null;
            var registryPaths = new[]
            {
                (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Happyelements\" + registryKeyName),
                (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Happyelements\" + registryKeyName),
                (RegistryHive.CurrentUser, RegistryView.Default, @"SOFTWARE\happyelements\" + registryKeyName)
            };

            foreach (var (hive, view, subKey) in registryPaths)
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var key = baseKey.OpenSubKey(subKey);
                    var val = key?.GetValue("DeviceUDID") as string;
                    if (!string.IsNullOrWhiteSpace(val)) return val.Trim();
                }
                catch { }
            }
            return null;
        }

        public static string ResolveMacAddress()
        {
            var cached = ConfigStore.Load().Preferences.AdapterMacCache;
            if (!string.IsNullOrWhiteSpace(cached) && Regex.IsMatch(cached, @"^([0-9A-F]{2}:){5}[0-9A-F]{2}$"))
                return cached;

            try
            {
                var nic = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n =>
                        n.OperationalStatus == OperationalStatus.Up &&
                        n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) &&
                        n.GetPhysicalAddress().GetAddressBytes().Length == 6);
                if (nic != null)
                {
                    var mac = string.Join(':', nic.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")));
                    ConfigStore.Update(c => c.Preferences.AdapterMacCache = mac);
                    return mac;
                }
            }
            catch { }

            return "";
        }

        private sealed record HandshakeHandoffPayload(
            [property: JsonPropertyName("InstallDir")] string InstallDir,
            [property: JsonPropertyName("Ticket")] string Ticket,
            [property: JsonPropertyName("Timestamp")] long Timestamp,
            [property: JsonPropertyName("env")] string Env,
            [property: JsonPropertyName("account")] string Account,
            [property: JsonPropertyName("SubPlatform")] string SubPlatform,
            [property: JsonPropertyName("TrackId")] string TrackId,
            [property: JsonPropertyName("DeviceUDID")] string DeviceUdid,
            [property: JsonPropertyName("IpcPipeName")] string IpcPipeName,
            [property: JsonPropertyName("ClickId")] string ClickId,
            [property: JsonPropertyName("heEpicEnv")] string HeEpicEnv);

        public static HandshakePayload BuildHandoff(
            HandshakeConstants constants,
            string gameRoot,
            string deviceUdid,
            string subPlatform,
            string macAddress,
            DateTime? now = null)
        {
            ArgumentNullException.ThrowIfNull(constants);
            var moment = now ?? DateTime.Now;
            var timestamp = new DateTimeOffset(moment).ToUnixTimeSeconds();
            var stamp = moment.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var mappingName = MappingPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var clickId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var keyB64 = Convert.ToBase64String(constants.Key);

            var payload = new HandshakeHandoffPayload(
                InstallDir: Path.GetFullPath(gameRoot),
                Ticket: $"||{macAddress ?? ""}|{stamp}|{keyB64}",
                Timestamp: timestamp,
                Env: constants.Env,
                Account: "",
                SubPlatform: subPlatform ?? "",
                TrackId: "",
                DeviceUdid: deviceUdid ?? "",
                IpcPipeName: "",
                ClickId: clickId,
                HeEpicEnv: "");

            var jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, PayloadJsonOptions));
            var sealedPayload = Seal(jsonBytes, constants.Key, constants.Iv);
            CryptographicOperations.ZeroMemory(jsonBytes);

            if (Encoding.ASCII.GetByteCount(sealedPayload) >= MappingSize)
                throw new InvalidOperationException("直启握手载荷超过共享内存容量上限。");

            var keyArg = Seal(Encoding.ASCII.GetBytes(mappingName), constants.Key, constants.Iv);
            return new HandshakePayload(mappingName, keyArg, sealedPayload);
        }

        public static string Seal(byte[] plaintext, byte[] key, byte[] iv)
        {
            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var enc = aes.CreateEncryptor();
            var cipher = enc.TransformFinalBlock(plaintext, 0, plaintext.Length);
            return Convert.ToBase64String(cipher);
        }

        public static byte[] Unseal(string base64Cipher, byte[] key, byte[] iv)
        {
            var cipher = Convert.FromBase64String(base64Cipher);
            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var dec = aes.CreateDecryptor();
            return dec.TransformFinalBlock(cipher, 0, cipher.Length);
        }
    }
}

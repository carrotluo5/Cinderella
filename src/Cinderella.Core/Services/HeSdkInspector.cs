using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public sealed class HeSdkAccountRecord
    {
        public string Source { get; init; } = "";
        public string SdkUidHash { get; init; } = "";
        public string ChannelUid { get; init; } = "";
        public string Nickname { get; init; } = "";
        public string ChannelName { get; init; } = "";
        public string GameServerId { get; init; } = "";
        public string RoleId { get; init; } = "";
        public long UserLoginTime { get; init; }
        public long ExpireTime { get; init; }
        public string FileName { get; init; } = "";

        public bool IsExpired => ExpireTime > 0 && ExpireTime <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public DetectedHeSdkAccountDto ToDto(string matchedSlotId = "") => new()
        {
            Source = Source,
            SdkUidHash = SdkUidHash,
            Nickname = Nickname,
            ChannelName = ChannelName,
            GameServerId = GameServerId,
            RoleId = RoleId,
            UserLoginTime = UserLoginTime,
            ExpireTime = ExpireTime,
            IsExpired = IsExpired,
            MatchedSlotId = matchedSlotId,
            FileName = FileName
        };
    }

    public sealed class HeSdkInspection
    {
        public bool SdkDirExists { get; init; }
        public bool HasMasterKey { get; init; }
        public HeSdkAccountRecord ActiveAccount { get; init; }
        public List<HeSdkAccountRecord> CachedAccounts { get; init; } = new();
        public string Error { get; init; } = "";
    }

    public static class HeSdkInspector
    {
        private const string OneKeyEntry = "HeSDKAccount.HeSDKUserInfo_onekey";
        private const string GameServerIdEntry = "HeSDKUserInfo.HeSDKGameServerId";
        private const string GameRoleIdEntry = "HeSDKUserInfo.HeSDKGameRoleId";

        public static HeSdkInspection Inspect(string heSdkDir)
        {
            if (string.IsNullOrWhiteSpace(heSdkDir) || !Directory.Exists(heSdkDir))
                return new HeSdkInspection { SdkDirExists = false };

            var dataDir = Path.Combine(heSdkDir, "Data");
            var mkPath = Path.Combine(dataDir, ".kv_mk.bin");
            var kvPath = Path.Combine(dataDir, "HeSDK");
            var crcPath = Path.Combine(dataDir, "HeSDK.crc");
            var hasMk = File.Exists(mkPath);

            if (!hasMk)
            {
                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = false
                };
            }

            byte[] key = null;
            byte[] iv = null;
            try
            {
                (key, iv) = DeriveAesKeyIvFromDpapiFile(mkPath);
                HeSdkAccountRecord active = null;
                var cached = new List<HeSdkAccountRecord>();

                if (File.Exists(kvPath) && File.Exists(crcPath))
                {
                    var kvBytes = ReadFileShared(kvPath);
                    var crcBytes = ReadFileShared(crcPath);
                    var items = HeSdkKvParser.Parse(kvBytes, crcBytes);

                    var kvServerId = items.TryGetValue(GameServerIdEntry, out var sBytes) ? HeSdkKvParser.DecodeString(sBytes) : "";
                    var kvRoleId = items.TryGetValue(GameRoleIdEntry, out var rBytes) ? HeSdkKvParser.DecodeString(rBytes) : "";

                    if (items.TryGetValue(OneKeyEntry, out var oneKeyBytes))
                    {
                        var b64 = HeSdkKvParser.DecodeString(oneKeyBytes);
                        active = DecryptAccountRecord(b64, key, iv, "active", "HeSDK", kvServerId, kvRoleId);
                    }
                }

                var userDataDir = Path.Combine(heSdkDir, "UserData");
                if (Directory.Exists(userDataDir))
                {
                    foreach (var file in Directory.GetFiles(userDataDir, "*.u"))
                    {
                        try
                        {
                            var b64 = Encoding.UTF8.GetString(ReadFileShared(file)).TrimStart('\uFEFF').Trim();
                            var rec = DecryptAccountRecord(b64, key, iv, "cached", Path.GetFileName(file), "", "");
                            if (rec == null) continue;
                            if (active != null && !string.IsNullOrEmpty(active.SdkUidHash) &&
                                string.Equals(active.SdkUidHash, rec.SdkUidHash, StringComparison.OrdinalIgnoreCase))
                                continue;
                            cached.Add(rec);
                        }
                        catch
                        {
                            // Skip unreadable cached user files safely.
                        }
                    }
                }

                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = true,
                    ActiveAccount = active,
                    CachedAccounts = cached.OrderByDescending(c => c.UserLoginTime).ToList()
                };
            }
            catch (Exception ex)
            {
                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = true,
                    Error = $"解析本地 HeSDK 登录态失败：{ex.GetType().Name}"
                };
            }
            finally
            {
                if (key != null) CryptographicOperations.ZeroMemory(key);
                if (iv != null) CryptographicOperations.ZeroMemory(iv);
            }
        }

        public static (byte[] Key, byte[] Iv) DeriveAesKeyIvFromDpapiFile(string masterKeyFilePath)
        {
            var encrypted = ReadFileShared(masterKeyFilePath);
            byte[] plainMk = null;
            byte[] hash = null;
            try
            {
                plainMk = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                hash = SHA256.HashData(plainMk);
                var hex = Convert.ToHexString(hash).ToLowerInvariant();
                return (Encoding.ASCII.GetBytes(hex.Substring(0, 24)), Encoding.ASCII.GetBytes(hex.Substring(24, 16)));
            }
            finally
            {
                if (plainMk != null) CryptographicOperations.ZeroMemory(plainMk);
                if (hash != null) CryptographicOperations.ZeroMemory(hash);
            }
        }

        public static (string GameServerId, string RoleId) ReadGameServerAndRole(string heSdkDir)
        {
            if (string.IsNullOrWhiteSpace(heSdkDir) || !Directory.Exists(heSdkDir))
                return ("", "");
            var dataDir = Path.Combine(heSdkDir, "Data");
            var kvPath = Path.Combine(dataDir, "HeSDK");
            var crcPath = Path.Combine(dataDir, "HeSDK.crc");
            if (!File.Exists(kvPath) || !File.Exists(crcPath))
                return ("", "");
            try
            {
                var items = HeSdkKvParser.Parse(ReadFileShared(kvPath), ReadFileShared(crcPath));
                var serverId = items.TryGetValue(GameServerIdEntry, out var sBytes) ? HeSdkKvParser.DecodeString(sBytes) : "";
                var roleId = items.TryGetValue(GameRoleIdEntry, out var rBytes) ? HeSdkKvParser.DecodeString(rBytes) : "";
                return (serverId ?? "", roleId ?? "");
            }
            catch
            {
                return ("", "");
            }
        }

        public static string ComputeSdkUidHash(string rawSdkUid)
        {
            if (string.IsNullOrWhiteSpace(rawSdkUid)) return "";
            var bytes = Encoding.UTF8.GetBytes(rawSdkUid.Trim());
            var digest = SHA256.HashData(bytes);
            return Convert.ToHexString(digest).Substring(0, 16);
        }

        private static HeSdkAccountRecord DecryptAccountRecord(
            string base64Cipher, byte[] key, byte[] iv, string source, string fileName, string fallbackServerId, string fallbackRoleId)
        {
            if (string.IsNullOrWhiteSpace(base64Cipher)) return null;
            byte[] cipherBytes = null;
            byte[] plainBytes = null;
            try
            {
                cipherBytes = Convert.FromBase64String(base64Cipher.Trim());
                using var aes = Aes.Create();
                aes.Key = key;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var dec = aes.CreateDecryptor();
                plainBytes = dec.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);

                using var doc = JsonDocument.Parse(plainBytes);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return null;

                // Strictly copy only non-secret identity metadata; NEVER copy ChannelToken/HeiToken/raw SdkUid!
                var rawUid = GetString(root, "SdkUid");
                var uidHash = ComputeSdkUidHash(rawUid);
                if (string.IsNullOrEmpty(uidHash)) return null;

                var serverId = !string.IsNullOrEmpty(fallbackServerId) ? fallbackServerId : GetString(root, "ServerId");
                return new HeSdkAccountRecord
                {
                    Source = source,
                    SdkUidHash = uidHash,
                    ChannelUid = GetString(root, "ChannelUid"),
                    Nickname = GetString(root, "Nickname"),
                    ChannelName = GetString(root, "ChannelName"),
                    GameServerId = serverId,
                    RoleId = fallbackRoleId ?? "",
                    UserLoginTime = GetLong(root, "UserLoginTime"),
                    ExpireTime = GetLong(root, "ExpireTime"),
                    FileName = fileName
                };
            }
            finally
            {
                if (cipherBytes != null) CryptographicOperations.ZeroMemory(cipherBytes);
                if (plainBytes != null) CryptographicOperations.ZeroMemory(plainBytes);
            }
        }

        private static byte[] ReadFileShared(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            return ms.ToArray();
        }

        private static string GetString(JsonElement obj, string name)
        {
            if (!obj.TryGetProperty(name, out var p)) return "";
            return p.ValueKind switch
            {
                JsonValueKind.String => p.GetString() ?? "",
                JsonValueKind.Number => p.GetRawText(),
                _ => ""
            };
        }

        private static long GetLong(JsonElement obj, string name)
        {
            if (!obj.TryGetProperty(name, out var p)) return 0;
            if (p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var val)) return val;
            if (p.ValueKind == JsonValueKind.String && long.TryParse(p.GetString(), out var parsed)) return parsed;
            return 0;
        }
    }
}

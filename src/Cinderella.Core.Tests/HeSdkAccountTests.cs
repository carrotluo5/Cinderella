using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Services;
using Xunit;

namespace Cinderella.Core.Tests
{
    [CollectionDefinition("ConfigAndLogs", DisableParallelization = true)]
    public sealed class ConfigCollection { }

    [Collection("ConfigAndLogs")]
    public sealed class HeSdkAccountTests : IDisposable
    {
        private readonly string _tempRoot;
        private readonly string _configDir;
        private readonly string _gameRoot;
        private readonly string _heSdkDir;
        private readonly string _prevEnv;

        public HeSdkAccountTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "cinderella-hesdk-" + Guid.NewGuid().ToString("N"));
            _configDir = Path.Combine(_tempRoot, "config");
            _gameRoot = Path.Combine(_tempRoot, "Silver Palace");
            _heSdkDir = SilverPalaceDiscoveryService.GetHeSdkDir(ServerCatalog.Cn, _gameRoot);
            Directory.CreateDirectory(Path.Combine(_heSdkDir, "Data"));
            Directory.CreateDirectory(Path.Combine(_heSdkDir, "UserData"));

            _prevEnv = Environment.GetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar);
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _configDir);
            HeSdkAccountService.IsServerRunningProbe = _ => false;

            ConfigStore.Save(new Models.AppConfig
            {
                Servers = { new Models.ServerEntry { ServerId = "cn", DisplayName = "国服", GameRootPath = _gameRoot, AccountSwitchEnabled = true } }
            });
        }

        public void Dispose()
        {
            HeSdkAccountService.IsServerRunningProbe = _ => false;
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _prevEnv);
            if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
        }

        private static byte[] EncodeVarint(int value)
        {
            using var ms = new MemoryStream();
            var v = (uint)value;
            while (v >= 0x80) { ms.WriteByte((byte)((v & 0x7F) | 0x80)); v >>= 7; }
            ms.WriteByte((byte)v);
            return ms.ToArray();
        }

        private static byte[] BuildKvString(string s)
        {
            var utf8 = Encoding.UTF8.GetBytes(s);
            var len = EncodeVarint(utf8.Length);
            var buf = new byte[len.Length + utf8.Length];
            Buffer.BlockCopy(len, 0, buf, 0, len.Length);
            Buffer.BlockCopy(utf8, 0, buf, len.Length, utf8.Length);
            return buf;
        }

        private void WriteSyntheticHeSdkState(string uid, string nickname, string cachedUid = null, string cachedNick = null)
        {
            var mk = Encoding.UTF8.GetBytes("synthetic-master-key-32bytes-ok!");
            var mkProtected = ProtectedData.Protect(mk, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(Path.Combine(_heSdkDir, "Data", ".kv_mk.bin"), mkProtected);

            var hex = Convert.ToHexString(SHA256.HashData(mk)).ToLowerInvariant();
            var key = Encoding.ASCII.GetBytes(hex.Substring(0, 24));
            var iv = Encoding.ASCII.GetBytes(hex.Substring(24, 16));

            string EncryptJson(string u, string nick, long loginTime) =>
                SilverPalaceHandshake.Seal(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
                {
                    SdkUid = u,
                    ChannelUid = "chan-" + u,
                    Nickname = nick,
                    ChannelName = "mobile",
                    ServerId = "975",
                    ChannelToken = "SECRET_TOKEN_SHOULD_NEVER_LEAK",
                    HeiToken = "SECRET_HEI_SHOULD_NEVER_LEAK",
                    UserLoginTime = loginTime,
                    ExpireTime = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeMilliseconds()
                })), key, iv);

            using var body = new MemoryStream();
            void Put(string k, string v)
            {
                var kb = Encoding.UTF8.GetBytes(k);
                var kl = EncodeVarint(kb.Length);
                var vb = BuildKvString(v);
                var vl = EncodeVarint(vb.Length);
                body.Write(kl); body.Write(kb); body.Write(vl); body.Write(vb);
            }

            body.WriteByte(0); // initial mmkv marker varint
            Put("HeSDKAccount.HeSDKUserInfo_onekey", EncryptJson(uid, nickname, 1798041055));
            Put("HeSDKUserInfo.HeSDKGameServerId", "975");
            Put("HeSDKUserInfo.HeSDKGameRoleId", "1000012345");

            var bodyBytes = body.ToArray();
            var kv = new byte[4 + bodyBytes.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(bodyBytes.Length), 0, kv, 0, 4);
            Buffer.BlockCopy(bodyBytes, 0, kv, 4, bodyBytes.Length);
            File.WriteAllBytes(Path.Combine(_heSdkDir, "Data", "HeSDK"), kv);

            var crc = new byte[40];
            Buffer.BlockCopy(BitConverter.GetBytes(4), 0, crc, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(bodyBytes.Length), 0, crc, 28, 4);
            File.WriteAllBytes(Path.Combine(_heSdkDir, "Data", "HeSDK.crc"), crc);

            var userDataDir = Path.Combine(_heSdkDir, "UserData");
            Directory.CreateDirectory(userDataDir);
            foreach (var f in Directory.GetFiles(userDataDir, "*.u")) File.Delete(f);
            if (cachedUid != null)
            {
                File.WriteAllText(Path.Combine(userDataDir, "cached.u"), EncryptJson(cachedUid, cachedNick ?? "", 1798014736), new UTF8Encoding(false));
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task DetectsActiveAndCachedAccountsWithoutLeakingTokens()
        {
            WriteSyntheticHeSdkState("uid-alpha", "侦探一号", "uid-beta", "侦探二号");

            var state = HeSdkAccountService.GetState("cn");
            Assert.NotNull(state.ActiveDetected);
            Assert.Equal("侦探一号", state.ActiveDetected.Nickname);
            Assert.Single(state.CachedDetected);
            Assert.Equal("侦探二号", state.CachedDetected[0].Nickname);

            // Ensure serialized DTO contains zero secrets or raw SdkUid.
            var json = JsonSerializer.Serialize(state);
            Assert.DoesNotContain("SECRET_TOKEN_SHOULD_NEVER_LEAK", json);
            Assert.DoesNotContain("SECRET_HEI_SHOULD_NEVER_LEAK", json);
            Assert.DoesNotContain("uid-alpha", json);
            Assert.DoesNotContain("uid-beta", json);

            // Import A, prepare new login (clears live safely with backup), import B, switch back to A.
            var afterImportA = await HeSdkAccountService.ImportActiveAccountAsync("cn", "主号A");
            Assert.Single(afterImportA.Accounts);
            var slotA = afterImportA.Accounts[0].Id;

            var afterClear = await HeSdkAccountService.PrepareNewAccountLoginAsync("cn");
            Assert.Null(afterClear.ActiveDetected);
            Assert.True(Directory.Exists(Path.Combine(HeSdkAccountService.GetServerAccountsRoot("cn"), "_last_before_clear", "Data")));

            WriteSyntheticHeSdkState("uid-beta", "侦探二号");
            var afterImportB = await HeSdkAccountService.ImportActiveAccountAsync("cn", "小号B");
            Assert.Equal(2, afterImportB.Accounts.Count);

            var afterSwitch = await HeSdkAccountService.ApplySnapshotAsync("cn", slotA);
            Assert.Equal("侦探一号", afterSwitch.ActiveDetected.Nickname);
            Assert.Equal(slotA, afterSwitch.ActiveSlotId);
        }

        [Fact]
        public async System.Threading.Tasks.Task RefusesMutationWhileGameIsRunning()
        {
            WriteSyntheticHeSdkState("uid-alpha", "侦探一号");
            var state = await HeSdkAccountService.ImportActiveAccountAsync("cn", "主号A");
            var slotId = state.Accounts[0].Id;

            HeSdkAccountService.IsServerRunningProbe = id => id == "cn";
            await Assert.ThrowsAsync<InvalidOperationException>(() => HeSdkAccountService.ApplySnapshotAsync("cn", slotId));
            await Assert.ThrowsAsync<InvalidOperationException>(() => HeSdkAccountService.PrepareNewAccountLoginAsync("cn"));
        }
    }
}

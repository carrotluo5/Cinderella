using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using Xunit;

namespace Cinderella.Core.Tests
{
    [Collection("ConfigAndLogs")]
    public sealed class BilibiliAccountTests : IDisposable
    {
        private readonly string _tempRoot;
        private readonly string _configDir;
        private readonly string _biliTempRoot;
        private readonly string _gameRoot;
        private readonly string _liveCacheDir;
        private readonly string _prevConfigEnv;
        private readonly Func<string> _prevTempProvider;

        public BilibiliAccountTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "cinderella-bili-" + Guid.NewGuid().ToString("N"));
            _configDir = Path.Combine(_tempRoot, "config");
            _biliTempRoot = Path.Combine(_tempRoot, "tmp");
            _gameRoot = Path.Combine(_tempRoot, "Silver Palace BiliBili");
            _liveCacheDir = Path.Combine(_biliTempRoot, ServerCatalog.Bilibili.BiliCacheDirName);

            Directory.CreateDirectory(_configDir);
            Directory.CreateDirectory(_liveCacheDir);
            Directory.CreateDirectory(Path.Combine(_gameRoot, ServerCatalog.Bilibili.SavedHeSdkRelativePath, "Data"));

            _prevConfigEnv = Environment.GetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar);
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _configDir);
            _prevTempProvider = BilibiliAccountService.TempRootProvider;
            BilibiliAccountService.TempRootProvider = () => _biliTempRoot;
            HeSdkAccountService.IsServerRunningProbe = _ => false;

            ConfigStore.Save(new Models.AppConfig
            {
                Servers =
                {
                    new Models.ServerEntry
                    {
                        ServerId = ServerCatalog.BilibiliId,
                        DisplayName = "白银之城 · B服",
                        GameRootPath = _gameRoot,
                        AccountSwitchEnabled = true
                    }
                }
            });
        }

        public void Dispose()
        {
            HeSdkAccountService.IsServerRunningProbe = _ => false;
            BilibiliAccountService.TempRootProvider = _prevTempProvider;
            Environment.SetEnvironmentVariable(LauncherPaths.ConfigDirEnvVar, _prevConfigEnv);
            if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
        }

        private static byte[] EncodeVarint(long value)
        {
            var buf = new List<byte>();
            var v = (ulong)value;
            buf.Add((byte)(v & 0x7F));
            v >>= 7;
            while (v > 0)
            {
                buf.Add((byte)((v & 0x7F) | 0x80));
                v >>= 7;
            }
            buf.Reverse();
            return buf.ToArray();
        }

        private static byte[] BuildRecord(params object[] values)
        {
            var header = new List<byte>();
            var body = new List<byte>();
            foreach (var v in values)
            {
                switch (v)
                {
                    case null:
                        header.AddRange(EncodeVarint(0));
                        break;
                    case int i:
                        header.AddRange(EncodeVarint(4));
                        body.Add((byte)((i >> 24) & 0xFF));
                        body.Add((byte)((i >> 16) & 0xFF));
                        body.Add((byte)((i >> 8) & 0xFF));
                        body.Add((byte)(i & 0xFF));
                        break;
                    case long l:
                        header.AddRange(EncodeVarint(6));
                        for (var shift = 56; shift >= 0; shift -= 8)
                            body.Add((byte)((l >> shift) & 0xFF));
                        break;
                    case string s:
                        var utf8 = Encoding.UTF8.GetBytes(s);
                        header.AddRange(EncodeVarint(13 + 2L * utf8.Length));
                        body.AddRange(utf8);
                        break;
                    default:
                        throw new NotSupportedException(v.GetType().Name);
                }
            }

            // Account for varint length of headerSize itself (1 byte for small records).
            var headerSize = header.Count + 1;
            if (headerSize >= 128) headerSize = header.Count + 2;
            var result = new List<byte>();
            result.AddRange(EncodeVarint(headerSize));
            result.AddRange(header);
            result.AddRange(body);
            return result.ToArray();
        }

        private static byte[] BuildLeafTablePage(int pageNumber, int pageSize, IReadOnlyList<(long RowId, byte[] Payload)> cells)
        {
            var page = new byte[pageSize];
            var hdrOffset = pageNumber == 1 ? 100 : 0;
            page[hdrOffset] = 0x0D; // Table leaf B-tree page
            var contentPtr = pageSize;
            var pointers = new List<int>(cells.Count);

            foreach (var (rowId, payload) in cells)
            {
                var pLen = EncodeVarint(payload.Length);
                var rId = EncodeVarint(rowId);
                var cellSize = pLen.Length + rId.Length + payload.Length;
                contentPtr -= cellSize;
                var write = contentPtr;
                Buffer.BlockCopy(pLen, 0, page, write, pLen.Length); write += pLen.Length;
                Buffer.BlockCopy(rId, 0, page, write, rId.Length); write += rId.Length;
                Buffer.BlockCopy(payload, 0, page, write, payload.Length);
                pointers.Add(contentPtr);
            }

            page[hdrOffset + 3] = (byte)((cells.Count >> 8) & 0xFF);
            page[hdrOffset + 4] = (byte)(cells.Count & 0xFF);
            page[hdrOffset + 5] = (byte)((contentPtr >> 8) & 0xFF);
            page[hdrOffset + 6] = (byte)(contentPtr & 0xFF);
            for (var i = 0; i < pointers.Count; i++)
            {
                page[hdrOffset + 8 + 2 * i] = (byte)((pointers[i] >> 8) & 0xFF);
                page[hdrOffset + 8 + 2 * i + 1] = (byte)(pointers[i] & 0xFF);
            }
            return page;
        }

        private static byte[] BuildSyntheticAccountDb(params (long Uid, long TsMs, string Uname, string AccessKey, string GameId)[] accounts)
        {
            const int pageSize = 4096;
            var schemaCell = BuildRecord("table", "user_info", "user_info", 2, "CREATE TABLE user_info (...)");
            var page1 = BuildLeafTablePage(1, pageSize, new[] { (1L, schemaCell) });

            // Minimal SQLite 3 database header
            var magic = Encoding.ASCII.GetBytes("SQLite format 3\0");
            Buffer.BlockCopy(magic, 0, page1, 0, magic.Length);
            page1[16] = 0x10; page1[17] = 0x00; // page size 4096
            page1[18] = 1; page1[19] = 1;       // rollback journal mode
            page1[21] = 64; page1[22] = 32; page1[23] = 32;
            page1[31] = 2;                      // page count = 2
            page1[47] = 4;                      // schema format = 4
            page1[59] = 1;                      // UTF-8 encoding

            var userCells = new List<(long RowId, byte[] Payload)>();
            for (var i = 0; i < accounts.Length; i++)
            {
                var a = accounts[i];
                var rec = BuildRecord(a.Uid, "", a.TsMs, a.Uname, a.AccessKey, "", "", a.GameId, "91");
                userCells.Add((i + 1L, rec));
            }
            var page2 = BuildLeafTablePage(2, pageSize, userCells);

            var db = new byte[pageSize * 2];
            Buffer.BlockCopy(page1, 0, db, 0, pageSize);
            Buffer.BlockCopy(page2, 0, db, pageSize, pageSize);
            return db;
        }

        private void WriteSyntheticHeSdkMetadata(string gameServerId, string roleId)
        {
            static byte[] Varint(int val)
            {
                using var ms = new MemoryStream();
                var v = (uint)val;
                while (v >= 0x80) { ms.WriteByte((byte)((v & 0x7F) | 0x80)); v >>= 7; }
                ms.WriteByte((byte)v);
                return ms.ToArray();
            }

            static byte[] KvStr(string s)
            {
                var utf8 = Encoding.UTF8.GetBytes(s);
                var len = Varint(utf8.Length);
                var buf = new byte[len.Length + utf8.Length];
                Buffer.BlockCopy(len, 0, buf, 0, len.Length);
                Buffer.BlockCopy(utf8, 0, buf, len.Length, utf8.Length);
                return buf;
            }

            using var body = new MemoryStream();
            body.WriteByte(0);
            foreach (var (k, v) in new[] { ("HeSDKUserInfo.HeSDKGameServerId", gameServerId), ("HeSDKUserInfo.HeSDKGameRoleId", roleId) })
            {
                var kb = Encoding.UTF8.GetBytes(k);
                var kl = Varint(kb.Length);
                var vb = KvStr(v);
                var vl = Varint(vb.Length);
                body.Write(kl); body.Write(kb); body.Write(vl); body.Write(vb);
            }

            var dataDir = Path.Combine(_gameRoot, ServerCatalog.Bilibili.SavedHeSdkRelativePath, "Data");
            var bodyBytes = body.ToArray();
            var kv = new byte[4 + bodyBytes.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(bodyBytes.Length), 0, kv, 0, 4);
            Buffer.BlockCopy(bodyBytes, 0, kv, 4, bodyBytes.Length);
            File.WriteAllBytes(Path.Combine(dataDir, "HeSDK"), kv);

            var crc = new byte[40];
            Buffer.BlockCopy(BitConverter.GetBytes(4), 0, crc, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(bodyBytes.Length), 0, crc, 28, 4);
            File.WriteAllBytes(Path.Combine(dataDir, "HeSDK.crc"), crc);
        }

        private void WriteLiveCache(long lastUid, params (long Uid, long TsMs, string Uname, string AccessKey, string GameId)[] rows)
        {
            Directory.CreateDirectory(Path.Combine(_liveCacheDir, "cache", "HeadIcon"));
            Directory.CreateDirectory(Path.Combine(_liveCacheDir, "cache", "BLWebBrowser"));
            File.WriteAllBytes(Path.Combine(_liveCacheDir, "account.db"), BuildSyntheticAccountDb(rows));
            File.WriteAllText(Path.Combine(_liveCacheDir, "UserInfo.ini"), "[LOGOUT]\nlogout=false\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(_liveCacheDir, "cache", "Config.ini"), $"[AGREEMENT]\nlastuid={lastUid}\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(_liveCacheDir, "cache", "UserInfo.ini"), "[CURRENTSUCCESS]\nlogin_ts=1798443953678\n", new UTF8Encoding(false));
            File.WriteAllBytes(Path.Combine(_liveCacheDir, "cache", "HeadIcon", "avatar.jpg"), new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });
            File.WriteAllText(Path.Combine(_liveCacheDir, "cache", "BLWebBrowser", "keep.txt"), "browser-data", new UTF8Encoding(false));
        }

        [Fact]
        public async Task InspectsSwitchesProtectsAgainstTempCleanupAndNeverLeaksSecrets()
        {
            WriteSyntheticHeSdkMetadata("975", "1000099999");
            WriteLiveCache(
                123456789L,
                (123456789L, 1798443953678L, "侦探甲", "SECRET_BILI_ACCESS_KEY_A", "17658"),
                (987654321L, 1798440000000L, "侦探乙", "SECRET_BILI_ACCESS_KEY_B", "17658"));

            var state = HeSdkAccountService.GetState(ServerCatalog.BilibiliId);
            Assert.True(state.SdkDirExists);
            Assert.NotNull(state.ActiveDetected);
            Assert.Equal("侦探甲", state.ActiveDetected.Nickname);
            Assert.Equal("bilibili", state.ActiveDetected.ChannelName);
            Assert.Equal("975", state.ActiveDetected.GameServerId);
            Assert.Equal("1000099999", state.ActiveDetected.RoleId);
            Assert.Equal(1798443953L, state.ActiveDetected.UserLoginTime);
            Assert.Single(state.CachedDetected);
            Assert.Equal("侦探乙", state.CachedDetected[0].Nickname);

            // Verify zero secret or raw UID leakage in serialized DTO.
            var json = JsonSerializer.Serialize(state);
            Assert.DoesNotContain("SECRET_BILI_ACCESS_KEY_A", json);
            Assert.DoesNotContain("SECRET_BILI_ACCESS_KEY_B", json);
            Assert.DoesNotContain("123456789", json);
            Assert.DoesNotContain("987654321", json);

            // Import A, clear for new login (preserving BLWebBrowser), import B, switch back to A.
            var afterA = await HeSdkAccountService.ImportActiveAccountAsync(ServerCatalog.BilibiliId, "B服主号");
            var slotA = Assert.Single(afterA.Accounts).Id;
            Assert.True(BilibiliAccountService.HasCompleteSnapshot(ServerCatalog.BilibiliId, slotA));

            var afterClear = await HeSdkAccountService.PrepareNewAccountLoginAsync(ServerCatalog.BilibiliId);
            Assert.Null(afterClear.ActiveDetected);
            Assert.True(File.Exists(Path.Combine(HeSdkAccountService.GetServerAccountsRoot(ServerCatalog.BilibiliId), "_last_before_clear", "data", "account.db")));
            Assert.True(File.Exists(Path.Combine(_liveCacheDir, "cache", "BLWebBrowser", "keep.txt")));

            WriteLiveCache(987654321L, (987654321L, 1798445000000L, "侦探乙", "SECRET_BILI_ACCESS_KEY_B", "17658"));
            var afterB = await HeSdkAccountService.ImportActiveAccountAsync(ServerCatalog.BilibiliId, "B服小号");
            Assert.Equal(2, afterB.Accounts.Count);

            var afterSwitch = await HeSdkAccountService.ApplySnapshotAsync(ServerCatalog.BilibiliId, slotA);
            Assert.Equal("侦探甲", afterSwitch.ActiveDetected.Nickname);
            Assert.Equal(slotA, afterSwitch.ActiveSlotId);
            Assert.True(File.Exists(Path.Combine(_liveCacheDir, "cache", "BLWebBrowser", "keep.txt")));

            // Simulate %TEMP% cleanup wiping gamecache_17658 completely; EnsureRestoredIfLiveMissing restores default slot A.
            Directory.Delete(_liveCacheDir, true);
            Assert.False(Directory.Exists(_liveCacheDir));
            var serverEntry = ConfigStore.Load().Servers.Find(s => s.ServerId == ServerCatalog.BilibiliId);
            Assert.True(BilibiliAccountService.EnsureRestoredIfLiveMissing(ServerCatalog.Bilibili, serverEntry));
            var afterRestore = HeSdkAccountService.GetState(ServerCatalog.BilibiliId);
            Assert.NotNull(afterRestore.ActiveDetected);
            Assert.Equal("侦探甲", afterRestore.ActiveDetected.Nickname);
        }

        [Fact]
        public async Task RefusesMutationWhileBilibiliIsRunning()
        {
            WriteLiveCache(123456789L, (123456789L, 1798443953678L, "侦探甲", "SECRET_KEY", "17658"));
            var state = await HeSdkAccountService.ImportActiveAccountAsync(ServerCatalog.BilibiliId, "B服主号");
            var slotId = state.Accounts[0].Id;

            HeSdkAccountService.IsServerRunningProbe = id => id == ServerCatalog.BilibiliId;
            await Assert.ThrowsAsync<InvalidOperationException>(() => HeSdkAccountService.ApplySnapshotAsync(ServerCatalog.BilibiliId, slotId));
            await Assert.ThrowsAsync<InvalidOperationException>(() => HeSdkAccountService.PrepareNewAccountLoginAsync(ServerCatalog.BilibiliId));
        }
    }
}

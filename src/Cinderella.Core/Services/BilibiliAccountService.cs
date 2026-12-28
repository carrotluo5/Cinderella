using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    internal sealed class BiliDbAccountRow
    {
        public string UidHash { get; init; } = "";
        public string Nickname { get; init; } = "";
        public long LoginTimestampSeconds { get; init; }
        public bool HasAccessKey { get; init; }
        public string GameId { get; init; } = "";
    }

    public static class BilibiliAccountService
    {
        private const string DataDirName = "data";
        private const string AccountDbName = "account.db";
        private const long MaxDbBytes = 4L * 1024 * 1024;
        private const long MaxFileBytes = 4L * 1024 * 1024;
        private const int MaxSqlitePagesVisited = 1024;
        private static readonly byte[] SqliteMagic = Encoding.ASCII.GetBytes("SQLite format 3\0");

        private static readonly string[] RequiredSnapshotFiles = { AccountDbName };
        private static readonly string[] ClearableRelativeFiles =
        {
            "account.db",
            "account.db-wal",
            "account.db-shm",
            "UserInfo.ini",
            "cache/Config.ini",
            "cache/UserInfo.ini"
        };

        private static readonly HashSet<string> ExactAllowedRelativeFiles = new(StringComparer.OrdinalIgnoreCase)
        {
            "account.db",
            "account.db-wal",
            "account.db-shm",
            "UserInfo.ini",
            "cache/Config.ini",
            "cache/UserInfo.ini"
        };

        private static readonly HashSet<string> AllowedAvatarExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".ico"
        };

        private static readonly HashSet<string> ExcludedDirNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "BLWebBrowser", "GPUCache", "Code Cache", "ShaderCache",
            "DawnCache", "Crashpad", "logs", "BiLiSDKLog"
        };

        private static readonly string[] IgnoredSuffixes = { ".db-journal", ".tmp", ".lock", ".log" };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        internal static Func<string> TempRootProvider { get; set; } = Path.GetTempPath;

        public static string GetLiveCacheDir(ServerDefinition def)
        {
            var dirName = string.IsNullOrWhiteSpace(def?.BiliCacheDirName) ? "gamecache_17658" : def.BiliCacheDirName;
            return Path.Combine(TempRootProvider(), dirName);
        }

        public static HeSdkInspection Inspect(ServerDefinition def, string gameRoot)
        {
            var liveDir = GetLiveCacheDir(def);
            if (!Directory.Exists(liveDir) || IsReparsePoint(liveDir))
            {
                return new HeSdkInspection
                {
                    SdkDirExists = false,
                    HasMasterKey = false
                };
            }

            var dbPath = Path.Combine(liveDir, AccountDbName);
            var hasDb = File.Exists(dbPath) && !IsReparsePoint(dbPath);
            if (!hasDb)
            {
                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = true
                };
            }

            try
            {
                var ok = TryInspectAccountDb(dbPath, out var rows, out _);
                if (!ok)
                {
                    return new HeSdkInspection
                    {
                        SdkDirExists = true,
                        HasMasterKey = true,
                        Error = "解析本地 Bilibili 账号缓存数据库（account.db）失败。"
                    };
                }

                var filtered = rows
                    .Where(r => !string.IsNullOrEmpty(r.UidHash))
                    .ToList();
                if (!string.IsNullOrWhiteSpace(def.BiliGameId))
                {
                    var matchedGame = filtered
                        .Where(r => string.IsNullOrEmpty(r.GameId) || string.Equals(r.GameId, def.BiliGameId, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (matchedGame.Count > 0)
                        filtered = matchedGame;
                }

                if (filtered.Count == 0)
                {
                    return new HeSdkInspection
                    {
                        SdkDirExists = true,
                        HasMasterKey = true
                    };
                }

                var isLoggedOut = IsLoggedOut(Path.Combine(liveDir, "UserInfo.ini"));
                var lastUidRaw = ReadIniValue(Path.Combine(liveDir, "cache", "Config.ini"), "AGREEMENT", "lastuid");
                var lastUidHash = string.IsNullOrWhiteSpace(lastUidRaw)
                    ? ""
                    : HeSdkInspector.ComputeSdkUidHash(lastUidRaw);

                var (gameServerId, roleId) = string.IsNullOrWhiteSpace(gameRoot)
                    ? ("", "")
                    : HeSdkInspector.ReadGameServerAndRole(SilverPalaceDiscoveryService.GetHeSdkDir(def, gameRoot));

                BiliDbAccountRow activeRow = null;
                if (!isLoggedOut)
                {
                    if (!string.IsNullOrEmpty(lastUidHash))
                        activeRow = filtered.FirstOrDefault(r => string.Equals(r.UidHash, lastUidHash, StringComparison.OrdinalIgnoreCase));
                    activeRow ??= filtered
                        .Where(r => r.HasAccessKey)
                        .OrderByDescending(r => r.LoginTimestampSeconds)
                        .FirstOrDefault();
                }

                HeSdkAccountRecord activeRecord = null;
                if (activeRow != null)
                {
                    activeRecord = new HeSdkAccountRecord
                    {
                        Source = "active",
                        SdkUidHash = activeRow.UidHash,
                        Nickname = activeRow.Nickname,
                        ChannelName = "bilibili",
                        GameServerId = gameServerId,
                        RoleId = roleId,
                        UserLoginTime = activeRow.LoginTimestampSeconds,
                        ExpireTime = 0,
                        FileName = AccountDbName
                    };
                }

                var cached = filtered
                    .Where(r => activeRow == null || !string.Equals(r.UidHash, activeRow.UidHash, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(r => r.LoginTimestampSeconds)
                    .Select(r => new HeSdkAccountRecord
                    {
                        Source = "cached",
                        SdkUidHash = r.UidHash,
                        Nickname = r.Nickname,
                        ChannelName = "bilibili",
                        GameServerId = "",
                        RoleId = "",
                        UserLoginTime = r.LoginTimestampSeconds,
                        ExpireTime = 0,
                        FileName = AccountDbName
                    })
                    .ToList();

                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = true,
                    ActiveAccount = activeRecord,
                    CachedAccounts = cached
                };
            }
            catch (Exception ex)
            {
                return new HeSdkInspection
                {
                    SdkDirExists = true,
                    HasMasterKey = true,
                    Error = $"解析本地 Bilibili 登录态失败：{ex.GetType().Name}"
                };
            }
        }

        public static bool HasCompleteSnapshot(string serverId, string accountId)
        {
            var dbPath = Path.Combine(HeSdkAccountService.GetSlotDirectory(serverId, accountId), DataDirName, AccountDbName);
            return File.Exists(dbPath) && TryInspectAccountDb(dbPath, out var rows, out _) && rows.Count > 0;
        }

        public static void CopyLiveToSlotAtomic(ServerDefinition def, string destinationDir, object metadata)
        {
            var liveDir = GetLiveCacheDir(def);
            if (!Directory.Exists(liveDir) || IsReparsePoint(liveDir))
                throw new InvalidOperationException($"找不到 Bilibili 账号缓存目录：{liveDir}");

            var liveDb = Path.Combine(liveDir, AccountDbName);
            if (!TryInspectAccountDb(liveDb, out var liveRows, out _) || liveRows.Count == 0)
                throw new InvalidOperationException("当前 Bilibili account.db 中没有有效的账号记录。");

            var relativeFiles = EnumerateAllowedFiles(liveDir);
            if (!relativeFiles.Contains(AccountDbName, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("未找到可备份的 account.db。");

            var parentDir = Path.GetDirectoryName(destinationDir)!;
            Directory.CreateDirectory(parentDir);

            var stagingDir = Path.Combine(parentDir, $".stage-{Guid.NewGuid():N}");
            var backupDir = Path.Combine(parentDir, $".bak-{Guid.NewGuid():N}");
            var preserveBackup = false;
            try
            {
                var stageDataDir = Path.Combine(stagingDir, DataDirName);
                Directory.CreateDirectory(stageDataDir);
                foreach (var rel in relativeFiles)
                {
                    var src = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    var dst = Path.Combine(stageDataDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                    CopyFileShared(src, dst);
                }

                var stagedDb = Path.Combine(stageDataDir, AccountDbName);
                if (!TryInspectAccountDb(stagedDb, out var stagedRows, out _) || stagedRows.Count == 0)
                    throw new InvalidOperationException("备份后的 account.db 校验失败。");

                if (metadata != null)
                {
                    File.WriteAllText(
                        Path.Combine(stagingDir, "snapshot.json"),
                        JsonSerializer.Serialize(metadata, JsonOptions),
                        new UTF8Encoding(false));
                }

                if (Directory.Exists(destinationDir))
                    Directory.Move(destinationDir, backupDir);
                try
                {
                    Directory.Move(stagingDir, destinationDir);
                }
                catch
                {
                    if (Directory.Exists(backupDir) && !Directory.Exists(destinationDir))
                    {
                        try { Directory.Move(backupDir, destinationDir); }
                        catch { preserveBackup = true; }
                    }
                    throw;
                }
            }
            finally
            {
                TryDeleteDirectory(stagingDir);
                if (!preserveBackup) TryDeleteDirectory(backupDir);
            }
        }

        public static void SwapLiveCacheFromSlot(ServerDefinition def, string slotDir)
        {
            var srcDataDir = Path.Combine(slotDir, DataDirName);
            if (!Directory.Exists(srcDataDir) || IsReparsePoint(srcDataDir))
                throw new InvalidOperationException("账号快照数据目录不存在或无效。");

            var srcDb = Path.Combine(srcDataDir, AccountDbName);
            if (!TryInspectAccountDb(srcDb, out var srcRows, out _) || srcRows.Count == 0)
                throw new InvalidOperationException("该 B 服账号快照缺少有效的 account.db。");

            var liveDir = GetLiveCacheDir(def);
            if (Directory.Exists(liveDir) && IsReparsePoint(liveDir))
                throw new InvalidOperationException("Bilibili 账号缓存目录异常（符号链接），已取消操作。");
            Directory.CreateDirectory(liveDir);

            var slotFiles = EnumerateAllowedFiles(srcDataDir);
            foreach (var req in RequiredSnapshotFiles)
            {
                if (!slotFiles.Contains(req, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"快照缺少必要文件：{req}");
            }

            var liveExistingFiles = EnumerateAllowedFiles(liveDir);
            var touchedFiles = new HashSet<string>(slotFiles, StringComparer.OrdinalIgnoreCase);
            foreach (var f in ClearableRelativeFiles)
                touchedFiles.Add(f);
            foreach (var f in liveExistingFiles)
            {
                if (f.StartsWith("cache/HeadIcon/", StringComparison.OrdinalIgnoreCase))
                    touchedFiles.Add(f);
            }

            var opId = Guid.NewGuid().ToString("N");
            var stageRoot = Path.Combine(liveDir, $".cinderella-stage-{opId}");
            var backupRoot = Path.Combine(liveDir, $".cinderella-backup-{opId}");
            var backedUp = new List<string>();
            var preserveBackup = false;

            try
            {
                Directory.CreateDirectory(stageRoot);
                foreach (var rel in slotFiles)
                {
                    var src = Path.Combine(srcDataDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    var dst = Path.Combine(stageRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                    CopyFileShared(src, dst);
                }

                Directory.CreateDirectory(backupRoot);
                foreach (var rel in touchedFiles)
                {
                    var liveFile = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(liveFile) || IsReparsePoint(liveFile)) continue;
                    var bakFile = Path.Combine(backupRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(bakFile)!);
                    File.Move(liveFile, bakFile, overwrite: true);
                    backedUp.Add(rel);
                }

                try
                {
                    foreach (var rel in slotFiles)
                    {
                        var stagedFile = Path.Combine(stageRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                        var dstFile = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(dstFile)!);
                        File.Move(stagedFile, dstFile, overwrite: true);
                    }
                }
                catch
                {
                    try
                    {
                        foreach (var rel in touchedFiles)
                        {
                            var dstFile = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                            if (File.Exists(dstFile)) File.Delete(dstFile);
                        }
                        foreach (var rel in backedUp)
                        {
                            var bakFile = Path.Combine(backupRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                            var dstFile = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                            if (File.Exists(bakFile))
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(dstFile)!);
                                File.Move(bakFile, dstFile, overwrite: true);
                            }
                        }
                    }
                    catch
                    {
                        preserveBackup = true;
                    }
                    throw;
                }
            }
            finally
            {
                TryDeleteDirectory(stageRoot);
                if (!preserveBackup) TryDeleteDirectory(backupRoot);
            }
        }

        public static void ClearLiveForNewLogin(ServerDefinition def, string safetyBackupDir)
        {
            var liveDir = GetLiveCacheDir(def);
            if (!Directory.Exists(liveDir) || IsReparsePoint(liveDir))
                return;

            var liveDb = Path.Combine(liveDir, AccountDbName);
            if (TryInspectAccountDb(liveDb, out var liveRows, out _) && liveRows.Count > 0)
            {
                CopyLiveToSlotAtomic(def, safetyBackupDir, metadata: null);
            }

            foreach (var rel in ClearableRelativeFiles)
            {
                var p = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(p) && !IsReparsePoint(p))
                    File.Delete(p);
            }
        }

        public static bool EnsureRestoredIfLiveMissing(ServerDefinition def, ServerEntry server)
        {
            if (def == null || def.AccountProvider != AccountProviderKind.BilibiliPcSdk)
                return false;
            if (server == null || !server.AccountSwitchEnabled)
                return false;

            var liveDir = GetLiveCacheDir(def);
            var liveDb = Path.Combine(liveDir, AccountDbName);
            if (TryInspectAccountDb(liveDb, out var liveRows, out var hasWalPending))
            {
                if (liveRows.Count > 0 || hasWalPending)
                    return false;
            }
            else if (hasWalPending)
            {
                return false;
            }

            var candidate = server.Accounts.FirstOrDefault(a =>
                a.Enabled &&
                string.Equals(a.Id, server.DefaultAccountId, StringComparison.Ordinal) &&
                HasCompleteSnapshot(def.ServerId, a.Id));
            candidate ??= server.Accounts.FirstOrDefault(a => a.Enabled && HasCompleteSnapshot(def.ServerId, a.Id));
            if (candidate == null)
                return false;

            var slotDir = HeSdkAccountService.GetSlotDirectory(def.ServerId, candidate.Id);
            SwapLiveCacheFromSlot(def, slotDir);
            LogHelper.Log($"[BiliCache] Live cache missing/empty; auto-restored {def.ServerId}/{candidate.Id} into {def.BiliCacheDirName}.");
            return true;
        }

        internal static bool ShouldIncludeCacheFile(string relativePath, long fileLength)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || fileLength <= 0 || fileLength > MaxFileBytes)
                return false;
            if (Path.IsPathRooted(relativePath))
                return false;

            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            if (normalized.Length == 0 || normalized.Length > 240)
                return false;

            var segments = normalized.Split('/');
            if (segments.Length is 0 or > 3)
                return false;

            for (var i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                if (segment.Length == 0 || segment is "." or ".." ||
                    segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    return false;
                if (i < segments.Length - 1 && ExcludedDirNames.Contains(segment))
                    return false;
            }

            var fileName = segments[^1];
            if (IgnoredSuffixes.Any(s => fileName.EndsWith(s, StringComparison.OrdinalIgnoreCase)))
                return false;

            if (ExactAllowedRelativeFiles.Contains(normalized))
                return true;

            if (segments.Length == 3 &&
                string.Equals(segments[0], "cache", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(segments[1], "HeadIcon", StringComparison.OrdinalIgnoreCase))
            {
                return AllowedAvatarExtensions.Contains(Path.GetExtension(fileName));
            }

            return false;
        }

        internal static bool TryInspectAccountDb(string dbPath, out List<BiliDbAccountRow> rows, out bool hasWalPendingData)
        {
            rows = new List<BiliDbAccountRow>();
            hasWalPendingData = false;
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath) || IsReparsePoint(dbPath))
                return false;

            byte[] bytes;
            try
            {
                using var stream = new FileStream(dbPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                if (stream.Length < 512 || stream.Length > MaxDbBytes)
                    return false;
                bytes = new byte[(int)stream.Length];
                stream.ReadExactly(bytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            if (!bytes.AsSpan(0, SqliteMagic.Length).SequenceEqual(SqliteMagic))
                return false;

            var rawPageSize = ReadUInt16BE(bytes, 16);
            var pageSize = rawPageSize == 1 ? 65536 : rawPageSize;
            if (pageSize < 512 || pageSize > 65536 || (pageSize & (pageSize - 1)) != 0 || bytes.Length < pageSize)
                return false;

            var walMode = bytes[18] == 2 || bytes[19] == 2;
            var walPath = dbPath + "-wal";
            if (walMode && File.Exists(walPath))
            {
                try { hasWalPendingData = new FileInfo(walPath).Length > 32; }
                catch (IOException) { hasWalPendingData = true; }
            }

            var usableSize = pageSize - bytes[20];
            if (usableSize < 480 || usableSize > pageSize)
                usableSize = pageSize;

            var pageCount = bytes.Length / pageSize;
            var schemaVisited = new HashSet<int>();
            if (!TryFindUserInfoRootPage(bytes, pageSize, usableSize, pageCount, 1, schemaVisited, out var rootPage))
                return false;

            var dataVisited = new HashSet<int>();
            return TryReadUserInfoRows(bytes, pageSize, usableSize, pageCount, rootPage, dataVisited, rows);
        }

        private static bool TryFindUserInfoRootPage(
            byte[] bytes, int pageSize, int usableSize, int pageCount, int pageNumber, HashSet<int> visited, out int rootPage)
        {
            rootPage = 0;
            if (pageNumber < 1 || pageNumber > pageCount || visited.Count >= MaxSqlitePagesVisited || !visited.Add(pageNumber))
                return false;

            var pageOffset = (pageNumber - 1) * pageSize;
            var pageEnd = pageOffset + pageSize;
            var hdrOffset = pageNumber == 1 ? 100 : pageOffset;
            if (hdrOffset + 8 > pageEnd) return false;

            var pageType = bytes[hdrOffset];
            var cellCount = ReadUInt16BE(bytes, hdrOffset + 3);
            if (pageType == 0x05)
            {
                if (hdrOffset + 12 + 2 * cellCount > pageEnd) return false;
                for (var i = 0; i < cellCount; i++)
                {
                    var cellOffset = pageOffset + ReadUInt16BE(bytes, hdrOffset + 12 + 2 * i);
                    if (cellOffset < pageOffset || cellOffset + 4 > pageEnd) return false;
                    var childPage = (int)ReadUInt32BE(bytes, cellOffset);
                    if (TryFindUserInfoRootPage(bytes, pageSize, usableSize, pageCount, childPage, visited, out rootPage))
                        return true;
                }
                var rightMost = (int)ReadUInt32BE(bytes, hdrOffset + 8);
                return TryFindUserInfoRootPage(bytes, pageSize, usableSize, pageCount, rightMost, visited, out rootPage);
            }

            if (pageType != 0x0D || hdrOffset + 8 + 2 * cellCount > pageEnd)
                return false;

            for (var i = 0; i < cellCount; i++)
            {
                var cellOffset = pageOffset + ReadUInt16BE(bytes, hdrOffset + 8 + 2 * i);
                if (cellOffset < hdrOffset + 8 || cellOffset >= pageEnd) continue;
                var payload = ReadLeafTableCellPayload(bytes, cellOffset, pageSize, usableSize, pageCount, pageEnd);
                if (payload == null) continue;

                var fields = ReadRecordFields(payload, maxColumns: 4);
                if (fields == null || fields.Count < 4) continue;
                var objType = fields[0].Text;
                var objName = fields[1].Text;
                var candidateRoot = (int)fields[3].IntValue;
                if (string.Equals(objType, "table", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(objName, "user_info", StringComparison.OrdinalIgnoreCase) &&
                    candidateRoot >= 2 && candidateRoot <= pageCount)
                {
                    rootPage = candidateRoot;
                    return true;
                }
            }

            return false;
        }

        private static bool TryReadUserInfoRows(
            byte[] bytes, int pageSize, int usableSize, int pageCount, int pageNumber, HashSet<int> visited, List<BiliDbAccountRow> rows)
        {
            if (pageNumber < 1 || pageNumber > pageCount || visited.Count >= MaxSqlitePagesVisited || !visited.Add(pageNumber))
                return false;

            var pageOffset = (pageNumber - 1) * pageSize;
            var pageEnd = pageOffset + pageSize;
            if (pageOffset + 8 > pageEnd) return false;

            var pageType = bytes[pageOffset];
            var cellCount = ReadUInt16BE(bytes, pageOffset + 3);
            if (pageType == 0x0D)
            {
                if (pageOffset + 8 + 2 * cellCount > pageEnd) return false;
                for (var i = 0; i < cellCount; i++)
                {
                    var cellOffset = pageOffset + ReadUInt16BE(bytes, pageOffset + 8 + 2 * i);
                    if (cellOffset < pageOffset + 8 || cellOffset >= pageEnd) continue;
                    var payload = ReadLeafTableCellPayload(bytes, cellOffset, pageSize, usableSize, pageCount, pageEnd);
                    if (payload == null) continue;

                    // Columns: 0:uid, 1:game_open_id, 2:login_timestamp, 3:uname, 4:access_key(presence only), 5:face_url, 6:face_img_path, 7:game_id
                    var fields = ReadRecordFields(payload, maxColumns: 8, skipTextColumnIndex: 4);
                    if (fields == null || fields.Count == 0) continue;

                    var uidStr = fields[0].Text ?? (fields[0].SerialType is >= 1 and <= 6 or 8 or 9
                        ? fields[0].IntValue.ToString()
                        : "");
                    if (string.IsNullOrWhiteSpace(uidStr) || uidStr == "0") continue;

                    var rawTs = fields.Count > 2 ? fields[2].IntValue : 0;
                    var tsSec = rawTs > 10_000_000_000L ? rawTs / 1000L : rawTs;
                    var uname = fields.Count > 3 ? (fields[3].Text ?? "") : "";
                    var hasAccessKey = fields.Count > 4 && fields[4].SerialType >= 12 && (fields[4].SerialType - 12) / 2 > 0;
                    var gameId = fields.Count > 7 ? (fields[7].Text ?? "") : "";

                    rows.Add(new BiliDbAccountRow
                    {
                        UidHash = HeSdkInspector.ComputeSdkUidHash(uidStr),
                        Nickname = uname,
                        LoginTimestampSeconds = tsSec,
                        HasAccessKey = hasAccessKey,
                        GameId = gameId
                    });
                }
                return true;
            }

            if (pageType != 0x05 || pageOffset + 12 + 2 * cellCount > pageEnd)
                return false;

            for (var i = 0; i < cellCount; i++)
            {
                var cellOffset = pageOffset + ReadUInt16BE(bytes, pageOffset + 12 + 2 * i);
                if (cellOffset < pageOffset || cellOffset + 4 > pageEnd) return false;
                var childPage = (int)ReadUInt32BE(bytes, cellOffset);
                if (!TryReadUserInfoRows(bytes, pageSize, usableSize, pageCount, childPage, visited, rows))
                    return false;
            }

            var rightMost = (int)ReadUInt32BE(bytes, pageOffset + 8);
            return TryReadUserInfoRows(bytes, pageSize, usableSize, pageCount, rightMost, visited, rows);
        }

        private readonly record struct SqliteField(long SerialType, string Text, long IntValue);

        private static byte[] ReadLeafTableCellPayload(byte[] bytes, int cellOffset, int pageSize, int usableSize, int pageCount, int pageEnd)
        {
            var pos = cellOffset;
            if (!TryReadVarint(bytes, ref pos, pageEnd, out var payloadSize) || payloadSize < 0 || payloadSize > MaxDbBytes)
                return null;
            if (!TryReadVarint(bytes, ref pos, pageEnd, out _)) // rowid
                return null;

            var total = (int)payloadSize;
            var maxLocal = usableSize - 35;
            if (total <= maxLocal)
            {
                if (pos + total > pageEnd) return null;
                var local = new byte[total];
                Buffer.BlockCopy(bytes, pos, local, 0, total);
                return local;
            }

            var minLocal = (usableSize - 12) * 32 / 255 - 23;
            var k = minLocal + (total - minLocal) % (usableSize - 4);
            var localSize = k <= maxLocal ? k : minLocal;
            if (pos + localSize + 4 > pageEnd) return null;

            var buf = new byte[total];
            Buffer.BlockCopy(bytes, pos, buf, 0, localSize);
            var written = localSize;
            var nextPage = (int)ReadUInt32BE(bytes, pos + localSize);
            var overflowSeen = new HashSet<int>();

            while (written < total && nextPage >= 1 && nextPage <= pageCount && overflowSeen.Count < MaxSqlitePagesVisited && overflowSeen.Add(nextPage))
            {
                var ovOff = (nextPage - 1) * pageSize;
                if (ovOff + 4 > bytes.Length) return null;
                var toCopy = Math.Min(usableSize - 4, total - written);
                if (ovOff + 4 + toCopy > bytes.Length) return null;
                Buffer.BlockCopy(bytes, ovOff + 4, buf, written, toCopy);
                written += toCopy;
                nextPage = (int)ReadUInt32BE(bytes, ovOff);
            }

            return written == total ? buf : null;
        }

        private static List<SqliteField> ReadRecordFields(byte[] payload, int maxColumns, int skipTextColumnIndex = -1)
        {
            var hdrPos = 0;
            if (!TryReadVarint(payload, ref hdrPos, payload.Length, out var headerSize) ||
                headerSize <= 0 || headerSize > payload.Length)
                return null;

            var headerEnd = (int)headerSize;
            var serialTypes = new List<long>(maxColumns);
            while (hdrPos < headerEnd && serialTypes.Count < maxColumns)
            {
                if (!TryReadVarint(payload, ref hdrPos, headerEnd, out var st))
                    return null;
                serialTypes.Add(st);
            }

            var dataPos = headerEnd;
            var fields = new List<SqliteField>(serialTypes.Count);
            for (var col = 0; col < serialTypes.Count; col++)
            {
                var st = serialTypes[col];
                if (!TryReadRecordValue(payload, ref dataPos, payload.Length, st, skipText: col == skipTextColumnIndex, out var text, out var intVal))
                    return null;
                fields.Add(new SqliteField(st, text, intVal));
            }
            return fields;
        }

        private static bool TryReadRecordValue(
            byte[] bytes, ref int pos, int end, long serialType, bool skipText, out string textValue, out long intValue)
        {
            textValue = null;
            intValue = 0;
            if (serialType < 0) return false;

            switch (serialType)
            {
                case 0: return true;
                case 1:
                    if (pos + 1 > end) return false;
                    intValue = (sbyte)bytes[pos];
                    pos += 1;
                    return true;
                case 2:
                    if (pos + 2 > end) return false;
                    intValue = (short)ReadUInt16BE(bytes, pos);
                    pos += 2;
                    return true;
                case 3:
                    if (pos + 3 > end) return false;
                    var raw24 = (bytes[pos] << 16) | (bytes[pos + 1] << 8) | bytes[pos + 2];
                    intValue = (raw24 & 0x800000) != 0 ? raw24 | unchecked((int)0xFF000000) : raw24;
                    pos += 3;
                    return true;
                case 4:
                    if (pos + 4 > end) return false;
                    intValue = (int)ReadUInt32BE(bytes, pos);
                    pos += 4;
                    return true;
                case 5:
                    if (pos + 6 > end) return false;
                    long raw48 = 0;
                    for (var i = 0; i < 6; i++) raw48 = (raw48 << 8) | bytes[pos + i];
                    intValue = (raw48 & 0x8000_0000_0000L) != 0 ? raw48 | unchecked((long)0xFFFF_0000_0000_0000UL) : raw48;
                    pos += 6;
                    return true;
                case 6:
                    if (pos + 8 > end) return false;
                    long raw64 = 0;
                    for (var i = 0; i < 8; i++) raw64 = (raw64 << 8) | bytes[pos + i];
                    intValue = raw64;
                    pos += 8;
                    return true;
                case 7:
                    if (pos + 8 > end) return false;
                    pos += 8;
                    return true;
                case 8:
                    intValue = 0;
                    return true;
                case 9:
                    intValue = 1;
                    return true;
                case 10:
                case 11:
                    return false;
                default:
                {
                    var len = (serialType - 12) / 2;
                    if (len < 0 || len > end - pos) return false;
                    if (!skipText && (serialType & 1) == 1)
                        textValue = Encoding.UTF8.GetString(bytes, pos, (int)len);
                    pos += (int)len;
                    return true;
                }
            }
        }

        private static bool TryReadVarint(byte[] bytes, ref int pos, int end, out long value)
        {
            value = 0;
            for (var i = 0; i < 8; i++)
            {
                if (pos >= end) return false;
                var b = bytes[pos++];
                value = (value << 7) | (long)(b & 0x7F);
                if ((b & 0x80) == 0) return true;
            }
            if (pos >= end) return false;
            value = (value << 8) | bytes[pos++];
            return true;
        }

        private static int ReadUInt16BE(byte[] bytes, int offset) =>
            (bytes[offset] << 8) | bytes[offset + 1];

        private static uint ReadUInt32BE(byte[] bytes, int offset) =>
            ((uint)bytes[offset] << 24) | ((uint)bytes[offset + 1] << 16) |
            ((uint)bytes[offset + 2] << 8) | bytes[offset + 3];

        private static List<string> EnumerateAllowedFiles(string rootDir)
        {
            var files = new List<string>();
            Walk(rootDir, 0);
            return files;

            void Walk(string currentDir, int depth)
            {
                if (depth > 2 || IsReparsePoint(currentDir)) return;
                foreach (var file in Directory.EnumerateFiles(currentDir))
                {
                    if (IsReparsePoint(file)) continue;
                    long length;
                    try { length = new FileInfo(file).Length; }
                    catch (IOException) { continue; }
                    var rel = Path.GetRelativePath(rootDir, file).Replace('\\', '/');
                    if (ShouldIncludeCacheFile(rel, length))
                        files.Add(rel);
                }

                if (depth == 2) return;
                foreach (var child in Directory.EnumerateDirectories(currentDir))
                {
                    var name = Path.GetFileName(child);
                    if (ExcludedDirNames.Contains(name) || IsReparsePoint(child)) continue;
                    Walk(child, depth + 1);
                }
            }
        }

        private static bool IsLoggedOut(string userInfoIniPath)
        {
            var val = ReadIniValue(userInfoIniPath, "LOGOUT", "logout");
            return string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
        }

        private static string ReadIniValue(string path, string targetSection, string targetKey)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || IsReparsePoint(path))
                return "";
            try
            {
                var section = "";
                foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
                    if (line.StartsWith('[') && line.EndsWith(']'))
                    {
                        section = line[1..^1].Trim();
                        continue;
                    }
                    if (!string.Equals(section, targetSection, StringComparison.OrdinalIgnoreCase)) continue;
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var key = line[..eq].Trim();
                    if (string.Equals(key, targetKey, StringComparison.OrdinalIgnoreCase))
                        return line[(eq + 1)..].Trim();
                }
            }
            catch { }
            return "";
        }

        private static void CopyFileShared(string source, string destination)
        {
            using var inStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var outStream = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 8192, FileOptions.WriteThrough);
            inStream.CopyTo(outStream);
            outStream.Flush(flushToDisk: true);
        }

        private static bool IsReparsePoint(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch { return false; }
        }

        private static void TryDeleteDirectory(string dir)
        {
            if (!Directory.Exists(dir)) return;
            try { Directory.Delete(dir, true); }
            catch { }
        }
    }
}

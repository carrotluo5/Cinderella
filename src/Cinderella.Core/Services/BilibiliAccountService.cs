using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;
using LauncherKit.Core.Bilibili;

namespace Cinderella.Core.Services
{
    public static class BilibiliAccountService
    {
        private const string DataDirName = "data";
        private const string AccountDbName = "account.db";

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
            if (!Directory.Exists(liveDir) || BilibiliCacheSafety.IsReparsePoint(liveDir))
            {
                return new HeSdkInspection
                {
                    SdkDirExists = false,
                    HasMasterKey = false
                };
            }

            var dbPath = Path.Combine(liveDir, AccountDbName);
            var hasDb = File.Exists(dbPath) && !BilibiliCacheSafety.IsReparsePoint(dbPath);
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
                var ok = BilibiliSqliteAccountReader.TryReadAccounts(dbPath, out var rows, out _);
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
                var lastUidRaw = BilibiliCacheSafety.ReadIniValue(Path.Combine(liveDir, "cache", "Config.ini"), "AGREEMENT", "lastuid");
                var lastUidHash = string.IsNullOrWhiteSpace(lastUidRaw)
                    ? ""
                    : BilibiliCacheSafety.ComputeUidHash(lastUidRaw);

                var (gameServerId, roleId) = string.IsNullOrWhiteSpace(gameRoot)
                    ? ("", "")
                    : HeSdkInspector.ReadGameServerAndRole(SilverPalaceDiscoveryService.GetHeSdkDir(def, gameRoot));

                BilibiliAccountRow activeRow = null;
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
            return File.Exists(dbPath) &&
                   BilibiliSqliteAccountReader.TryReadAccounts(dbPath, out var rows, out _) &&
                   rows.Count > 0;
        }

        public static void CopyLiveToSlotAtomic(ServerDefinition def, string destinationDir, object metadata)
        {
            var liveDir = GetLiveCacheDir(def);
            if (!Directory.Exists(liveDir) || BilibiliCacheSafety.IsReparsePoint(liveDir))
                throw new InvalidOperationException($"找不到 Bilibili 账号缓存目录：{liveDir}");

            var liveDb = Path.Combine(liveDir, AccountDbName);
            if (!BilibiliSqliteAccountReader.TryReadAccounts(liveDb, out var liveRows, out _) || liveRows.Count == 0)
                throw new InvalidOperationException("当前 Bilibili account.db 中没有有效的账号记录。");

            var relativeFiles = EnumerateAllowedFiles(liveDir);
            if (!relativeFiles.Contains(AccountDbName, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("未找到可备份的 account.db。");

            var parentDir = Path.GetDirectoryName(destinationDir)!;
            Directory.CreateDirectory(parentDir);

            var stagingDir = Path.Combine(parentDir, $".stage-{Guid.NewGuid():N}");
            try
            {
                var stageDataDir = Path.Combine(stagingDir, DataDirName);
                Directory.CreateDirectory(stageDataDir);
                foreach (var rel in relativeFiles)
                {
                    var src = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    var dst = Path.Combine(stageDataDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    BilibiliCacheSafety.CopyFileShared(src, dst, BilibiliCacheSafety.MaxFileBytes, writeThrough: true);
                }

                var stagedDb = Path.Combine(stageDataDir, AccountDbName);
                if (!BilibiliSqliteAccountReader.TryReadAccounts(stagedDb, out var stagedRows, out _) || stagedRows.Count == 0)
                    throw new InvalidOperationException("备份后的 account.db 校验失败。");

                if (metadata != null)
                {
                    File.WriteAllText(
                        Path.Combine(stagingDir, "snapshot.json"),
                        JsonSerializer.Serialize(metadata, JsonOptions),
                        new UTF8Encoding(false));
                }

                BilibiliCacheSafety.ReplaceDirectoryAtomic(stagingDir, destinationDir);
            }
            finally
            {
                BilibiliCacheSafety.TryDeleteDirectory(stagingDir);
            }
        }

        public static void SwapLiveCacheFromSlot(ServerDefinition def, string slotDir)
        {
            var srcDataDir = Path.Combine(slotDir, DataDirName);
            if (!Directory.Exists(srcDataDir) || BilibiliCacheSafety.IsReparsePoint(srcDataDir))
                throw new InvalidOperationException("账号快照数据目录不存在或无效。");

            var srcDb = Path.Combine(srcDataDir, AccountDbName);
            if (!BilibiliSqliteAccountReader.TryReadAccounts(srcDb, out var srcRows, out _) || srcRows.Count == 0)
                throw new InvalidOperationException("该 B 服账号快照缺少有效的 account.db。");

            var liveDir = GetLiveCacheDir(def);
            if (Directory.Exists(liveDir) && BilibiliCacheSafety.IsReparsePoint(liveDir))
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
                    BilibiliCacheSafety.CopyFileShared(src, dst, BilibiliCacheSafety.MaxFileBytes, writeThrough: true);
                }

                Directory.CreateDirectory(backupRoot);
                foreach (var rel in touchedFiles)
                {
                    var liveFile = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(liveFile) || BilibiliCacheSafety.IsReparsePoint(liveFile)) continue;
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
                BilibiliCacheSafety.TryDeleteDirectory(stageRoot);
                if (!preserveBackup) BilibiliCacheSafety.TryDeleteDirectory(backupRoot);
            }
        }

        public static void ClearLiveForNewLogin(ServerDefinition def, string safetyBackupDir)
        {
            var liveDir = GetLiveCacheDir(def);
            if (!Directory.Exists(liveDir) || BilibiliCacheSafety.IsReparsePoint(liveDir))
                return;

            var liveDb = Path.Combine(liveDir, AccountDbName);
            if (BilibiliSqliteAccountReader.TryReadAccounts(liveDb, out var liveRows, out _) && liveRows.Count > 0)
            {
                CopyLiveToSlotAtomic(def, safetyBackupDir, metadata: null);
            }

            foreach (var rel in ClearableRelativeFiles)
            {
                var p = Path.Combine(liveDir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(p) && !BilibiliCacheSafety.IsReparsePoint(p))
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
            if (BilibiliSqliteAccountReader.TryReadAccounts(liveDb, out var liveRows, out var hasWalPending))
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
            if (!BilibiliCacheSafety.IsSafeRelativePath(relativePath, fileLength, maxSegments: 3))
                return false;

            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            if (ExactAllowedRelativeFiles.Contains(normalized))
                return true;

            var segments = normalized.Split('/');
            return segments.Length == 3 &&
                   string.Equals(segments[0], "cache", StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(segments[1], "HeadIcon", StringComparison.OrdinalIgnoreCase) &&
                   BilibiliCacheSafety.IsAllowedAvatarFile(segments[2]);
        }

        private static List<string> EnumerateAllowedFiles(string rootDir)
        {
            var files = new List<string>();
            Walk(rootDir, 0);
            return files;

            void Walk(string currentDir, int depth)
            {
                if (depth > 2 || BilibiliCacheSafety.IsReparsePoint(currentDir)) return;
                foreach (var file in Directory.EnumerateFiles(currentDir))
                {
                    if (BilibiliCacheSafety.IsReparsePoint(file)) continue;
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
                    if (BilibiliCacheSafety.ExcludedDirNames.Contains(name) || BilibiliCacheSafety.IsReparsePoint(child))
                        continue;
                    Walk(child, depth + 1);
                }
            }
        }

        private static bool IsLoggedOut(string userInfoIniPath)
        {
            var val = BilibiliCacheSafety.ReadIniValue(userInfoIniPath, "LOGOUT", "logout");
            return string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
        }
    }
}

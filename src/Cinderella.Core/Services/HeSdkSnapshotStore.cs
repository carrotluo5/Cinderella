using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using LauncherKit.Core.IO;

namespace Cinderella.Core.Services
{
    internal static class HeSdkSnapshotStore
    {
        internal static readonly string[] RequiredDataFiles = { "HeSDK", "HeSDK.crc", ".kv_mk.bin" };
        internal static readonly string[] OptionalDataFiles = { ".migration_v1.done" };
        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        internal static string GetServerAccountsRoot(string serverId) =>
            Path.Combine(LauncherPaths.AccountsDir, serverId);

        internal static string GetSlotDirectory(string serverId, string accountId) =>
            Path.Combine(GetServerAccountsRoot(serverId), accountId);

        internal static bool HasCompleteHeSdkSnapshot(string serverId, string accountId)
        {
            var dataDir = Path.Combine(GetSlotDirectory(serverId, accountId), "Data");
            return RequiredDataFiles.All(f =>
            {
                var p = Path.Combine(dataDir, f);
                return File.Exists(p) && new FileInfo(p).Length > 0;
            });
        }

        internal static void TryDeleteSlotDirectory(string serverId, string accountId)
        {
            var slotDir = GetSlotDirectory(serverId, accountId);
            if (!Directory.Exists(slotDir)) return;
            try { Directory.Delete(slotDir, true); }
            catch (Exception ex) { LogHelper.LogError(ex, $"DeleteAccountSlot({serverId}/{accountId})"); }
        }

        internal static void ClearLiveLoginFiles(string heSdkDir)
        {
            var dataDir = Path.Combine(heSdkDir, "Data");
            foreach (var name in new[] { "HeSDK", "HeSDK.crc" })
            {
                var p = Path.Combine(dataDir, name);
                if (File.Exists(p)) File.Delete(p);
            }

            var userDataDir = Path.Combine(heSdkDir, "UserData");
            if (Directory.Exists(userDataDir))
            {
                foreach (var u in Directory.GetFiles(userDataDir, "*.u"))
                {
                    File.Delete(u);
                }
            }
        }

        internal static void CopyLiveToFolderAtomic(string heSdkDir, string destinationDir, object metadata)
        {
            var parentDir = Path.GetDirectoryName(destinationDir)!;
            Directory.CreateDirectory(parentDir);

            var liveDataDir = Path.Combine(heSdkDir, "Data");
            foreach (var required in RequiredDataFiles)
            {
                var src = Path.Combine(liveDataDir, required);
                if (!File.Exists(src) || new FileInfo(src).Length == 0)
                    throw new InvalidOperationException($"缺少有效的登录文件：{required}");
            }

            var stagingDir = Path.Combine(parentDir, $".stage-{Guid.NewGuid():N}");
            try
            {
                var stageDataDir = Path.Combine(stagingDir, "Data");
                Directory.CreateDirectory(stageDataDir);
                foreach (var file in RequiredDataFiles)
                    AtomicFileOps.CopyFileShared(Path.Combine(liveDataDir, file), Path.Combine(stageDataDir, file), writeThrough: true);
                foreach (var file in OptionalDataFiles)
                {
                    var src = Path.Combine(liveDataDir, file);
                    if (File.Exists(src))
                        AtomicFileOps.CopyFileShared(src, Path.Combine(stageDataDir, file), writeThrough: true);
                }

                var liveUserData = Path.Combine(heSdkDir, "UserData");
                if (Directory.Exists(liveUserData))
                {
                    var uFiles = Directory.GetFiles(liveUserData, "*.u");
                    if (uFiles.Length > 0)
                    {
                        var stageUserData = Path.Combine(stagingDir, "UserData");
                        Directory.CreateDirectory(stageUserData);
                        foreach (var u in uFiles)
                            AtomicFileOps.CopyFileShared(u, Path.Combine(stageUserData, Path.GetFileName(u)), writeThrough: true);
                    }
                }

                if (metadata != null)
                {
                    File.WriteAllText(
                        Path.Combine(stagingDir, "snapshot.json"),
                        JsonSerializer.Serialize(metadata, JsonOptions),
                        new UTF8Encoding(false));
                }

                AtomicFileOps.ReplaceDirectoryAtomic(stagingDir, destinationDir);
            }
            finally
            {
                AtomicFileOps.TryDeleteDirectory(stagingDir);
            }
        }

        internal static void SwapLiveHeSdkDirectory(string heSdkDir, string slotDir)
        {
            var srcDataDir = Path.Combine(slotDir, "Data");
            var srcUserDataDir = Path.Combine(slotDir, "UserData");
            var liveDataDir = Path.Combine(heSdkDir, "Data");
            var liveUserDataDir = Path.Combine(heSdkDir, "UserData");
            Directory.CreateDirectory(liveDataDir);

            var opId = Guid.NewGuid().ToString("N");
            var stageRoot = Path.Combine(heSdkDir, $".cinderella-stage-{opId}");
            var backupRoot = Path.Combine(heSdkDir, $".cinderella-backup-{opId}");
            var preserveBackup = false;

            try
            {
                var stageData = Path.Combine(stageRoot, "Data");
                Directory.CreateDirectory(stageData);
                foreach (var file in RequiredDataFiles)
                    AtomicFileOps.CopyFileShared(Path.Combine(srcDataDir, file), Path.Combine(stageData, file), writeThrough: true);
                foreach (var file in OptionalDataFiles)
                {
                    var src = Path.Combine(srcDataDir, file);
                    if (File.Exists(src))
                        AtomicFileOps.CopyFileShared(src, Path.Combine(stageData, file), writeThrough: true);
                }

                var hasStagedUserData = false;
                if (Directory.Exists(srcUserDataDir))
                {
                    var uFiles = Directory.GetFiles(srcUserDataDir, "*.u");
                    if (uFiles.Length > 0)
                    {
                        hasStagedUserData = true;
                        var stageUserData = Path.Combine(stageRoot, "UserData");
                        Directory.CreateDirectory(stageUserData);
                        foreach (var u in uFiles)
                            AtomicFileOps.CopyFileShared(u, Path.Combine(stageUserData, Path.GetFileName(u)), writeThrough: true);
                    }
                }

                // Back up existing live files.
                var bakData = Path.Combine(backupRoot, "Data");
                Directory.CreateDirectory(bakData);
                foreach (var name in RequiredDataFiles.Concat(OptionalDataFiles))
                {
                    var liveFile = Path.Combine(liveDataDir, name);
                    if (File.Exists(liveFile))
                        File.Move(liveFile, Path.Combine(bakData, name), overwrite: true);
                }
                if (Directory.Exists(liveUserDataDir))
                {
                    Directory.Move(liveUserDataDir, Path.Combine(backupRoot, "UserData"));
                }

                // Promote staged files into live directory, rolling back on any failure.
                try
                {
                    foreach (var file in Directory.GetFiles(stageData))
                        File.Move(file, Path.Combine(liveDataDir, Path.GetFileName(file)), overwrite: true);

                    if (hasStagedUserData)
                        Directory.Move(Path.Combine(stageRoot, "UserData"), liveUserDataDir);
                }
                catch
                {
                    try
                    {
                        foreach (var name in RequiredDataFiles.Concat(OptionalDataFiles))
                        {
                            var dst = Path.Combine(liveDataDir, name);
                            if (File.Exists(dst)) File.Delete(dst);
                            var bak = Path.Combine(bakData, name);
                            if (File.Exists(bak)) File.Move(bak, dst, overwrite: true);
                        }
                        if (Directory.Exists(liveUserDataDir)) Directory.Delete(liveUserDataDir, true);
                        var bakUser = Path.Combine(backupRoot, "UserData");
                        if (Directory.Exists(bakUser)) Directory.Move(bakUser, liveUserDataDir);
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
                AtomicFileOps.TryDeleteDirectory(stageRoot);
                if (!preserveBackup) AtomicFileOps.TryDeleteDirectory(backupRoot);
            }
        }
    }
}

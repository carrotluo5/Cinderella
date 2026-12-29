using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LauncherKit.Core.Updates;
using KitAppUpdateInfo = LauncherKit.Core.Updates.AppUpdateInfo;
using KitAppUpdateService = LauncherKit.Core.Updates.AppUpdateService;

namespace Cinderella.Core.Services
{
    public sealed record AppUpdateInfo(
        string CurrentVersion,
        string LatestVersion,
        bool Available,
        string ReleaseUrl,
        DateTimeOffset? PublishedAtUtc,
        long DownloadBytes,
        string SourceName = "",
        bool UsedMirror = false);

    public sealed class AppUpdateService
    {
        private static readonly string[] WorkerFiles =
        [
            "Cinderella.exe",
            "Cinderella.dll",
            "Cinderella.Core.dll",
            "LauncherKit.Core.dll",
            "Cinderella.deps.json",
            "Cinderella.runtimeconfig.json"
        ];

        private static readonly IReadOnlySet<string> ProtectedTopLevelNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "logs",
                "config.json",
                "playtime.json",
                "WebView2",
                "CustomMedia",
                "CustomToolIcons",
                "accounts",
                "AccountSnapshots",
                "unins000.exe",
                "unins000.dat"
            };

        private static readonly IReadOnlySet<string> AllowedTopLevelDirectories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Resources",
                "runtimes",
                "wwwroot"
            };

        private readonly KitAppUpdateService _inner;

        public AppUpdateService(string repository, string currentVersion)
        {
            _inner = new KitAppUpdateService(repository, currentVersion, CreateOptions());
        }

        private static AppUpdateOptions CreateOptions() => new()
        {
            AppName = "Cinderella",
            ExeName = "Cinderella.exe",
            MainAssemblyDllName = "Cinderella.dll",
            WorkerFiles = WorkerFiles,
            WorkerArgument = "--cinderella-apply-update",
            UpdateMutex = @"Local\Cinderella.AppUpdate",
            SingleInstanceMutex = @"Local\Cinderella.SingleInstance",
            ReadyEventPrefix = @"Local\Cinderella.UpdateReady.",
            StagePrefix = ".cinderella-update-",
            PackageFileNamePrefix = "Cinderella",
            ProtectedTopLevelNames = ProtectedTopLevelNames,
            AllowedTopLevelDirectories = AllowedTopLevelDirectories,
            EnableLatestJsonManifest = true,
            RequireReleaseManifest = true,
            FallbackLogDirectory = LauncherPaths.ConfigDir,
            LogInfo = LogHelper.Log,
            LogError = LogHelper.LogError
        };

        public static bool IsUpdating => KitAppUpdateService.IsUpdating(CreateOptions());

        public async Task<AppUpdateInfo> CheckAsync(bool preferMirror = true, CancellationToken ct = default) =>
            MapInfo(await _inner.CheckAsync(preferMirror, ct).ConfigureAwait(false));

        public async Task<AppUpdateInfo> PrepareAsync(bool preferMirror = true, CancellationToken ct = default) =>
            MapInfo(await _inner.PrepareAsync(preferMirror, ct).ConfigureAwait(false));

        public void StartPreparedUpdate() => _inner.StartPreparedUpdate();

        public void CompleteSuccessfulStartup() => _inner.CompleteSuccessfulStartup();

        public static bool TryRunWorker(string[] args, Action<string> reportFailure = null) =>
            KitAppUpdateService.TryRunWorker(args, CreateOptions(), reportFailure);

        internal static IReadOnlyList<UpdateEndpoint> BuildCandidateEndpoints(
            Uri githubUri,
            bool preferMirror,
            string preferredSourceName = null) =>
            AppUpdateMirrors.BuildCandidateEndpoints(githubUri, preferMirror, mirrors: null, preferredSourceName)
                .Select(x => new UpdateEndpoint(x.Uri, x.Endpoint.Name, x.Endpoint.IsMirror))
                .ToList();

        internal static AppUpdateInfo ReadReleaseInfo(string json, string repository, string currentVersion) =>
            MapInfo(KitAppUpdateService.ReadReleaseInfo(json, repository, currentVersion, "Cinderella"));

        internal static AppUpdateInfo ReadLatestManifestInfo(string json, string repository, string currentVersion) =>
            MapInfo(KitAppUpdateService.ReadLatestManifestInfo(json, repository, currentVersion, "Cinderella"));

        internal static byte[] ParseChecksum(string text, string fileName) =>
            KitAppUpdateService.ParseChecksum(text, fileName);

        internal static void ValidateArchive(Stream package, bool verifyManifestHashes = false) =>
            KitAppUpdateService.ValidateArchive(package, CreateOptions(), verifyManifestHashes);

        internal static int ReplaceInstalledFiles(string installation, string source, string backup) =>
            KitAppUpdateService.ReplaceInstallationFiles(installation, source, backup, CreateOptions());

        internal static bool WriteUpdateLog(string installation, string message, Exception error = null) =>
            KitAppUpdateService.WriteUpdateLog(installation, message, CreateOptions(), error);

        private static AppUpdateInfo MapInfo(KitAppUpdateInfo info) => new(
            info.CurrentVersion,
            info.LatestVersion,
            info.Available,
            info.ReleaseUrl,
            info.PublishedAtUtc,
            info.DownloadBytes,
            info.SourceName ?? "",
            info.UsedMirror);

        internal sealed record UpdateEndpoint(Uri Uri, string SourceName, bool IsMirror);
    }
}

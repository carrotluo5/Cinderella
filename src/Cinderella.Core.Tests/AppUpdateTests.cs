using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Services;
using KitAppUpdateMirrors = LauncherKit.Core.Updates.AppUpdateMirrors;
using Xunit;

namespace Cinderella.Core.Tests
{
    public sealed class AppUpdateTests
    {
        private const string Repository = "Owner/Cinderella";
        private const string Package = "Cinderella-0.2.0-win-x64-update.zip";

        [Fact]
        public void BuildsMirrorFirstOrDirectFirstCandidateEndpoints()
        {
            var uri = new Uri("https://github.com/Owner/Cinderella/releases/latest/download/latest.json");

            var mirrorFirst = AppUpdateService.BuildCandidateEndpoints(uri, preferMirror: true);
            Assert.Equal(KitAppUpdateMirrors.DefaultMirrors.Count + 1, mirrorFirst.Count);
            Assert.All(mirrorFirst.Take(KitAppUpdateMirrors.DefaultMirrors.Count), e => Assert.True(e.IsMirror));
            Assert.False(mirrorFirst[^1].IsMirror);
            Assert.Equal(uri, mirrorFirst[^1].Uri);
            Assert.StartsWith("https://edgeone.gh-proxy.org/", mirrorFirst[0].Uri.AbsoluteUri, StringComparison.Ordinal);

            var directFirst = AppUpdateService.BuildCandidateEndpoints(uri, preferMirror: false);
            Assert.False(directFirst[0].IsMirror);
            Assert.Equal(uri, directFirst[0].Uri);
            Assert.All(directFirst.Skip(1), e => Assert.True(e.IsMirror));

            var reordered = AppUpdateService.BuildCandidateEndpoints(uri, preferMirror: true, "ghproxy.net");
            Assert.Equal("ghproxy.net", reordered[0].SourceName);
            Assert.Equal(uri, reordered[^1].Uri);
        }

        [Fact]
        public void ParsesLatestManifestAndValidatesVersionAndAssetNames()
        {
            var sha = new string('A', 64);
            var json = LatestManifestJson("0.2.0", sha);
            var info = AppUpdateService.ReadLatestManifestInfo(json, Repository, "0.1.0");
            Assert.True(info.Available);
            Assert.Equal("0.2.0", info.LatestVersion);
            Assert.Equal(2048, info.DownloadBytes);
            Assert.False(AppUpdateService.ReadLatestManifestInfo(json, Repository, "0.2.0").Available);
            Assert.Throws<InvalidDataException>(() =>
                AppUpdateService.ReadLatestManifestInfo(LatestManifestJson("0.2.0", sha, packageName: "Other.zip"), Repository, "0.1.0"));
            Assert.Throws<InvalidDataException>(() =>
                AppUpdateService.ReadLatestManifestInfo(LatestManifestJson("0.2.0", "badhash"), Repository, "0.1.0"));
        }

        [Fact]
        public void OnlyOffersNewerStableReleasesWithBothRepositoryAssets()
        {
            var info = AppUpdateService.ReadReleaseInfo(ReleaseJson("v0.2.0"), Repository, "0.1.0");
            Assert.True(info.Available);
            Assert.Equal("0.2.0", info.LatestVersion);
            Assert.Equal(1024, info.DownloadBytes);
            Assert.False(AppUpdateService.ReadReleaseInfo(ReleaseJson("v0.2.0"), Repository, "0.2.0").Available);
            Assert.False(AppUpdateService.ReadReleaseInfo(ReleaseJson("v0.2.0", preRelease: true), Repository, "0.1.0").Available);
            Assert.False(AppUpdateService.ReadReleaseInfo(ReleaseJson("v0.2.0-beta.1"), Repository, "0.1.0").Available);
            Assert.Throws<InvalidDataException>(() =>
                AppUpdateService.ReadReleaseInfo(ReleaseJson("v0.2.0", owner: "AnotherOwner"), Repository, "0.1.0"));
        }

        [Fact]
        public void ChecksumMustNameTheReleasePackage()
        {
            var hex = new string('A', 64);
            var hash = AppUpdateService.ParseChecksum($"{hex}  {Package}\n", Package);
            Assert.Equal(hex, Convert.ToHexString(hash));
            Assert.Throws<InvalidDataException>(() =>
                AppUpdateService.ParseChecksum($"{hex}  SomeOtherPackage.zip", Package));
        }

        [Fact]
        public void AllowsUpdateArchiveWithRequiredInstalledFiles()
        {
            using var archive = CreateArchiveWith("de/PresentationCore.resources.dll");
            AppUpdateService.ValidateArchive(archive);
        }

        [Fact]
        public void ValidatesBuiltReleaseArchive()
        {
            var packagePath = Environment.GetEnvironmentVariable("CINDERELLA_UPDATE_PACKAGE_TEST_PATH");
            var manifestPath = Environment.GetEnvironmentVariable("CINDERELLA_LATEST_MANIFEST_TEST_PATH");
            if (string.IsNullOrWhiteSpace(packagePath) && string.IsNullOrWhiteSpace(manifestPath))
                return;

            Assert.False(string.IsNullOrWhiteSpace(packagePath));
            Assert.True(File.Exists(packagePath));
            using var archive = File.OpenRead(packagePath);
            AppUpdateService.ValidateArchive(archive, verifyManifestHashes: true);

            if (!string.IsNullOrWhiteSpace(manifestPath))
            {
                Assert.True(File.Exists(manifestPath));
                var text = File.ReadAllText(manifestPath, Encoding.UTF8);
                var info = AppUpdateService.ReadLatestManifestInfo(text, "carrotluo5/Cinderella", "0.0.0");
                Assert.True(info.Available);
                Assert.Equal(new FileInfo(packagePath).Length, info.DownloadBytes);

                using var doc = JsonDocument.Parse(text);
                var expectedHash = doc.RootElement.GetProperty("packageSha256").GetString();
                archive.Position = 0;
                Assert.Equal(expectedHash, Convert.ToHexString(SHA256.HashData(archive)));
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void ValidatesManifestCoverageAndContent(bool missingEntry, bool wrongHash)
        {
            using var archive = CreateArchiveWith("Cinderella.Core.pdb");
            using (var package = new ZipArchive(archive, ZipArchiveMode.Update, leaveOpen: true))
            {
                var entries = package.Entries
                    .Where(entry => !missingEntry || entry.FullName != "Cinderella.Core.pdb")
                    .Select(entry => new
                    {
                        path = entry.FullName,
                        sha256 = wrongHash && entry.FullName == "Cinderella.Core.pdb"
                            ? new string('0', 64)
                            : Convert.ToHexString(SHA256.HashData(new byte[] { 0x42 }))
                    })
                    .ToArray();
                using var manifest = package.CreateEntry("Resources/ReleaseManifest.json").Open();
                JsonSerializer.Serialize(manifest, new { schemaVersion = 1, files = entries });
            }
            archive.Position = 0;
            if (missingEntry || wrongHash)
                Assert.Throws<InvalidDataException>(() => AppUpdateService.ValidateArchive(archive, verifyManifestHashes: true));
            else
                AppUpdateService.ValidateArchive(archive, verifyManifestHashes: true);
        }

        [Theory]
        [InlineData("wwwroot/../config.json")]
        [InlineData("wwwroot/backslash\\escape")]
        [InlineData("wwwroot/asset.css:alternate")]
        [InlineData("wwwroot/COM1.js")]
        [InlineData("wwwroot/INDEX.HTML")]
        [InlineData("wwwroot/index.html/child")]
        [InlineData("logs/cinderella.log")]
        [InlineData("de/user-data.json")]
        [InlineData("unins000.exe")]
        public void RejectsUpdatePathsThatConflictOrTouchUserData(string extraEntry)
        {
            using var archive = CreateArchiveWith(extraEntry);
            Assert.Throws<InvalidDataException>(() => AppUpdateService.ValidateArchive(archive));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReplacesAppFilesAndRestoresPreviousFilesWhenMoveFails(bool causeFailure)
        {
            var directory = Path.Combine(Path.GetTempPath(), "cinderella-app-update-" + Guid.NewGuid().ToString("N"));
            var root = Directory.CreateDirectory(Path.Combine(directory, "old")).FullName;
            var src = Directory.CreateDirectory(Path.Combine(directory, "new")).FullName;
            var backup = Path.Combine(directory, "backup");
            try
            {
                WriteFile(root, "Cinderella.dll", "old code");
                WriteFile(root, "wwwroot/index.html", "old index");
                WriteFile(root, "wwwroot/assets/old.js", "old asset");
                WriteFile(root, "logs/cinderella.log", "user logs");
                WriteFile(src, "Cinderella.dll", "new code");
                WriteFile(src, "wwwroot/index.html", "new index");
                if (causeFailure)
                {
                    Directory.CreateDirectory(Path.Combine(root, "blocked"));
                    WriteFile(src, "blocked", "file where directory exists");
                }

                if (causeFailure)
                {
                    Assert.Throws<IOException>(() => AppUpdateService.ReplaceInstalledFiles(root, src, backup));
                    Assert.Equal("old code", File.ReadAllText(Path.Combine(root, "Cinderella.dll")));
                    Assert.Equal("old index", File.ReadAllText(Path.Combine(root, "wwwroot/index.html")));
                }
                else
                {
                    AppUpdateService.ReplaceInstalledFiles(root, src, backup);
                    Assert.Equal("new code", File.ReadAllText(Path.Combine(root, "Cinderella.dll")));
                    Assert.Equal("new index", File.ReadAllText(Path.Combine(root, "wwwroot/index.html")));
                    Assert.False(File.Exists(Path.Combine(root, "wwwroot/assets/old.js")));
                }
                Assert.Equal("user logs", File.ReadAllText(Path.Combine(root, "logs/cinderella.log")));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        private static MemoryStream CreateArchiveWith(string extraEntry)
        {
            var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var path in new[]
                {
                    "Cinderella.exe", "Cinderella.dll", "Cinderella.Core.dll", "LauncherKit.Core.dll",
                    "Cinderella.deps.json", "Cinderella.runtimeconfig.json",
                    "wwwroot/index.html", extraEntry
                })
                {
                    using var entry = zip.CreateEntry(path).Open();
                    entry.WriteByte(0x42);
                }
            }
            stream.Position = 0;
            return stream;
        }

        private static string LatestManifestJson(string version, string sha, string packageName = null) =>
            JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                version,
                tag = $"v{version}",
                publishedAtUtc = "2026-12-26T00:00:00Z",
                packageName = packageName ?? $"Cinderella-{version}-win-x64-update.zip",
                packageSize = 2048,
                packageSha256 = sha,
                checksumName = $"Cinderella-{version}-win-x64-update.zip.sha256",
                setupName = $"Cinderella-{version}-win-x64-setup.exe"
            });

        private static string ReleaseJson(string tag, bool preRelease = false, string owner = "Owner") =>
            JsonSerializer.Serialize(new
            {
                tag_name = tag,
                draft = false,
                prerelease = preRelease,
                published_at = "2026-12-26T00:00:00Z",
                assets = new[]
                {
                    new { name = Package, browser_download_url = $"https://github.com/{owner}/Cinderella/releases/download/{tag}/{Package}", size = 1024 },
                    new { name = Package + ".sha256", browser_download_url = $"https://github.com/{owner}/Cinderella/releases/download/{tag}/{Package}.sha256", size = 106 }
                }
            });

        private static void WriteFile(string root, string relative, string content)
        {
            var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }
    }
}

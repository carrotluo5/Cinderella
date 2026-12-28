using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Cinderella.Core.Services;
using Xunit;

namespace Cinderella.Core.Tests
{
    public sealed class DiscoveryAndHandshakeTests : IDisposable
    {
        private readonly string _tempDir;

        public DiscoveryAndHandshakeTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "cinderella-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }

        [Fact]
        public void ReadsChecksummedGameConfAndRejectsTamperedDigest()
        {
            var file = Path.Combine(_tempDir, "game.conf.dat");
            var line = "[{\"gamePackageVersion\":\"1.0.1.0\"},{\"gamePackageRegion\":\"glb_release\"},{\"SilverPalacerPath\":\"D:\\\\Test\\\\Silver Palace\"}]";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(line))).ToLowerInvariant();
            File.WriteAllText(file, line + "\n" + hash + "\n", new UTF8Encoding(false));

            var parsed = SilverPalaceDiscoveryService.ReadChecksummedKeyValueArrayFile(file);
            Assert.NotNull(parsed);
            Assert.Equal("1.0.1.0", parsed["gamePackageVersion"]);
            Assert.Equal("glb_release", parsed["gamePackageRegion"]);

            File.WriteAllText(file, line + "\n" + new string('0', 64) + "\n", new UTF8Encoding(false));
            Assert.Null(SilverPalaceDiscoveryService.ReadChecksummedKeyValueArrayFile(file));
        }

        [Fact]
        public void NormalizesGameRootAndPicksNewestVersionedLauncher()
        {
            var launcherRoot = Path.Combine(_tempDir, "SilverPalaceLauncherCN");
            var gameRoot = Path.Combine(launcherRoot, "Silver Palace");
            var shipping = Path.Combine(gameRoot, "SilverPalace", "Binaries", "Win64", ServerCatalog.ShippingExeName);
            Directory.CreateDirectory(Path.GetDirectoryName(shipping)!);
            File.WriteAllBytes(shipping, new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(launcherRoot, ServerCatalog.LauncherBootstrapExeName), new byte[] { 1 });

            var oldExe = Path.Combine(launcherRoot, "1.2.9.10", ServerCatalog.Cn.LauncherExeName);
            var newExe = Path.Combine(launcherRoot, "1.2.10.2", ServerCatalog.Cn.LauncherExeName);
            Directory.CreateDirectory(Path.GetDirectoryName(oldExe)!);
            Directory.CreateDirectory(Path.GetDirectoryName(newExe)!);
            File.WriteAllBytes(oldExe, new byte[] { 1 });
            File.WriteAllBytes(newExe, new byte[] { 1 });

            Assert.Equal(gameRoot, SilverPalaceDiscoveryService.NormalizeGameRoot(shipping));
            Assert.Equal(gameRoot, SilverPalaceDiscoveryService.NormalizeGameRoot(launcherRoot));
            Assert.Equal(newExe, SilverPalaceDiscoveryService.FindNewestVersionedLauncherExe(launcherRoot, ServerCatalog.Cn.LauncherExeName));
        }

        [Fact]
        public void ExtractsConstantsAndBuildsValidRoundTripHandshake()
        {
            var syntheticKey = "0123456789ABCDEF01234567"; // 24 bytes
            var syntheticIv = "ABCDEF0123456789";          // 16 bytes
            var keyB64 = Convert.ToBase64String(Encoding.ASCII.GetBytes(syntheticKey));

            // Pack synthetic binary image with IV + gap + Key + Base64(Key) + env + updater anchor.
            using var ms = new MemoryStream();
            void WriteBytes(string s) => ms.Write(Encoding.ASCII.GetBytes(s));
            void Zero(int n) => ms.Write(new byte[n]);
            Zero(32);
            WriteBytes(syntheticIv);
            Zero(4);
            WriteBytes(syntheticKey);
            Zero(8);
            WriteBytes(keyB64);
            Zero(8);
            WriteBytes("official_cn_release");
            Zero(2);
            WriteBytes("SilverPalaceLauncherCN_UpdateServer");
            Zero(16);

            using var constants = SilverPalaceHandshake.ExtractConstants(ms.ToArray(), "SilverPalaceLauncherCN_");
            Assert.Equal("official_cn_release", constants.Env);

            var handoff = SilverPalaceHandshake.BuildHandoff(
                constants, _tempDir, "abcdef0123456789", "windows_release", "AA:BB:CC:DD:EE:FF",
                new DateTime(2026, 12, 25, 20, 0, 0));

            Assert.StartsWith("SilverPalace_", handoff.MappingName);
            Assert.Equal(handoff.MappingName, Encoding.ASCII.GetString(SilverPalaceHandshake.Unseal(handoff.KeyArgument, constants.Key, constants.Iv)));

            var json = Encoding.UTF8.GetString(SilverPalaceHandshake.Unseal(handoff.SealedJsonBase64, constants.Key, constants.Iv));
            Assert.Contains("\"env\":\"official_cn_release\"", json);
            Assert.Contains(keyB64, json);
            Assert.Contains("|" + keyB64, json);
        }

        [Fact]
        public void NormalizesBilibiliGameRootAndExtractsBilibiliConstantsAndMonitorUdid()
        {
            var launcherRoot = Path.Combine(_tempDir, "SilverPalaceLauncherBilibili");
            var gameRoot = Path.Combine(launcherRoot, "Game", "Silver Palace BiliBili");
            var shipping = Path.Combine(gameRoot, "SilverPalace", "Binaries", "Win64", ServerCatalog.ShippingExeName);
            Directory.CreateDirectory(Path.GetDirectoryName(shipping)!);
            File.WriteAllBytes(shipping, new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(launcherRoot, ServerCatalog.LauncherBootstrapExeName), new byte[] { 1 });

            var verDir = Path.Combine(launcherRoot, "1.2.8.2417");
            var verExe = Path.Combine(verDir, ServerCatalog.Bilibili.LauncherExeName);
            Directory.CreateDirectory(verDir);
            File.WriteAllBytes(verExe, new byte[] { 1 });
            File.WriteAllText(Path.Combine(verDir, "hesdk_monitor_meta.json"), "{\"udid\":\"synthetic-bili-udid-1234\"}", new UTF8Encoding(false));

            Assert.Equal(gameRoot, SilverPalaceDiscoveryService.NormalizeGameRoot(launcherRoot));
            Assert.Equal(gameRoot, SilverPalaceDiscoveryService.NormalizeGameRoot(shipping));
            Assert.Equal(verExe, SilverPalaceDiscoveryService.FindNewestVersionedLauncherExe(launcherRoot, ServerCatalog.Bilibili.LauncherExeName));
            Assert.Equal("synthetic-bili-udid-1234", SilverPalaceHandshake.TryReadUdidFromMonitorMeta(verExe));

            var syntheticKey = "0123456789ABCDEF01234567";
            var syntheticIv = "ABCDEF0123456789";
            var keyB64 = Convert.ToBase64String(Encoding.ASCII.GetBytes(syntheticKey));

            using var ms = new MemoryStream();
            void WriteBytes(string s) => ms.Write(Encoding.ASCII.GetBytes(s));
            void Zero(int n) => ms.Write(new byte[n]);
            Zero(16);
            WriteBytes(syntheticIv);
            Zero(4);
            WriteBytes(syntheticKey);
            Zero(8);
            WriteBytes(keyB64);
            Zero(8);
            WriteBytes("official_cn_release");
            Zero(5);
            WriteBytes("SilverPalaceLauncherCN_OFFICIAL_BILIBILI_UpdateServer");
            Zero(8);

            using var constants = SilverPalaceHandshake.ExtractConstants(ms.ToArray(), ServerCatalog.Bilibili.UpdaterPrefix);
            Assert.Equal("official_cn_release", constants.Env);
        }
    }
}

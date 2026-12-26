using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Cinderella.Core.Services
{
    public sealed record AppUpdateMirror(string Id, string DisplayName, string Prefix);

    public sealed record AppUpdateInfo(
        string CurrentVersion,
        string LatestVersion,
        bool Available,
        string ReleaseUrl,
        DateTimeOffset? PublishedAtUtc,
        long DownloadBytes,
        string SourceName = "",
        bool UsedMirror = false);

    public sealed partial class AppUpdateService
    {
        public static IReadOnlyList<AppUpdateMirror> BuiltInMirrors { get; } = new[]
        {
            new AppUpdateMirror("gh-proxy-com", "gh-proxy.com 镜像", "https://gh-proxy.com/"),
            new AppUpdateMirror("hk-gh-proxy", "hk.gh-proxy.org 镜像", "https://hk.gh-proxy.org/"),
            new AppUpdateMirror("gh-proxy-org", "gh-proxy.org 镜像", "https://gh-proxy.org/"),
            new AppUpdateMirror("ghproxy-net", "ghproxy.net 镜像", "https://ghproxy.net/"),
            new AppUpdateMirror("ghfast-top", "ghfast.top 镜像", "https://ghfast.top/")
        };

        private const int ReleaseMetadataLimit = 2 * 1024 * 1024;
        private const int ChecksumLimit = 512;
        private const long PackageSizeLimit = 256L * 1024 * 1024;
        private static readonly HttpClient Http = CreateHttpClient();

        private readonly string _repository;
        private readonly Version _currentVersion;
        private readonly SemaphoreSlim _preparation = new(1, 1);
        private PreparedUpdate _prepared;

        public AppUpdateService(string repository, string currentVersion)
        {
            _repository = repository?.Trim() ?? "";
            if (_repository.Length > 0 && !Regex.IsMatch(_repository, @"\A[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+\z"))
                throw new ArgumentException("GitHub 更新仓库应使用 owner/repository 格式。", nameof(repository));
            _currentVersion = ParseVersion(currentVersion)
                ?? throw new ArgumentException("启动器版本应使用主版本.次版本.修订号格式。", nameof(currentVersion));
        }

        public async Task<AppUpdateInfo> CheckAsync(bool preferMirror = true, CancellationToken ct = default) =>
            (await GetLatestReleaseAsync(preferMirror, ct).ConfigureAwait(false)).Info;

        public async Task<AppUpdateInfo> PrepareAsync(bool preferMirror = true, CancellationToken ct = default)
        {
            if (!await _preparation.WaitAsync(0, ct).ConfigureAwait(false))
                throw new InvalidOperationException("正在准备更新，请稍候。");
            string directory = null;
            try
            {
                var release = await GetLatestReleaseAsync(preferMirror, ct).ConfigureAwait(false);
                if (!release.Info.Available)
                {
                    ClearPrepared();
                    return release.Info;
                }

                if (_prepared?.Info.LatestVersion == release.Info.LatestVersion &&
                    File.Exists(Path.Combine(_prepared.Directory, PackageFileName)))
                    return _prepared.Info;

                ClearPrepared();
                var stage = CreateStage();
                directory = stage.Directory;

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromMinutes(20));

                var (checksumText, checksumSource) = await ReadSmallAssetAcrossEndpointsAsync(
                    release.ChecksumUrl, preferMirror, release.Info.SourceName, timeout.Token).ConfigureAwait(false);
                var expectedHash = ParseChecksum(checksumText, release.PackageName);
                if (release.ManifestSha256 != null &&
                    !CryptographicOperations.FixedTimeEquals(expectedHash, release.ManifestSha256))
                {
                    throw new InvalidDataException("更新清单中的 SHA-256 与校验文件不一致。");
                }

                var (downloadSource, usedMirror) = await DownloadPackageAcrossEndpointsAsync(
                    release, directory, expectedHash, preferMirror, checksumSource, timeout.Token).ConfigureAwait(false);
                var finalInfo = release.Info with { SourceName = downloadSource, UsedMirror = usedMirror };
                var prepared = new PreparedUpdate(stage.Id, directory, expectedHash, finalInfo);
                _prepared = prepared;
                directory = null;
                return prepared.Info;
            }
            finally
            {
                if (directory != null) TryDeleteStage(directory);
                _preparation.Release();
            }
        }

        internal static IReadOnlyList<UpdateEndpoint> BuildCandidateEndpoints(
            Uri githubUri,
            bool preferMirror,
            string preferredSourceName = null)
        {
            var direct = new UpdateEndpoint(githubUri, "GitHub 直连", IsMirror: false);
            var mirrors = BuiltInMirrors
                .Select(m => new UpdateEndpoint(new Uri(m.Prefix + githubUri.AbsoluteUri), m.DisplayName, IsMirror: true))
                .ToList();

            var ordered = new List<UpdateEndpoint>(mirrors.Count + 1);
            if (preferMirror)
            {
                ordered.AddRange(mirrors);
                ordered.Add(direct);
            }
            else
            {
                ordered.Add(direct);
                ordered.AddRange(mirrors);
            }

            if (!string.IsNullOrWhiteSpace(preferredSourceName))
            {
                var idx = ordered.FindIndex(e => string.Equals(e.SourceName, preferredSourceName, StringComparison.Ordinal));
                if (idx > 0)
                {
                    var match = ordered[idx];
                    ordered.RemoveAt(idx);
                    ordered.Insert(0, match);
                }
            }

            return ordered;
        }

        private async Task<Release> GetLatestReleaseAsync(bool preferMirror, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(_repository))
                throw new InvalidOperationException("此构建尚未配置 GitHub 更新仓库。");

            var manifestUri = new Uri($"https://github.com/{_repository}/releases/latest/download/latest.json");
            var endpoints = BuildCandidateEndpoints(manifestUri, preferMirror);
            Exception lastManifestError = null;

            foreach (var endpoint in endpoints)
            {
                try
                {
                    using var epTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    epTimeout.CancelAfter(TimeSpan.FromSeconds(endpoint.IsMirror ? 8 : 15));
                    using var response = await GetAssetAsync(endpoint, epTimeout.Token).ConfigureAwait(false);
                    await using var data = await response.Content.ReadAsStreamAsync(epTimeout.Token).ConfigureAwait(false);
                    using var buffer = new MemoryStream();
                    await CopyBoundedAsync(data, buffer, ReleaseMetadataLimit, epTimeout.Token).ConfigureAwait(false);
                    var jsonText = Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF');
                    using var json = JsonDocument.Parse(jsonText);
                    return ParseLatestManifest(json.RootElement, _repository, _currentVersion, endpoint.SourceName, endpoint.IsMirror);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastManifestError = ex;
                    LogHelper.Log($"[Update] latest.json via {endpoint.SourceName} failed: {ex.Message}");
                }
            }

            LogHelper.Log($"[Update] Falling back to GitHub Releases API (last latest.json error: {lastManifestError?.Message})");
            using var apiTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            apiTimeout.CancelAfter(TimeSpan.FromSeconds(20));
            var apiUri = new Uri($"https://api.github.com/repos/{_repository}/releases/latest");
            using var request = new HttpRequestMessage(HttpMethod.Get, apiUri);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            using var apiResponse = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, apiTimeout.Token).ConfigureAwait(false);
            if (apiResponse.StatusCode == HttpStatusCode.NotFound)
                throw new InvalidOperationException("GitHub 更新仓库尚无公开发行版，或更新仓库无法访问。");
            if (apiResponse.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new InvalidOperationException("GitHub 更新检查暂时受限，请稍后重试。");
            apiResponse.EnsureSuccessStatusCode();

            await using var apiStream = await apiResponse.Content.ReadAsStreamAsync(apiTimeout.Token).ConfigureAwait(false);
            using var apiBuffer = new MemoryStream();
            await CopyBoundedAsync(apiStream, apiBuffer, ReleaseMetadataLimit, apiTimeout.Token).ConfigureAwait(false);
            using var apiJson = JsonDocument.Parse(apiBuffer.ToArray());
            return ParseRelease(apiJson.RootElement, _repository, _currentVersion, "GitHub API", usedMirror: false);
        }

        internal static AppUpdateInfo ReadReleaseInfo(string json, string repository, string currentVersion)
        {
            using var document = JsonDocument.Parse(json);
            return ParseRelease(document.RootElement, repository, ParseVersion(currentVersion), "GitHub API", usedMirror: false).Info;
        }

        internal static AppUpdateInfo ReadLatestManifestInfo(string json, string repository, string currentVersion)
        {
            using var document = JsonDocument.Parse(json);
            return ParseLatestManifest(document.RootElement, repository, ParseVersion(currentVersion), "mirror", usedMirror: true).Info;
        }

        private static Release ParseLatestManifest(
            JsonElement json,
            string repository,
            Version current,
            string sourceName,
            bool usedMirror)
        {
            if (json.ValueKind != JsonValueKind.Object ||
                !json.TryGetProperty("schemaVersion", out var schemaProp) ||
                schemaProp.ValueKind != JsonValueKind.Number ||
                !schemaProp.TryGetInt32(out var schemaVersion) ||
                schemaVersion != 1)
                throw new InvalidDataException("latest.json 清单版本无效。");

            var versionStr = json.TryGetProperty("version", out var verProp) && verProp.ValueKind == JsonValueKind.String
                ? verProp.GetString()
                : null;
            var tag = json.TryGetProperty("tag", out var tagProp) && tagProp.ValueKind == JsonValueKind.String
                ? tagProp.GetString()
                : null;
            var version = ParseVersion(versionStr);
            if (version == null || !string.Equals(tag, $"v{version}", StringComparison.Ordinal))
                throw new InvalidDataException("latest.json 版本号或标签格式无效。");

            var publishedAt = json.TryGetProperty("publishedAtUtc", out var tsProp) &&
                              tsProp.ValueKind == JsonValueKind.String &&
                              tsProp.TryGetDateTimeOffset(out var parsedTs)
                ? parsedTs
                : (DateTimeOffset?)null;
            var releaseUrl = $"https://github.com/{repository}/releases/tag/{tag}";
            var info = new AppUpdateInfo(current.ToString(), version.ToString(), version > current, releaseUrl, publishedAt, 0, sourceName, usedMirror);
            if (!info.Available)
                return new Release(info, null, null, null, null);

            var expectedPackageName = $"Cinderella-{version}-win-x64-update.zip";
            var expectedChecksumName = expectedPackageName + ".sha256";
            var packageName = json.TryGetProperty("packageName", out var pkgProp) ? pkgProp.GetString() : null;
            var checksumName = json.TryGetProperty("checksumName", out var chkProp) ? chkProp.GetString() : null;
            var packageSize = json.TryGetProperty("packageSize", out var sizeProp) && sizeProp.TryGetInt64(out var parsedSize)
                ? parsedSize
                : 0;
            if (!string.Equals(packageName, expectedPackageName, StringComparison.Ordinal) ||
                !string.Equals(checksumName, expectedChecksumName, StringComparison.Ordinal) ||
                packageSize <= 0 || packageSize > PackageSizeLimit)
                throw new InvalidDataException("latest.json 缺少有效的更新包信息。");

            byte[] manifestHash = null;
            if (json.TryGetProperty("packageSha256", out var hashProp) &&
                hashProp.ValueKind == JsonValueKind.String)
            {
                var hashText = hashProp.GetString()?.Trim();
                if (!string.IsNullOrEmpty(hashText))
                {
                    if (hashText.Length != 64 || !hashText.All(Uri.IsHexDigit))
                        throw new InvalidDataException("latest.json 中的 packageSha256 无效。");
                    manifestHash = Convert.FromHexString(hashText);
                }
            }

            var pkgUrl = new Uri($"https://github.com/{repository}/releases/download/{tag}/{expectedPackageName}");
            var chkUrl = new Uri($"https://github.com/{repository}/releases/download/{tag}/{expectedChecksumName}");
            return new Release(info with { DownloadBytes = packageSize }, expectedPackageName, pkgUrl, chkUrl, manifestHash);
        }

        private static Release ParseRelease(
            JsonElement json,
            string repository,
            Version current,
            string sourceName,
            bool usedMirror)
        {
            var tag = json.GetProperty("tag_name").GetString();
            var version = tag?.StartsWith('v') == true ? ParseVersion(tag[1..]) : null;
            if (version == null || json.GetProperty("draft").GetBoolean() || json.GetProperty("prerelease").GetBoolean())
                return new Release(new AppUpdateInfo(current.ToString(), null, false, null, null, 0, sourceName, usedMirror), null, null, null, null);

            var publishedAt = json.TryGetProperty("published_at", out var timestamp) &&
                              timestamp.ValueKind == JsonValueKind.String &&
                              timestamp.TryGetDateTimeOffset(out var parsedTimestamp)
                ? parsedTimestamp
                : (DateTimeOffset?)null;
            var releaseUrl = $"https://github.com/{repository}/releases/tag/{tag}";
            var info = new AppUpdateInfo(current.ToString(), version.ToString(), version > current, releaseUrl, publishedAt, 0, sourceName, usedMirror);
            if (!info.Available)
                return new Release(info, null, null, null, null);

            var packageName = $"Cinderella-{version}-win-x64-update.zip";
            var checksumName = packageName + ".sha256";
            var assets = json.GetProperty("assets").EnumerateArray().ToArray();
            var package = FindAsset(assets, repository, tag, packageName, PackageSizeLimit);
            var checksum = FindAsset(assets, repository, tag, checksumName, ChecksumLimit);
            return new Release(info with { DownloadBytes = package.Size }, packageName, package.Url, checksum.Url, null);
        }

        private static (Uri Url, long Size) FindAsset(JsonElement[] assets, string repository, string tag, string name, long limit)
        {
            var matches = assets.Where(asset => asset.GetProperty("name").GetString() == name).ToArray();
            var expectedUrl = $"https://github.com/{repository}/releases/download/{tag}/{name}";
            if (matches.Length != 1 ||
                !string.Equals(matches[0].GetProperty("browser_download_url").GetString(), expectedUrl, StringComparison.OrdinalIgnoreCase) ||
                !matches[0].GetProperty("size").TryGetInt64(out var size) || size <= 0 || size > limit)
                throw new InvalidDataException("GitHub 发行版缺少有效的更新包或 SHA-256 校验文件。");
            return (new Uri(expectedUrl), size);
        }

        private static async Task<(string Text, string SourceName)> ReadSmallAssetAcrossEndpointsAsync(
            Uri githubUrl,
            bool preferMirror,
            string preferredSource,
            CancellationToken ct)
        {
            Exception lastError = null;
            foreach (var endpoint in BuildCandidateEndpoints(githubUrl, preferMirror, preferredSource))
            {
                try
                {
                    using var epTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    epTimeout.CancelAfter(TimeSpan.FromSeconds(endpoint.IsMirror ? 8 : 15));
                    using var response = await GetAssetAsync(endpoint, epTimeout.Token).ConfigureAwait(false);
                    using var buffer = new MemoryStream();
                    await using var stream = await response.Content.ReadAsStreamAsync(epTimeout.Token).ConfigureAwait(false);
                    await CopyBoundedAsync(stream, buffer, ChecksumLimit, epTimeout.Token).ConfigureAwait(false);
                    var text = Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF');
                    if (Regex.IsMatch(text.Trim(), @"\A[a-fA-F0-9]{64}[ \t]+\*?[^\r\n]+\z"))
                        return (text, endpoint.SourceName);
                    throw new InvalidDataException("校验文件格式无效。");
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    LogHelper.Log($"[Update] Checksum via {endpoint.SourceName} failed: {ex.Message}");
                }
            }

            throw new InvalidOperationException($"无法获取更新校验文件：{lastError?.Message}", lastError);
        }

        private static async Task<(string SourceName, bool UsedMirror)> DownloadPackageAcrossEndpointsAsync(
            Release release,
            string directory,
            byte[] expectedHash,
            bool preferMirror,
            string preferredSource,
            CancellationToken ct)
        {
            Exception lastError = null;
            var targetPath = Path.Combine(directory, PackageFileName);

            foreach (var endpoint in BuildCandidateEndpoints(release.PackageUrl, preferMirror, preferredSource))
            {
                var tempPath = Path.Combine(directory, $"download-{Guid.NewGuid():N}.tmp");
                try
                {
                    using var epTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    epTimeout.CancelAfter(TimeSpan.FromMinutes(endpoint.IsMirror ? 5 : 10));
                    using var response = await GetAssetAsync(endpoint, epTimeout.Token).ConfigureAwait(false);
                    await using (var source = await response.Content.ReadAsStreamAsync(epTimeout.Token).ConfigureAwait(false))
                    await using (var target = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous))
                    {
                        var bytes = await CopyBoundedAsync(source, target, release.Info.DownloadBytes, epTimeout.Token).ConfigureAwait(false);
                        if (bytes != release.Info.DownloadBytes)
                            throw new InvalidDataException("更新包下载不完整。");
                        target.Position = 0;
                        var hash = await SHA256.HashDataAsync(target, epTimeout.Token).ConfigureAwait(false);
                        if (!CryptographicOperations.FixedTimeEquals(hash, expectedHash))
                            throw new InvalidDataException("更新包 SHA-256 校验失败。");
                        target.Position = 0;
                        ValidateArchive(target, verifyManifestHashes: true);
                    }

                    File.Move(tempPath, targetPath, overwrite: true);
                    return (endpoint.SourceName, endpoint.IsMirror);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    TryDeleteFile(tempPath);
                    throw;
                }
                catch (Exception ex)
                {
                    TryDeleteFile(tempPath);
                    lastError = ex;
                    LogHelper.Log($"[Update] Package download via {endpoint.SourceName} failed: {ex.Message}");
                }
            }

            throw new InvalidOperationException($"所有镜像及 GitHub 直连均下载失败：{lastError?.Message}", lastError);
        }

        private static async Task<HttpResponseMessage> GetAssetAsync(UpdateEndpoint endpoint, CancellationToken ct)
        {
            var uri = endpoint.Uri;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                    return response;
                using (response)
                {
                    var location = response.Headers.Location;
                    if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) ||
                        location?.IsAbsoluteUri != true ||
                        location.Scheme != Uri.UriSchemeHttps ||
                        !location.IsDefaultPort ||
                        !string.IsNullOrEmpty(location.UserInfo))
                    {
                        throw new HttpRequestException($"下载失败 ({(int)response.StatusCode})。", null, response.StatusCode);
                    }

                    if (!endpoint.IsMirror && location.Host is not (
                            "github.com" or
                            "release-assets.githubusercontent.com" or
                            "objects.githubusercontent.com" or
                            "github-releases.githubusercontent.com"))
                    {
                        throw new HttpRequestException("GitHub 直连重定向目标不受信任。", null, response.StatusCode);
                    }

                    uri = location;
                }
            }
            throw new HttpRequestException("更新下载重定向次数过多。");
        }

        private static async Task<long> CopyBoundedAsync(Stream source, Stream destination, long limit, CancellationToken ct)
        {
            var buffer = new byte[81920];
            long total = 0;
            int count;
            while ((count = await source.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
            {
                if (count > limit - total)
                    throw new InvalidDataException("更新响应超过允许的大小。");
                await destination.WriteAsync(buffer.AsMemory(0, count), ct).ConfigureAwait(false);
                total += count;
            }
            return total;
        }

        internal static byte[] ParseChecksum(string text, string fileName)
        {
            var match = Regex.Match(text.Trim(), @"\A([a-fA-F0-9]{64})[ \t]+\*?([^\r\n]+)\z");
            if (!match.Success || !string.Equals(match.Groups[2].Value, fileName, StringComparison.Ordinal))
                throw new InvalidDataException("更新包的 SHA-256 文件格式无效。");
            return Convert.FromHexString(match.Groups[1].Value);
        }

        private static Version ParseVersion(string value) =>
            value != null && Regex.IsMatch(value, @"\A(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z") &&
            Version.TryParse(value, out var version) ? version : null;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Cinderella");
            return client;
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }

        private void ClearPrepared()
        {
            if (_prepared == null) return;
            TryDeleteStage(_prepared.Directory);
            _prepared = null;
        }

        internal sealed record UpdateEndpoint(Uri Uri, string SourceName, bool IsMirror);
        private sealed record Release(AppUpdateInfo Info, string PackageName, Uri PackageUrl, Uri ChecksumUrl, byte[] ManifestSha256);
        private sealed record PreparedUpdate(string Id, string Directory, byte[] Hash, AppUpdateInfo Info);
    }
}

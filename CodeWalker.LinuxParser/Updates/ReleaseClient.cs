using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NuGet.Versioning;

namespace CodeWalkerLinuxParser.Updates;

internal sealed record ReleaseAsset(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("digest")] string? Digest,
    [property: JsonPropertyName("browser_download_url")] string DownloadUrl);

internal sealed record Release(
    [property: JsonPropertyName("tag_name")] string TagName,
    [property: JsonPropertyName("draft")] bool Draft,
    [property: JsonPropertyName("prerelease")] bool Prerelease,
    [property: JsonPropertyName("assets")] ReleaseAsset[] Assets)
{
    [JsonIgnore]
    public SemanticVersion? Version => SemanticVersion.TryParse(TagName.TrimStart('v'), out var version) ? version : null;
}

/// <summary>Finds and downloads the releases on GitHub.</summary>
internal sealed class ReleaseClient(HttpClient http)
{
    private const string ReleasesUrl = "https://api.github.com/repos/niekschoemaker/CodeWalker/releases?per_page=30";

    /// <summary>The version of this program. Development builds are 0.0.0-dev, see the .csproj.</summary>
    public static SemanticVersion CurrentVersion { get; } = SemanticVersion.Parse(
        typeof(ReleaseClient).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);

    public static bool IsDevelopmentBuild => CurrentVersion is { Major: 0, Minor: 0, Patch: 0 };

    /// <summary>The standalone download for this system, as release.yml names it.</summary>
    public static string AssetName =>
        $"cwparser-{(OperatingSystem.IsWindows() ? "win" : "linux")}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}{(OperatingSystem.IsWindows() ? ".exe" : "")}";

    public static HttpClient CreateHttpClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("cwparser", CurrentVersion.ToNormalizedString()));
        return http;
    }

    /// <summary>The newest release. Pre-releases only count for someone who already has one.</summary>
    public async Task<Release?> GetLatestAsync(SemanticVersion current, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(ReleasesUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var releases = await JsonSerializer.DeserializeAsync<Release[]>(stream, cancellationToken: cancellationToken) ?? [];
        return releases
            .Where(r => !r.Draft && r.Version != null && (current.IsPrerelease || !(r.Prerelease || r.Version.IsPrerelease)))
            .MaxBy(r => r.Version);
    }

    /// <summary>Downloads to <paramref name="path"/>, and throws when the checksum doesn't match GitHub's.</summary>
    public async Task DownloadAsync(ReleaseAsset asset, string path, Action<double>? progress, CancellationToken cancellationToken)
    {
        if (asset.Digest?.StartsWith("sha256:", StringComparison.Ordinal) != true)
        {
            throw new InvalidDataException($"GitHub has no checksum for {asset.Name}.");
        }

        using var response = await http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var size = response.Content.Headers.ContentLength;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        {
            var buffer = new byte[81920];
            long done = 0;
            for (int read; (read = await source.ReadAsync(buffer, cancellationToken)) > 0;)
            {
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                done += read;
                if (size > 0) progress?.Invoke((double)done / size.Value);
            }
        }

        var actual = Convert.ToHexString(hash.GetHashAndReset());
        if (!actual.Equals(asset.Digest["sha256:".Length..], StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"The checksum of {asset.Name} is wrong, so the download is damaged. Try again.");
        }
    }
}

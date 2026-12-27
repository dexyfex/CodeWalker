using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using CodeWalkerLinuxParser.Updates;
using NuGet.Versioning;

namespace CodeWalker.Core.Tests;

public sealed class LinuxParserUpdateTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("LinuxParserUpdateTests").FullName;
    private readonly FakeGitHub gitHub = new();

    public void Dispose() => Directory.Delete(folder, true);

    [Theory]
    [InlineData("1.0.0", "1.1.0")]
    [InlineData("1.1.0", "1.1.0")]
    [InlineData("1.0.0-beta.1", "1.2.0-beta.10")] // someone on a pre-release gets those too
    public async Task Finds_the_newest_release(string current, string expected)
    {
        gitHub.AddRelease("v1.2.0-beta.2", prerelease: true);
        gitHub.AddRelease("v1.2.0-beta.10", prerelease: true);
        gitHub.AddRelease("v1.1.0");
        gitHub.AddRelease("v1.0.0");
        gitHub.AddRelease("not-a-version");

        var latest = await gitHub.Client.GetLatestAsync(SemanticVersion.Parse(current), TestContext.Current.CancellationToken);

        Assert.Equal(expected, latest?.Version?.ToString());
    }

    [Fact]
    public async Task Download_is_checked_against_the_checksum()
    {
        var content = "new version"u8.ToArray();
        gitHub.Download = content;
        var good = new ReleaseAsset("x", "sha256:" + Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(), "https://example.com/x");
        var token = TestContext.Current.CancellationToken;

        await gitHub.Client.DownloadAsync(good, Path.Combine(folder, "good"), null, token);
        Assert.Equal(content, File.ReadAllBytes(Path.Combine(folder, "good")));

        gitHub.Download = "something else"u8.ToArray();
        await Assert.ThrowsAsync<InvalidDataException>(() => gitHub.Client.DownloadAsync(good, Path.Combine(folder, "bad"), null, token));
        await Assert.ThrowsAsync<InvalidDataException>(() => gitHub.Client.DownloadAsync(good with { Digest = null }, Path.Combine(folder, "none"), null, token));
    }

    [Fact]
    public void Replace_puts_the_new_file_in_place()
    {
        var program = Path.Combine(folder, "cwparser");
        File.WriteAllText(program, "old");
        File.WriteAllText(program + ".new", "new");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Standalone.Replace(program, program + ".new");
        Standalone.DeleteOldFile(program);

        Assert.Equal("new", File.ReadAllText(program));
        Assert.Equal([program], Directory.GetFiles(folder));
        if (!OperatingSystem.IsWindows()) Assert.True(File.GetUnixFileMode(program).HasFlag(UnixFileMode.UserExecute));
    }

    [Fact]
    public async Task Notice_checks_once_a_day_and_shows_the_result_next_time()
    {
        gitHub.AddRelease("v1.1.0");
        var notice = CreateNotice();
        Assert.Null(notice.GetMessage(notice.ReadCache()));

        Assert.Equal(3, await notice.RunAsync(() => Task.FromResult(3)));
        Assert.Contains("1.1.0 is available", notice.GetMessage(notice.ReadCache()));

        await notice.RunAsync(() => Task.FromResult(0));
        Assert.Equal(1, gitHub.Requests);
    }

    [Fact]
    public async Task Notice_does_not_hold_up_a_command_when_GitHub_is_slow_or_down()
    {
        gitHub.Delay = TimeSpan.FromSeconds(30);
        var start = TimeProvider.System.GetTimestamp();
        Assert.Equal(0, await CreateNotice().RunAsync(() => Task.FromResult(0)));
        Assert.InRange(TimeProvider.System.GetElapsedTime(start), TimeSpan.Zero, TimeSpan.FromSeconds(5));

        // That was today's attempt.
        await CreateNotice().RunAsync(() => Task.FromResult(0));
        Assert.Equal(1, gitHub.Requests);
    }

    private UpdateNotice CreateNotice() =>
        new(Path.Combine(folder, "cache", "update.json"), gitHub.Client, SemanticVersion.Parse("1.0.0"), TimeProvider.System);

    private sealed class FakeGitHub : HttpMessageHandler
    {
        private readonly List<Release> releases = [];

        public FakeGitHub() => Client = new ReleaseClient(new HttpClient(this));

        public ReleaseClient Client { get; }
        public byte[] Download { get; set; } = [];
        public TimeSpan Delay { get; set; }
        public int Requests { get; private set; }

        public void AddRelease(string tag, bool prerelease = false) => releases.Add(new Release(tag, false, prerelease, []));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            await Task.Delay(Delay, cancellationToken);
            var content = request.RequestUri!.Host == "api.github.com" ? JsonSerializer.SerializeToUtf8Bytes(releases) : Download;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
        }
    }
}

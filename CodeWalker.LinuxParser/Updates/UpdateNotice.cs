using System.Text.Json;
using NuGet.Versioning;

namespace CodeWalkerLinuxParser.Updates;

/// <summary>
/// Tells about a new version at startup. That comes from the result of an earlier check, so it never waits for the
/// network. Once a day the check itself runs alongside the command.
/// </summary>
internal sealed class UpdateNotice(string cacheFile, ReleaseClient client, SemanticVersion current, TimeProvider time)
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    /// <summary>How much longer a command can take, once a day, when it's done before the check is.</summary>
    private static readonly TimeSpan MaxWait = TimeSpan.FromMilliseconds(500);

    internal sealed record Cache(DateTimeOffset CheckedAt, string? Latest);

    /// <summary>Null when there should be no notice: for scripts, CI and development builds.</summary>
    public static UpdateNotice? Create(string[] args)
    {
        if (ReleaseClient.IsDevelopmentBuild || args is ["update", ..]) return null;
        if (Console.IsOutputRedirected || Console.IsErrorRedirected) return null;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))) return null;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CWPARSER_NO_UPDATE_CHECK"))) return null;

        var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrEmpty(folder)) return null;
        return new UpdateNotice(Path.Combine(folder, "CodeWalker", "cwparser-update.json"),
            new ReleaseClient(ReleaseClient.CreateHttpClient()), ReleaseClient.CurrentVersion, TimeProvider.System);
    }

    /// <summary>Runs the command, with the notice before it and the check, if it's time for one, next to it.</summary>
    public async Task<int> RunAsync(Func<Task<int>> command)
    {
        var cache = ReadCache();
        if (GetMessage(cache) is { } message)
        {
            Console.Error.WriteLine(message);
            Console.Error.WriteLine();
        }

        if (cache != null && (time.GetUtcNow() - cache.CheckedAt).Duration() < CheckInterval) return await command();

        using var cancellation = new CancellationTokenSource();
        var check = Task.Run(() => CheckAsync(cache, cancellation.Token));
        try
        {
            return await command();
        }
        finally
        {
            await Task.WhenAny(check, Task.Delay(MaxWait));
            cancellation.Cancel();
        }
    }

    internal string? GetMessage(Cache? cache)
    {
        if (!SemanticVersion.TryParse(cache?.Latest ?? "", out var latest) || latest <= current) return null;
        return $"cwparser {latest} is available, you have {current.ToNormalizedString()}. Run: {UpdateCommandText}";
    }

    internal static string UpdateCommandText =>
        Standalone.IsStandalone ? "cwparser update" : Standalone.ToolUpdateCommand(ReleaseClient.CurrentVersion);

    internal async Task CheckAsync(Cache? cache, CancellationToken cancellationToken)
    {
        try
        {
            // Saved up front, so without internet it's also just one attempt a day.
            WriteCache(new Cache(time.GetUtcNow(), cache?.Latest));
            var latest = await client.GetLatestAsync(current, cancellationToken);
            WriteCache(new Cache(time.GetUtcNow(), latest?.Version?.ToNormalizedString()));
        }
        catch (Exception)
        {
            // No internet, a read-only home folder...: never a reason to bother someone who's running another command.
        }
    }

    internal Cache? ReadCache()
    {
        try
        {
            return JsonSerializer.Deserialize<Cache>(File.ReadAllText(cacheFile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private void WriteCache(Cache cache)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
        File.WriteAllText(cacheFile, JsonSerializer.Serialize(cache));
    }
}

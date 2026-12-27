using System.ComponentModel;
using CodeWalkerLinuxParser.Updates;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CodeWalkerLinuxParser.Commands;

[Description("Update cwparser to the newest version")]
internal class UpdateCommand : AsyncCommand<UpdateCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandOption("--check")]
        [Description("Only show whether there's a new version")]
        public bool CheckOnly { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        using var http = ReleaseClient.CreateHttpClient();
        var client = new ReleaseClient(http);
        var current = ReleaseClient.CurrentVersion;

        Release? latest;
        try
        {
            latest = await client.GetLatestAsync(current, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Could not check for updates: {ex.Message}");
            return 1;
        }

        if (latest?.Version == null || latest.Version <= current)
        {
            Console.WriteLine($"cwparser {current.ToNormalizedString()} is the newest version.");
            return 0;
        }

        Console.WriteLine($"cwparser {latest.Version} is available, you have {current.ToNormalizedString()}.");
        if (settings.CheckOnly) return 0;

        if (!Standalone.IsStandalone)
        {
            Console.WriteLine($"This one is installed as a .NET tool. Update it with: {Standalone.ToolUpdateCommand(current)}");
            return 1;
        }

        var asset = latest.Assets.FirstOrDefault(a => a.Name == ReleaseClient.AssetName);
        if (asset == null)
        {
            Console.Error.WriteLine($"That release has no {ReleaseClient.AssetName}.");
            return 1;
        }

        var program = Environment.ProcessPath!;
        // Next to the program, as moving it into place only is one step within the same disk.
        var download = $"{program}.{Environment.ProcessId}.new";
        try
        {
            await AnsiConsole.Progress().StartAsync(async ctx =>
            {
                var task = ctx.AddTask("Downloading", maxValue: 1);
                await client.DownloadAsync(asset, download, value => task.Value = value, cancellationToken);
            });
            Standalone.Replace(program, download);
        }
        catch (UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"No permission to replace {program}. Run this again as an administrator (sudo).");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or InvalidDataException)
        {
            Console.Error.WriteLine($"The update failed: {ex.Message}");
            return 1;
        }
        finally
        {
            File.Delete(download);
        }

        Console.WriteLine($"Updated to {latest.Version}.");
        return 0;
    }
}

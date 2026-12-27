using CodeWalkerLinuxParser;
using CodeWalkerLinuxParser.Commands;
using CodeWalkerLinuxParser.Infrastructure;
using CodeWalkerLinuxParser.Updates;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using Spectre.Console.Cli;

var registrations = new ServiceCollection();
var registrar = new TypeRegistrar(registrations);

var app = new CommandApp(registrar);

app.Configure(config =>
{
    config.SetApplicationName("cwparser");
    config.SetExceptionHandler((ex, _) =>
    {
        AnsiConsole.WriteException(ex);
    });
    config.AddCommand<ExtractFilesCommand>("extract-files");
    config.AddCommand<FixInvalidCommand>("fix-invalid");
    config.AddCommand<CheckBoundsCommand>("check-bounds");
    config.AddCommand<PackFilesCommand>("pack-files");
    config.AddCommand<PolyCountCommand>("poly-count");
    config.AddCommand<ActualPolyCountCommand>("actual-poly-count");
    config.AddCommand<PrintMemoryUsageCommand>("memory-usage");
    config.AddCommand<PrintLodDistancesCommand>("lod-distances");
    config.AddCommand<FindEntityCommand>("find-entity");
    config.AddCommand<UpdateCommand>("update");
});

if (Standalone.IsStandalone && OperatingSystem.IsWindows()) Standalone.DeleteOldFile(Environment.ProcessPath!);

return UpdateNotice.Create(args) is { } notice
    ? await notice.RunAsync(() => app.RunAsync(args))
    : await app.RunAsync(args);

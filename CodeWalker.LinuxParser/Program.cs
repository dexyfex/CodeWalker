using CodeWalkerLinuxParser;
using CodeWalkerLinuxParser.Commands;
using CodeWalkerLinuxParser.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using Spectre.Console.Cli;

var registrations = new ServiceCollection();
var registrar = new TypeRegistrar(registrations);

var app = new CommandApp(registrar);

app.Configure(config =>
{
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
});

return await app.RunAsync(args);

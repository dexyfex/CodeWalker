using Spectre.Console.Cli;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser.Commands;

[Description("Fix invalid assets")]
internal class FixInvalidCommand : AsyncCommand<FixInvalidCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--ybn-only")]
        [DefaultValue(false)]
        public bool YbnOnly { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        await FixInvalid.FixInvalidAssets(settings.Path, settings.YbnOnly);

        return 0;
    }
}

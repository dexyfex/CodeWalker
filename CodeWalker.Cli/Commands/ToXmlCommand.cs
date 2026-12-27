using System.ComponentModel;
using CodeWalker.GameFiles;
using Spectre.Console.Cli;

namespace CodeWalker.Cli.Commands;

[Description("Convert game files (ydr, ydd, yft, ytd, ybn, ymap, ytyp, ycd and more) to XML, with their textures as dds")]
internal class ToXmlCommand : AsyncCommand<ToXmlCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<paths>")]
        [Description("Files to convert, or folders to convert every file in")]
        public string[] Paths { get; set; } = [];

        [CommandOption("-o|--output <FOLDER>")]
        [Description("Folder for the XML files, by default next to each file")]
        public string? Output { get; set; }

        [CommandOption("--overwrite")]
        [Description("Replace XML files that already exist")]
        public bool Overwrite { get; set; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        var inputs = XmlConversion.FindInputs(settings.Paths, XmlConversion.IsGameFile);
        // To show these names instead of their hash, such as in a ytyp next to its models.
        foreach (var input in inputs) JenkIndex.EnsureLower(Path.GetFileNameWithoutExtension(input.Path));

        return XmlConversion.RunAsync(inputs, input => XmlConversion.ToXml(input.Path, XmlConversion.GetOutputFolder(input, settings.Output), settings.Overwrite), cancellationToken);
    }
}

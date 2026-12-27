using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CodeWalker.Cli.Commands;

[Description("Convert XML files, such as model.yft.xml, back to game files")]
internal class FromXmlCommand : AsyncCommand<FromXmlCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "<paths>")]
        [Description("XML files to convert, or folders to convert every XML of a game file in")]
        public string[] Paths { get; set; } = [];

        [CommandOption("-o|--output <FOLDER>")]
        [Description("Folder for the game files, by default next to each XML file")]
        public string? Output { get; set; }

        [CommandOption("--original <PATH>")]
        [Description("The model the XML was made from, or a folder with those models. Some models have bone matrices that aren't in the XML, those are copied from here. By default the model next to the XML, or the one that gets replaced")]
        public string? Original { get; set; }

        [CommandOption("--overwrite")]
        [Description("Replace game files that already exist")]
        public bool Overwrite { get; set; }

        public override ValidationResult Validate()
            => Original != null && !File.Exists(Original) && !Directory.Exists(Original)
                ? ValidationResult.Error($"The original doesn't exist: {Original}")
                : ValidationResult.Success();
    }

    public override Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        var inputs = XmlConversion.FindInputs(settings.Paths, XmlConversion.IsConvertedXml);
        if (inputs.Count > 1 && File.Exists(settings.Original))
        {
            Console.Error.WriteLine("--original has to be a folder when converting more than one file.");
            return Task.FromResult(1);
        }

        return XmlConversion.RunAsync(inputs, input =>
        {
            var (path, note) = XmlConversion.FromXml(input.Path, XmlConversion.GetOutputFolder(input, settings.Output), GetOriginal(input, settings.Original), settings.Overwrite);
            return note == null ? path : $"{path} ({note})";
        }, cancellationToken);
    }

    private static string? GetOriginal(XmlConversion.Input input, string? original)
    {
        if (!Directory.Exists(original)) return original;
        var path = Path.Combine(original, input.Folder, XmlConversion.GetGameFileName(input.Path));
        return File.Exists(path) ? path : null;
    }
}

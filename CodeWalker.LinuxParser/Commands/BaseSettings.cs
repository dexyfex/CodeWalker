using Spectre.Console.Cli;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser.Commands;

internal class BaseSettings : CommandSettings
{
    [CommandOption("--path")]
    [Description("The path to a folder to search for files, defaults to current directory")]
    public string Path { get; set; } = Directory.GetCurrentDirectory();

    [CommandOption("--search-pattern")]
    [Description("Search pattern to use for file name (ie. feet would extract all files with feet in the name)")]
    public string? SearchPattern { get; set; }

    [CommandOption("--resources-path")]
    [Description("Folder with the ydr's used to show names instead of hashes (lod-distances, find-entity and actual-poly-count)")]
    [DefaultValue("/home/devserver/server-data/resources/")]
    public string ResourcesPath { get; set; } = "/home/devserver/server-data/resources/";
}
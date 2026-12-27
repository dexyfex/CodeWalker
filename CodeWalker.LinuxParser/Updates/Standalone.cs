using System.Diagnostics.CodeAnalysis;
using NuGet.Versioning;

namespace CodeWalkerLinuxParser.Updates;

/// <summary>The single-file download from the GitHub releases, as opposed to the .NET tool.</summary>
internal static class Standalone
{
    // Assemblies inside a single-file program have no location.
    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "The empty location is what this checks for.")]
    public static bool IsStandalone => string.IsNullOrEmpty(typeof(Standalone).Assembly.Location);

    public static string ToolUpdateCommand(SemanticVersion current) =>
        "dotnet tool update -g Tedeapolis.CodeWalker.LinuxParser" + (current.IsPrerelease ? " --prerelease" : "");

    /// <summary>Puts <paramref name="newFile"/>, from the same folder, in the place of the running program.</summary>
    public static void Replace(string program, string newFile)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(newFile, File.GetUnixFileMode(program));
            File.Move(newFile, program, overwrite: true);
            return;
        }

        // Windows doesn't allow replacing a running program, but does allow renaming it.
        var old = OldFile(program);
        File.Move(program, old, overwrite: true);
        try
        {
            File.Move(newFile, program);
        }
        catch
        {
            File.Move(old, program);
            throw;
        }
    }

    /// <summary>Deletes what <see cref="Replace"/> had to leave behind on Windows.</summary>
    public static void DeleteOldFile(string program)
    {
        try
        {
            File.Delete(OldFile(program));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // still running; next time
        }
    }

    private static string OldFile(string program) => program + ".old";
}

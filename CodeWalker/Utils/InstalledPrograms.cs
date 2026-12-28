#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Velopack.Locators;
using Velopack.Windows;

namespace CodeWalker.Utils;

/// <summary>
/// The programs next to CodeWalker.exe that the Setup.exe makes shortcuts for. Velopack only knows about the main
/// program, so it creates just the shortcuts of CodeWalker.exe itself. It does remove all of them when uninstalling.
/// </summary>
internal static class InstalledPrograms
{
    private const string OpenArgument = "--open";

    private static readonly (string Name, bool OnDesktop)[] programs =
    [
        ("CodeWalker RPF Explorer", true),
        ("CodeWalker Ped Viewer", false),
        ("CodeWalker Vehicle Viewer", false),
        ("CodeWalker Mod Manager", false),
        ("CodeWalker Gen9 Converter", false),
    ];

    /// <summary>
    /// Creates the shortcuts that this installation didn't have yet, and repairs the existing ones.
    /// Has to run after every install and update.
    /// </summary>
    public static void UpdateShortcuts()
    {
        try
        {
            var locator = VelopackLocator.Current;
            if (locator is not { RootAppDir: { } rootDir, AppContentDir: { } programDir }) return;

            var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var taskbar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

            RepairShortcuts(programDir, [startMenu, desktop, taskbar]);

            // Remembers what was created before, to not bring back shortcuts that the user deleted. It's in the
            // folder that updates leave alone, and that uninstalling removes.
            var createdFile = Path.Combine(rootDir, "shortcuts.txt");
            var created = File.Exists(createdFile) ? File.ReadAllLines(createdFile) : [];
            foreach (var (name, onDesktop) in programs)
            {
                var target = Path.Combine(programDir, name + ".exe");
                if (created.Contains(name) || !File.Exists(target)) continue;

                CreateShortcut(Path.Combine(startMenu, name + ".lnk"), target);
                if (onDesktop) CreateShortcut(Path.Combine(desktop, name + ".lnk"), target);
                File.AppendAllLines(createdFile, [name]);
            }
        }
        catch (Exception ex)
        {
            Trace.TraceError("Updating the shortcuts failed: " + ex);
        }
    }

    /// <summary>
    /// Every update gives all shortcuts the icon and the taskbar identity (AppUserModelID) of CodeWalker.exe.
    /// Saving them anew without either makes Windows use those of the program itself again.
    /// </summary>
    private static void RepairShortcuts(string programDir, IEnumerable<string> folders)
    {
        foreach (var file in folders.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, "CodeWalker*.lnk")).ToArray())
        {
            try
            {
                using var old = new ShellLink(file);
                var target = programs.Select(p => Path.Combine(programDir, p.Name + ".exe"))
                    .FirstOrDefault(path => path.Equals(old.Target, StringComparison.OrdinalIgnoreCase));
                if (target != null) CreateShortcut(file, target, old);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"Repairing the shortcut {file} failed: {ex}");
            }
        }
    }

    private static void CreateShortcut(string file, string target, ShellLink? old = null)
    {
        using var link = new ShellLink
        {
            Target = target,
            WorkingDirectory = Path.GetDirectoryName(target),
            IconPath = target,
            IconIndex = 0,
        };
        if (old != null)
        {
            link.Arguments = old.Arguments;
            link.Description = old.Description;
            link.DisplayMode = old.DisplayMode;
            link.HotKey = old.HotKey;
        }
        link.Save(file);
    }

    /// <summary>
    /// The arguments to restart with after an update. That always starts CodeWalker.exe, which then has to open
    /// the program that was updated from (<see cref="TryOpen"/>).
    /// </summary>
    public static string[] GetRestartArguments(string[] args)
    {
        var name = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
        return programs.Any(p => p.Name == name) ? [OpenArgument, name!] : args;
    }

    /// <summary>Opens the program that <see cref="GetRestartArguments"/> asked for, if any.</summary>
    public static bool TryOpen(string[] args)
    {
        if (args is not [OpenArgument, var name] || !programs.Any(p => p.Name == name)) return false;

        var path = Path.Combine(AppContext.BaseDirectory, name + ".exe");
        if (!File.Exists(path)) return false;
        Process.Start(new ProcessStartInfo(path) { WorkingDirectory = AppContext.BaseDirectory })?.Dispose();
        return true;
    }
}

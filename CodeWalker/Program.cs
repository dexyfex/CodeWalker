#define TRACE

using CodeWalker.Properties;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Shell;

[module: SkipLocalsInit]

namespace CodeWalker;

public enum ApplicationMode
{
    CodeWalker,
    Menu,
    Explorer,
    Project,
    Vehicles,
    Peds,
    Default = CodeWalker,
}

internal static class Program
{
    /// <summary>
    /// The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        StartupTrace.Mark("Main");
        var mode = ApplicationMode.Default;
        if (args.Length > 0)
        {
            foreach (var arg in args)
            {
                if (arg.Equals("menu", StringComparison.InvariantCultureIgnoreCase))
                {
                    mode = ApplicationMode.Menu;
                }
                else if (arg.Equals("explorer", StringComparison.InvariantCultureIgnoreCase))
                {
                    mode = ApplicationMode.Explorer;
                }
                else if (arg.Equals("project", StringComparison.InvariantCultureIgnoreCase))
                {
                    mode =  ApplicationMode.Project;
                }
                else if (arg.Equals("vehicles", StringComparison.InvariantCultureIgnoreCase))
                {
                    mode =  ApplicationMode.Vehicles;
                }
                else if (arg.Equals("peds", StringComparison.InvariantCultureIgnoreCase))
                {
                    mode = ApplicationMode.Peds;
                }
            }
        }

        using (StartupTrace.Phase("Program: EnsureJumpList")) EnsureJumpList();

        //Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);


        // Always check the GTA folder first thing
        bool gtaFolderOk;
        using (StartupTrace.Phase("Program: GTAFolder.UpdateGTAFolder")) gtaFolderOk = GTAFolder.UpdateGTAFolder(Properties.Settings.Default.RememberGTAFolder);
        if (!gtaFolderOk)
        {
            MessageBox.Show("Could not load CodeWalker because no valid GTA 5 folder was selected. CodeWalker will now exit.", "GTA 5 Folder Not Found", MessageBoxButtons.OK, MessageBoxIcon.Stop);
            return;
        }
#if !DEBUG
        try
        {
#endif
            switch (mode)
            {
                case ApplicationMode.Menu:
                    Application.Run(new MenuForm());
                    break;
                case ApplicationMode.Explorer:
                    Application.Run(new ExploreForm());
                    break;
                case ApplicationMode.Project:
                    Application.Run(new Project.ProjectForm());
                    break;
                case ApplicationMode.Vehicles:
                    Application.Run(new VehicleForm());
                    break;
                case ApplicationMode.Peds:
                    Application.Run(new PedsForm());
                    break;
                default:
                    Application.Run(new WorldForm());
                    break;
            }
#if !DEBUG
        }
        catch (Exception ex)
        {
            MessageBox.Show("An unexpected error was encountered!\n" + ex.ToString());
            //this can happen if folder wasn't chosen, or in some other catastrophic error. meh.
        }
#endif
    }


    static void EnsureJumpList()
    {
        if (Settings.Default.JumpListInitialised)
            return;

        try
        {
            var cwdir = AppContext.BaseDirectory;
            var cwpath = Path.Combine(cwdir, "CodeWalker.exe");

            var jtWorld = new JumpTask();
            jtWorld.ApplicationPath = cwpath;
            jtWorld.IconResourcePath = cwpath;
            jtWorld.WorkingDirectory = cwdir;
            jtWorld.Arguments = "";
            jtWorld.Title = "World View";
            jtWorld.Description = "Display the GTAV World";
            jtWorld.CustomCategory = "Launch Options";

            var jtExplorer = new JumpTask();
            jtExplorer.ApplicationPath = cwpath;
            jtExplorer.IconResourcePath = Path.Combine(cwdir, "CodeWalker RPF Explorer.exe");
            jtExplorer.WorkingDirectory = cwdir;
            jtExplorer.Arguments = "explorer";
            jtExplorer.Title = "RPF Explorer";
            jtExplorer.Description = "Open RPF Explorer";
            jtExplorer.CustomCategory = "Launch Options";

            var jtVehicles = new JumpTask();
            jtVehicles.ApplicationPath = cwpath;
            jtVehicles.IconResourcePath = Path.Combine(cwdir, "CodeWalker Vehicle Viewer.exe");
            jtVehicles.WorkingDirectory = cwdir;
            jtVehicles.Arguments = "vehicles";
            jtVehicles.Title = "Vehicle Viewer";
            jtVehicles.Description = "Open Vehicle Viewer";
            jtVehicles.CustomCategory = "Launch Options";

            var jtPeds = new JumpTask();
            jtPeds.ApplicationPath = cwpath;
            jtPeds.IconResourcePath = Path.Combine(cwdir, "CodeWalker Ped Viewer.exe");
            jtPeds.WorkingDirectory = cwdir;
            jtPeds.Arguments = "peds";
            jtPeds.Title = "Ped Viewer";
            jtPeds.Description = "Open Ped Viewer";
            jtPeds.CustomCategory = "Launch Options";

            var jumpList = new JumpList();

            jumpList.JumpItems.Add(jtWorld);
            jumpList.JumpItems.Add(jtExplorer);
            jumpList.JumpItems.Add(jtVehicles);
            jumpList.JumpItems.Add(jtPeds);

            jumpList.Apply();
        }
        catch (Exception ex)
        {
            Trace.TraceError(ex.ToString());
        }

        Settings.Default.Upgrade();
        Settings.Default.JumpListInitialised = true;
        Settings.Default.Save();
    }
}
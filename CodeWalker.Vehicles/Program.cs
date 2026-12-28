using System;
using System.Windows.Forms;
using CodeWalker.Utils;

namespace CodeWalker.Vehicles;

internal static class Program
{
    /// <summary>
    /// The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        //Process.Start("CodeWalker.exe", "vehicles");

        // Before SetColorMode: that can create a window when another .NET program is open, and this then throws.
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        var form = new VehicleForm();
        UpdateChecker.CheckWhenShown(form);
        Application.Run(form);

        GTAFolder.UpdateSettings();
        UpdateChecker.ApplyPendingUpdate([]);
    }
}
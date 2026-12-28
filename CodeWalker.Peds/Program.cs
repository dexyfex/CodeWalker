using System;
using System.Windows.Forms;
using CodeWalker.Utils;

namespace CodeWalker.Peds;

internal static class Program
{
    /// <summary>
    /// The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        //Process.Start("CodeWalker.exe", "peds");

        // Before SetColorMode: that can create a window when another .NET program is open, and this then throws.
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        var form = new PedsForm();
        UpdateChecker.CheckWhenShown(form);
        Application.Run(form);

        GTAFolder.UpdateSettings();
        UpdateChecker.ApplyPendingUpdate([]);
    }
}
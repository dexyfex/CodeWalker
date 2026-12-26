using System;
using System.Windows.Forms;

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

        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PedsForm());

        GTAFolder.UpdateSettings();
    }
}
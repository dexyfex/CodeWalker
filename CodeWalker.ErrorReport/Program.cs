using System;
using System.Windows.Forms;

namespace CodeWalker.ErrorReport;

internal static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        //Application.SetHighDpiMode(HighDpiMode.SystemAware);
        // Before SetColorMode: that can create a window when another .NET program is open, and this then throws.
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        Application.Run(new ReportForm());
    }
}
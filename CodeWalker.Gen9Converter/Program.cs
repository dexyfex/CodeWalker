using System;
using System.Windows.Forms;
using CodeWalker.Tools;

namespace CodeWalker.Gen9Converter;

internal static class Program
{
    /// <summary>
    /// The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Before SetColorMode: that can create a window when another .NET program is open, and this then throws.
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        Application.Run(new ConvertAssetsForm());
    }
}
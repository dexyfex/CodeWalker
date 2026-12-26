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
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ConvertAssetsForm());
    }
}
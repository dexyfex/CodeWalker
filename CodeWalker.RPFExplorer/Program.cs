using CodeWalker.GameFiles;
using CodeWalker.Properties;
using CodeWalker.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.RPFExplorer
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            //Process.Start("CodeWalker.exe", "explorer");

            // logging (CodeWalker.log and View > Console) is set up by CodeWalker's module initializer

            // Before SetColorMode: that can create a window when another .NET program is open, and this then throws.
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetColorMode(SystemColorMode.System);
            Application.EnableVisualStyles();
            var form = new ExploreForm();
            UpdateChecker.CheckWhenShown(form);
            Application.Run(form);

            GTAFolder.UpdateSettings();
            UpdateChecker.ApplyPendingUpdate([]);
        }
    }
}

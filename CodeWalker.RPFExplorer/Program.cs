using CodeWalker.GameFiles;
using CodeWalker.Properties;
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

            var listener = new TextWriterTraceListener(Path.Combine(AppContext.BaseDirectory, "CodeWalker.log"));
            listener.TraceOutputOptions |= TraceOptions.DateTime;
            System.Diagnostics.Trace.Listeners.Add(listener);

            Application.SetColorMode(SystemColorMode.System);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ExploreForm());

            GTAFolder.UpdateSettings();
        }
    }
}

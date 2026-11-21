using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.IO;

namespace CodeWalker.Rendering.Utils
{
    internal class Logging
    {
        [ModuleInitializer]
        public static void InitLogger()
        {
            var logFile = Path.Combine(AppContext.BaseDirectory, "CodeWalker.log");
            // Create StreamWriter manually to override the file
            var listener = new TextWriterTraceListener(new StreamWriter(logFile));
            listener.TraceOutputOptions |= TraceOptions.DateTime;
            System.Diagnostics.Trace.Listeners.Add(listener);
            Trace.AutoFlush = true;

            Trace.TraceInformation("Starting CodeWalker");
            Trace.Flush();
        }
    }
}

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
            // CodeWalker.log and the console are both written by LogConsole's logging thread,
            // so Trace calls only queue their message instead of writing and flushing the file themselves
            CodeWalker.Utils.LogConsole.Install();
            Trace.TraceInformation("Starting CodeWalker");
        }
    }
}

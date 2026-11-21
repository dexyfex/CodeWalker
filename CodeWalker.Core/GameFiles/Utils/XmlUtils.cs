using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker.Core.GameFiles.Utils
{
    public static class XmlUtils
    {
        [ThreadStatic]
        private static NameTable _nameTable;

        public static NameTable NameTable => _nameTable ??= new NameTable();
    }
}

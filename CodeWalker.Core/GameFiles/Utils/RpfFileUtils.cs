using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.Core.GameFiles.Utils
{
    public static class RpfFileUtils
    {
        public static bool NameEndsWith(this RpfFile file, string value)
        {
            return file.Name.EndsWith(value, StringComparison.OrdinalIgnoreCase);
        }

        public static bool NameStartsWith(this RpfFile file, string value)
        {
            return file.Name.StartsWith(value, StringComparison.OrdinalIgnoreCase);
        }

        public static bool NameEquals(this RpfFile file, string value)
        {
            return file.Name.Equals(value, StringComparison.OrdinalIgnoreCase);
        }

        public static bool NameEndsWith(this RpfEntry file, string value)
        {
            return file.Name.EndsWith(value, StringComparison.OrdinalIgnoreCase);
        }

        public static bool NameStartsWith(this RpfEntry file, string value)
        {
            return file.Name.StartsWith(value, StringComparison.OrdinalIgnoreCase);
        }

        public static bool NameEquals(this RpfEntry file, string value)
        {
            return file.Name.Equals(value, StringComparison.OrdinalIgnoreCase);
        }
    }
}

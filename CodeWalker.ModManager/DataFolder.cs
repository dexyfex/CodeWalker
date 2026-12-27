using System;
using System.IO;

namespace CodeWalker.ModManager
{
    /// <summary>
    /// Where the Mod Manager keeps its settings and installed mods. That's next to the exe, except when CodeWalker
    /// was installed with the Setup.exe: updates replace that whole folder, so then it's in %LocalAppData%\CodeWalker,
    /// next to the settings of the other CodeWalker programs.
    /// </summary>
    public static class DataFolder
    {
        public static string Path { get; } = GetPath();

        private static string GetPath()
        {
            var exeFolder = AppContext.BaseDirectory;
            // Velopack adds this file to the packages it builds, so it's not in the zip or a development build.
            if (!File.Exists(System.IO.Path.Combine(exeFolder, "sq.version"))) return exeFolder;

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(localAppData, "CodeWalker", "ModManager");
        }

        /// <summary>Copies a file that ships next to the exe to the data folder, if it isn't there yet.</summary>
        public static void EnsureFile(string fileName)
        {
            var target = System.IO.Path.Combine(Path, fileName);
            var source = System.IO.Path.Combine(AppContext.BaseDirectory, fileName);
            if (File.Exists(target) || !File.Exists(source)) return;

            Directory.CreateDirectory(Path);
            File.Copy(source, target);
        }
    }
}

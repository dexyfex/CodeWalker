


using CodeWalker.Properties;
using System;

namespace CodeWalker.GameFiles
{

    public static class GameFileCacheFactory
    {

        public static GameFileCache Create(Action<string> updateStatus, Action<string> errorLog)
        {
            var s = Settings.Default;
            return new GameFileCache(s.CacheSize, s.CacheTime, GTAFolder.CurrentGTAFolder, GTAFolder.IsGen9, s.DLC,
                s.EnableMods, s.ExcludeFolders, updateStatus, errorLog);
        }

    }

}
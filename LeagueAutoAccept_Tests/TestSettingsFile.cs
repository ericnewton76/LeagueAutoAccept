using System;
using System.IO;
using System.Runtime.CompilerServices;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;

namespace LeagueAutoAccept_Tests
{
    internal static class TestSettingsFile
    {
        private static readonly string Folder = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "LeagueAutoAccept_Tests." + Guid.NewGuid().ToString("N"));

        public static readonly string Path = System.IO.Path.Combine(Folder, "LeagueAutoAccept.settings.json");

        /// <summary>Runs before any test, so that none can ever touch the real settings files.</summary>
        [ModuleInitializer]
        internal static void Redirect()
        {
            Directory.CreateDirectory(Folder);
            SettingsJsonFile.folder = Folder;
            SettingsJsonFile.branch = null;
            SettingsStore.saveDelayMilliseconds = 0;
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(Folder, recursive: true);
        }
    }
}

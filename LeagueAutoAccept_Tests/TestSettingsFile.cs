using System;
using System.IO;
using System.Runtime.CompilerServices;
using LeagueAutoAccept;

namespace LeagueAutoAccept_Tests
{
    internal static class TestSettingsFile
    {
        public static readonly string Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "LeagueAutoAccept_Tests." + Guid.NewGuid().ToString("N") + ".txt");

        /// <summary>Runs before any test, so that none can ever touch the real settings file.</summary>
        [ModuleInitializer]
        internal static void Redirect()
        {
            Settings.configPath = Path;
            AppDomain.CurrentDomain.ProcessExit += (_, _) => File.Delete(Path);
        }
    }
}

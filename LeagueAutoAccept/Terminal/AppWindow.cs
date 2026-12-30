using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>Starts the app again in a window of its own, with the size that the app needs.</summary>
    internal static class AppWindow
    {
        /// <summary>Tells the app that it's already in its own window.</summary>
        internal const string InWindowArgument = "--in-window";

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        public static bool IsOwnWindow(string[] args)
        {
            return args.Contains(InWindowArgument);
        }

        /// <summary>Opens the app in Windows Terminal, or in the classic console if that isn't installed.</summary>
        /// <returns>False if neither could be started, so the app has to run where it is.</returns>
        public static bool TryOpen(string exePath, string title, int width, int height)
        {
            return TryStart("wt.exe", WindowsTerminalArguments(exePath, title, width, height))
                || TryStart("conhost.exe", ConhostArguments(exePath));
        }

        /// <remarks>
        /// The size has to be passed here, because an app can't resize Windows Terminal from the inside.
        /// Ref: https://github.com/microsoft/terminal/issues/5094
        /// </remarks>
        internal static string[] WindowsTerminalArguments(string exePath, string title, int width, int height)
        {
            // Windows Terminal reads ; as the start of its next command, even inside quotes
            return new[]
            {
                "-w", "new", "--size", $"{width},{height}",
                "new-tab", "--title", title.Replace(";", "\\;"),
                exePath.Replace(";", "\\;"), InWindowArgument,
            };
        }

        internal static string[] ConhostArguments(string exePath)
        {
            return new[] { exePath, InWindowArgument };
        }

        private static bool TryStart(string fileName, IEnumerable<string> arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo(fileName, arguments) { WorkingDirectory = Directory.GetCurrentDirectory() };
                using Process process = Process.Start(startInfo);
                return true;
            }
            catch (Win32Exception ex)
            {
                Log.Warn(ex, "Failed to open the app with {0}.", fileName);
                return false;
            }
        }
    }
}

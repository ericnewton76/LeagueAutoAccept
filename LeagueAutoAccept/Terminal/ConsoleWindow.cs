using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>The console window settings that Spectre.Console doesn't cover.</summary>
    internal static class ConsoleWindow
    {
        private const int StandardInput = -10;
        private const uint EnableLineInput = 0x2;
        // Only allowed together with line input
        private const uint EnableEchoInput = 0x4;

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();
        private static string currentTitle;

        public static void Initialize(string title)
        {
            SetTitle(title);
            Console.OutputEncoding = Encoding.UTF8;
            DisableLineInput();
        }

        /// <summary>
        /// Lets Ctrl+S reach the app. While the console can read whole lines, it takes that key to pause the output.
        /// </summary>
        private static void DisableLineInput()
        {
            if (OperatingSystem.IsWindows() == false)
            {
                return;
            }

            IntPtr input = GetStdHandle(StandardInput);
            if (GetConsoleMode(input, out uint mode) == false
                || SetConsoleMode(input, mode & ~(EnableLineInput | EnableEchoInput)) == false)
            {
                Log.Warn("Failed to turn off line input. Ctrl+S won't work.");
            }
        }

        public static void SetTitle(string title)
        {
            if (title != currentTitle)
            {
                Console.Title = title;
                currentTitle = title;
            }
        }

        public static void TryResize(int width, int height)
        {
            try
            {
#pragma warning disable CA1416 // Validate platform compatibility
                Console.SetWindowSize(width, height);
#pragma warning restore CA1416 // Validate platform compatibility
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentOutOfRangeException || ex is PlatformNotSupportedException)
            {
                // Too big for the display, or a terminal that can't be resized. The UI asks the user instead.
                Log.Warn(ex, "Failed to resize the console to {0}x{1}.", width, height);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int handle);

        [DllImport("kernel32.dll")]
        private static extern bool GetConsoleMode(IntPtr console, out uint mode);

        [DllImport("kernel32.dll")]
        private static extern bool SetConsoleMode(IntPtr console, uint mode);
    }
}

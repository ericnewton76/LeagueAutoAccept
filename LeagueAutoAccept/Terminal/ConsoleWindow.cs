using System;
using System.IO;
using System.Text;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>The console window settings that Spectre.Console doesn't cover.</summary>
    internal static class ConsoleWindow
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();
        private static string currentTitle;

        public static void Initialize(string title)
        {
            SetTitle(title);
            Console.OutputEncoding = Encoding.UTF8;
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
    }
}

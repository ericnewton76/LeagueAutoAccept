using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.IO;
using System.Net;
using System.Threading;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Net.Http.Headers;
using System.Net.Http;
using System.Reflection;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept
{
    class Program
    {
        private const string Title = "League Auto Accept";

        /// <summary>The smallest window that every screen fits in, which is also the size at the start.</summary>
        private static readonly Size MinimumWindowSize = new Size(120, 30);

        private static void Main(string[] args)
        {
            //force culture to be invariant for now.
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

            // The app needs a window of its own, because it depends on the size
            if (Debugger.IsAttached == false && AppWindow.IsOwnWindow(args) == false
                && AppWindow.TryOpen(Environment.ProcessPath, Title, MinimumWindowSize.Width, MinimumWindowSize.Height))
            {
                return;
            }

            ConsoleWindow.Initialize(Title);
            ConsoleWindow.TryResize(MinimumWindowSize.Width, MinimumWindowSize.Height);

            // Before anything is shown, so that the first message is already translated
            Strings.LoadLanguages();

            // Attempt to load existing settings
            Settings.loadSettings();

            var console = new SynchronizedAnsiConsole(AnsiConsole.Create(new AnsiConsoleSettings { Out = new WindowOutput() }));
            var screens = new RootScreens();
            var host = new ScreenHost(screens.Initializing, () => MinimumWindowSize);
            var ui = new UiThread(console, host, isOpen => screens.ClientChanged(host, isOpen));
            AppStatus.Current = ui;
            Thread uiThread = ui.Start();

            Updater.initialize();

            // Start a bunch of task
            new Task(MainLogic.acceptQueue).Start();
            new Task(LCU.CheckIfLeagueClientIsOpenTask).Start();

            // The app runs until the user exits
            uiThread.Join();
        }
    }
}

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
using System.Runtime.InteropServices;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept
{
    class Program
    {
        private static void Main(string[] args)
        {
            //force culture to be invariant for now.
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

            // Double-clicking the app can open the classic console, so move to Windows Terminal if it's there
            if (Debugger.IsAttached == false && AppWindow.IsNeeded(args, AppWindow.IsWindowsTerminal)
                && AppWindow.TryOpen(Environment.ProcessPath, MainScreen.Title, AppWindow.StartSize.Width, AppWindow.StartSize.Height))
            {
                return;
            }

            ConsoleWindow.Initialize(MainScreen.Title);
            // Windows Terminal keeps its size, so the app would only draw in a part of it.
            // If it's too small, the UI asks for a larger window.
            if (AppWindow.IsWindowsTerminal == false)
            {
                ConsoleWindow.TryResize(AppWindow.StartSize.Width, AppWindow.StartSize.Height);
            }

            // Before anything is shown, so that the first message is already translated
            Strings.LoadLanguages();

            // Attempt to load existing settings
            bool isImported = SettingsStore.loadSettings();

            // Closing the window, logging off and Ctrl+C end the app without a ProcessExit event
            AppDomain.CurrentDomain.ProcessExit += (_, _) => SettingsStore.savePending();
            using var closed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => SettingsStore.savePending());
            using var shutdown = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => SettingsStore.savePending());
            using var interrupted = PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => SettingsStore.savePending());

            var console = new SynchronizedAnsiConsole(AnsiConsole.Create(new AnsiConsoleSettings { Out = new WindowOutput() }));
            var transport = new LcuTransport();
            LeagueClients.Current = new LeagueClient(transport);
            var leagueChanged = new PollSignal();
            var mainLogic = new MainLogic(LeagueClients.Current, leagueChanged);

            var screens = new RootScreens(mainLogic);
            var host = new ScreenHost(screens.Initializing, () => AppWindow.MinimumSize);
            var ui = new UiThread(console, host, _ => screens.ClientChanged(host),
                () => ConsoleWindow.SetTitle(MainScreen.WindowTitle(mainLogic.currentPhase, mainLogic.isPaused)));
            mainLogic.PhaseChanged += ui.Redraw;
            mainLogic.NextActionChanged += ui.Redraw;
            SettingsStore.RolesChanged += ui.Redraw;
            Thread uiThread = ui.Start();

            if (isImported)
            {
                // Nothing happens in League before the user has seen that the picks and bans are gone
                ui.ShowMessage(new[] { Strings.Get("settings_imported"), Strings.Get("picks_not_imported") }, MessageBoxButtons.OK);
            }

            Updater.initialize(ui);

            var lifecycle = new ClientLifecycle(transport, new LcuEventListener(leagueChanged.Set), mainLogic, ui);
            var watcher = new LeagueClientWatcher(LeagueProcessLocator.FindProcessId, LeagueProcessLocator.ReadConnection, lifecycle.Opened, lifecycle.StillOpen, lifecycle.Closed);

            // Start a bunch of task
            new Task(mainLogic.acceptQueue).Start();
            new Task(watcher.Run).Start();

            // The app runs until the user exits
            uiThread.Join();
        }
    }
}

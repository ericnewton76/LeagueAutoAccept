using System;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.LCU
{
    /// <summary>What the app does when League opens and closes.</summary>
    internal sealed class ClientLifecycle
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        // Each one can already take a few seconds. League usually needs less than half a minute to start.
        private const int MaximumLoads = 10;

        private readonly LcuTransport transport;
        private readonly LcuEventListener events;
        private readonly MainLogic mainLogic;
        private readonly IAppUi ui;

        // Whether the lists are there, and how often that was tried since League opened
        private bool isLoaded;
        private int loads;

        public ClientLifecycle(LcuTransport transport, LcuEventListener events, MainLogic mainLogic, IAppUi ui)
        {
            this.transport = transport;
            this.events = events;
            this.mainLogic = mainLogic;
            this.ui = ui;
        }

        public void Opened(LcuConnection connection)
        {
            transport.Connect(connection);
            ApplyLanguage();
            isLoaded = false;
            loads = 0;
            bool preloads = SettingsStore.Current.PreloadData.Value;
            if (preloads)
            {
                Preload();
            }
            // Last, so that nothing happens in League before the user can pause it
            mainLogic.ClientOpened();
            events.Connect(connection);
            ui.ClientOpened();
            if (preloads == false)
            {
                LoadForLater();
            }
        }

        /// <summary>Tries again to load the lists, which League can't always answer right after it opened.</summary>
        public void StillOpen()
        {
            if (isLoaded == false && loads < MaximumLoads)
            {
                LoadForLater();
            }
        }

        public void Closed()
        {
            mainLogic.ClientClosed();
            events.Disconnect();
            transport.Disconnect();
            LeagueData.clear();
            ui.ClientClosed();
        }

        /// <summary>Uses the language of League, until the user chooses one.</summary>
        private static void ApplyLanguage()
        {
            if (SettingsStore.Current.Language != null)
            {
                return;
            }

            string language = Strings.MatchLocale(LeagueClients.Current.GetRegionLocale().Value?.Locale);
            if (language != null)
            {
                SettingsStore.selectLanguage(language);
            }
        }

        /// <summary>
        /// Loads the lists without bothering the user, so that there is something to choose from once League is closed.
        /// </summary>
        private void LoadForLater()
        {
            loads++;
            try
            {
                // Both, also if the first one fails
                isLoaded = LeagueData.loadChampionsList(AppStatus.None) & LeagueData.loadSpellsList(AppStatus.None);
            }
            catch (Exception ex)
            {
                // The rest works without it, so League still counts as opened
                Log.Error(ex, "Loading the lists for later failed.");
            }
        }

        private void Preload()
        {
            bool championsLoaded = LeagueData.loadChampionsList(ui);
            bool spellsLoaded = LeagueData.loadSpellsList(ui);
            if (championsLoaded == false || spellsLoaded == false)
            {
                ui.ShowMessage(new[] { Strings.Get("some_league_data_failed"), Strings.Get("app_keep_running_retry") },
                    MessageBoxButtons.OK, timeoutSeconds: 3);
            }
        }
    }
}

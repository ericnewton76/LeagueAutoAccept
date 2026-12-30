using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.LCU
{
    /// <summary>What the app does when League opens and closes.</summary>
    internal sealed class ClientLifecycle
    {
        private readonly LcuTransport transport;
        private readonly LcuEventListener events;
        private readonly MainLogic mainLogic;
        private readonly IAppUi ui;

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
            if (SettingsStore.Current.PreloadData.Value)
            {
                Preload();
            }
            // Last, so that nothing happens in League before the user can pause it
            mainLogic.ClientOpened();
            events.Connect(connection);
            ui.ClientOpened();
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

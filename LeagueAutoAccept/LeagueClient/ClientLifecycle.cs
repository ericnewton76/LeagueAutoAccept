using System.Threading;

namespace LeagueAutoAccept
{
    /// <summary>What the app does when League opens and closes.</summary>
    internal sealed class ClientLifecycle
    {
        private readonly LcuTransport transport;
        private readonly LcuEventListener events;

        public ClientLifecycle(LcuTransport transport, LcuEventListener events)
        {
            this.transport = transport;
            this.events = events;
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
            MainLogic.isClientOpen = true;
            events.Connect(connection);
            AppStatus.Current.ClientOpened();
        }

        public void Closed()
        {
            MainLogic.isClientOpen = false;
            events.Disconnect();
            MainLogic.setPhase("");
            transport.Disconnect();
            Data.clear();
            AppStatus.Current.ClientClosed();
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

        private static void Preload()
        {
            bool championsLoaded = Data.loadChampionsList(AppStatus.Current);
            bool spellsLoaded = Data.loadSpellsList(AppStatus.Current);
            if (championsLoaded == false || spellsLoaded == false)
            {
                using (AppStatus.Current.Show(Strings.Get("some_league_data_failed"), Strings.Get("app_keep_running_retry")))
                {
                    Thread.Sleep(2500);
                }
            }
        }
    }
}

using System.Threading;

namespace LeagueAutoAccept
{
    /// <summary>What the app does when League opens and closes.</summary>
    internal sealed class ClientLifecycle
    {
        private readonly LcuTransport transport;

        public ClientLifecycle(LcuTransport transport)
        {
            this.transport = transport;
        }

        public void Opened(LcuConnection connection)
        {
            transport.Connect(connection);
            MainLogic.isClientOpen = true;
            ApplyLanguage();
            if (Settings.Current.PreloadData)
            {
                Preload();
            }
            if (Settings.Current.AutoAcceptOn)
            {
                MainLogic.isAutoAcceptOn = true;
            }
            AppStatus.Current.ClientOpened();
        }

        public void Closed()
        {
            MainLogic.isAutoAcceptOn = false;
            MainLogic.isClientOpen = false;
            MainLogic.setPhase("");
            transport.Disconnect();
            Data.clear();
            AppStatus.Current.ClientClosed();
        }

        /// <summary>Uses the language of League, until the user chooses one.</summary>
        private static void ApplyLanguage()
        {
            if (Settings.Current.Language != null)
            {
                return;
            }

            string language = Strings.MatchLocale(LeagueClients.Current.GetRegionLocale().Value?.Locale);
            if (language != null)
            {
                Settings.selectLanguage(language);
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

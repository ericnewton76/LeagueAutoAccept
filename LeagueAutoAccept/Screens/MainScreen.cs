using System;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>What the main menu does. The bans and picks act on the selected role.</summary>
    internal sealed class MainScreen : MenuScreen
    {
        public const string Title = "League Auto Accept";

        private readonly MainLogic mainLogic;

        public MainScreen(MainLogic mainLogic)
            : base(new MainMenu(mainLogic))
        {
            this.mainLogic = mainLogic;
            InitializeComponent();
        }

        private MainMenu MainMenu => (MainMenu)Menu;

        public override bool IsCountingDown => mainLogic.nextAction?.DueAt != null;

        private void InitializeComponent()
        {
            MainMenu.AddRow(new MenuItem("show_every_role"));
            MainMenu.AddRow(new MenuItem("instant_chat_messages"));
            MainMenu.AddRow(new MenuItem("automation"));

            MainMenu.AddButton(new MenuItem("nav_settings"));
            MainMenu.AddButton(new MenuItem("nav_arena"));
            MainMenu.AddButton(new MenuItem("nav_info"));
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("show_every_role", SettingsStore.Current.ShowEveryRole.Value);
            Menu.ShowOnOff("automation", mainLogic.isPaused == false, "automation_enabled", "paused");

            bool chatEnabled = SettingsStore.chatMessagesEnabled;
            Menu.ShowChoice("instant_chat_messages", chatEnabled ? Strings.Get("enabled") + ", " + SettingsStore.Current.ChatMessages.Count : Strings.Get("disabled"));
            Menu["instant_chat_messages"].ValueStyle = Theme.OnOff(chatEnabled);
        }

        public override void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            if (key.Key == ConsoleKey.Spacebar)
            {
                TogglePause();
                return;
            }
            base.HandleKey(key, host);
        }

        private void TogglePause() => mainLogic.isPaused = mainLogic.isPaused == false;

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            if (item is GridItem gridItem)
            {
                OpenGridItem(gridItem, host);
                return;
            }

            switch (item.Id)
            {
                case "show_every_role":
                    SettingsStore.toggle(SettingsStore.Current.ShowEveryRole);
                    break;
                case "instant_chat_messages":
                    new ChatListScreen().Open(host);
                    break;
                case "automation":
                    TogglePause();
                    break;
                case "nav_settings":
                    host.Push(new SettingsScreen(SettingsStore.Current));
                    break;
                case "nav_arena":
                    host.Push(new ArenaScreen(SettingsStore.Current));
                    break;
                case "nav_info":
                    host.Push(new InfoScreen());
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }

        public override void OnEscape(ScreenHost host) => host.Push(RootScreens.ExitPrompt());

        private void OpenGridItem(GridItem item, ScreenHost host)
        {
            Role role = MainMenu.SelectedRole;
            if (item.Part == GridPart.Ban)
            {
                Pickers.Bans(SettingsStore.Current.BansFor(role)[item.Index]).Open(host);
                return;
            }

            ChampionPick pick = SettingsStore.Current.PicksFor(role)[item.Index];
            switch (item.Part)
            {
                case GridPart.Champion:
                    Pickers.Champions(pick).Open(host);
                    break;
                case GridPart.Runes:
                    Pickers.Runes(pick, role).Open(host);
                    break;
                case GridPart.Spells:
                    host.Push(new SpellsScreen(pick, role));
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }

        /// <summary>The title of the window. There is no phase while League is closed.</summary>
        internal static string WindowTitle(string phase, bool isPaused)
        {
            string title = phase == "" ? Title : $"{Title}: {PhaseName(phase)}";
            return isPaused ? $"{title} ({Strings.Get("paused")})" : title;
        }

        /// <param name="phase">The phase as League names it. One that isn't known is shown as it is.</param>
        internal static string PhaseName(string phase) => phase switch
        {
            "" => "-",
            "None" => Strings.Get("phase_none"),
            "Lobby" => Strings.Get("phase_lobby"),
            "Matchmaking" => Strings.Get("phase_matchmaking"),
            "ReadyCheck" => Strings.Get("phase_ready_check"),
            "ChampSelect" => Strings.Get("phase_champ_select"),
            "GameStart" => Strings.Get("phase_game_start"),
            "InProgress" => Strings.Get("phase_in_progress"),
            "Reconnect" => Strings.Get("phase_reconnect"),
            "WaitingForStats" => Strings.Get("phase_waiting_for_stats"),
            "PreEndOfGame" => Strings.Get("phase_pre_end_of_game"),
            "EndOfGame" => Strings.Get("phase_end_of_game"),
            _ => phase
        };
    }
}

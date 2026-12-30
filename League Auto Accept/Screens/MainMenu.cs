using League_Auto_Accept.Terminal;

namespace League_Auto_Accept.Screens
{
    /// <summary>The rows of the main menu, and then the buttons.</summary>
    internal sealed class MainMenu : MenuHandler
    {
        public const int ButtonCount = 3;

        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 1,
            Items = new[]
            {
                MenuItem.OpenWithValue("select_primary_champion", Settings.currentChamp[0]),
                RunePage("primary_runes", Settings.currentChampRunes[0]),
                MenuItem.OpenWithValue("primary_backup_champion", Settings.currentBackupChamp[0]),
                RunePage("primary_backup_runes", Settings.currentBackupChampRunes[0]),
                MenuItem.OpenWithValue("select_secondary_champion", Settings.secondaryChamp[0]),
                RunePage("secondary_runes", Settings.secondaryChampRunes[0]),
                MenuItem.OpenWithValue("secondary_backup_champion", Settings.secondaryBackupChamp[0]),
                RunePage("secondary_backup_runes", Settings.secondaryBackupChampRunes[0]),
                MenuItem.OpenWithValue("select_a_ban", Settings.currentBan[0]),
                MenuItem.OpenWithValue("backup_ban", Settings.currentBackupBan[0]),
                MenuItem.OpenWithValue("select_summoner_spell_1", Settings.currentSpell1[0]),
                MenuItem.OpenWithValue("select_summoner_spell_2", Settings.currentSpell2[0]),
                MenuItem.OpenWithValue("instant_chat_messages", Settings.chatMessagesEnabled
                    ? Strings.Get("enabled") + ", " + Settings.chatMessages.Count
                    : Strings.Get("disabled")),
                MenuItem.OnOff("enable_auto_accept", "enabled", "disabled", MainLogic.isAutoAcceptOn),
                MenuItem.Open("nav_settings"),
                MenuItem.Open("nav_arena"),
                MenuItem.Open("nav_info")
            }
        };

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "select_primary_champion":
                    LegacyScreen.OpenChampions(host, 0);
                    break;
                case "primary_runes":
                    LegacyScreen.OpenRunes(host, 0);
                    break;
                case "primary_backup_champion":
                    LegacyScreen.OpenChampions(host, 1);
                    break;
                case "primary_backup_runes":
                    LegacyScreen.OpenRunes(host, 1);
                    break;
                case "select_secondary_champion":
                    LegacyScreen.OpenChampions(host, 2);
                    break;
                case "secondary_runes":
                    LegacyScreen.OpenRunes(host, 2);
                    break;
                case "secondary_backup_champion":
                    LegacyScreen.OpenChampions(host, 3);
                    break;
                case "secondary_backup_runes":
                    LegacyScreen.OpenRunes(host, 3);
                    break;
                case "select_a_ban":
                    LegacyScreen.OpenChampions(host, 4);
                    break;
                case "backup_ban":
                    LegacyScreen.OpenChampions(host, 10);
                    break;
                case "select_summoner_spell_1":
                    LegacyScreen.OpenSpells(host, 0);
                    break;
                case "select_summoner_spell_2":
                    LegacyScreen.OpenSpells(host, 1);
                    break;
                case "instant_chat_messages":
                    LegacyScreen.OpenChatMessages(host);
                    break;
                case "enable_auto_accept":
                    Settings.toggleAutoAcceptSetting();
                    break;
                case "nav_settings":
                    host.Push(Menus.Settings());
                    break;
                case "nav_arena":
                    host.Push(Menus.Arena());
                    break;
                case "nav_info":
                    host.Push(new InfoScreen());
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }

        public override void OnEscape(ScreenHost host) => host.Push(new ExitScreen());

        // Every champion has one, with the same label
        private static MenuItem RunePage(string id, string value) => MenuItem.OpenWithValue("rune_page", value) with { Id = id };
    }
}

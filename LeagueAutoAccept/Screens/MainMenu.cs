using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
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
                MenuItem.OpenOnOff("instant_chat_messages", Settings.chatMessagesEnabled
                    ? Strings.Get("enabled") + ", " + Settings.chatMessages.Count
                    : Strings.Get("disabled"), Settings.chatMessagesEnabled),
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
                    Pickers.Champions(Settings.currentChamp).Open(host);
                    break;
                case "primary_runes":
                    Pickers.Runes(Settings.currentChampRunes).Open(host);
                    break;
                case "primary_backup_champion":
                    Pickers.Champions(Settings.currentBackupChamp).Open(host);
                    break;
                case "primary_backup_runes":
                    Pickers.Runes(Settings.currentBackupChampRunes).Open(host);
                    break;
                case "select_secondary_champion":
                    Pickers.Champions(Settings.secondaryChamp).Open(host);
                    break;
                case "secondary_runes":
                    Pickers.Runes(Settings.secondaryChampRunes).Open(host);
                    break;
                case "secondary_backup_champion":
                    Pickers.Champions(Settings.secondaryBackupChamp).Open(host);
                    break;
                case "secondary_backup_runes":
                    Pickers.Runes(Settings.secondaryBackupChampRunes).Open(host);
                    break;
                case "select_a_ban":
                    Pickers.Bans(Settings.currentBan).Open(host);
                    break;
                case "backup_ban":
                    Pickers.Bans(Settings.currentBackupBan).Open(host);
                    break;
                case "select_summoner_spell_1":
                    Pickers.Spells(Settings.currentSpell1).Open(host);
                    break;
                case "select_summoner_spell_2":
                    Pickers.Spells(Settings.currentSpell2).Open(host);
                    break;
                case "instant_chat_messages":
                    new ChatListScreen().Open(host);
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

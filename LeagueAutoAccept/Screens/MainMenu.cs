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
                MenuItem.OpenWithValue("select_primary_champion", Settings.Current.PrimaryChampion.Name),
                RunePage("primary_runes", Settings.Current.PrimaryRunes.Name),
                MenuItem.OpenWithValue("primary_backup_champion", Settings.Current.PrimaryBackupChampion.Name),
                RunePage("primary_backup_runes", Settings.Current.PrimaryBackupRunes.Name),
                MenuItem.OpenWithValue("select_secondary_champion", Settings.Current.SecondaryChampion.Name),
                RunePage("secondary_runes", Settings.Current.SecondaryRunes.Name),
                MenuItem.OpenWithValue("secondary_backup_champion", Settings.Current.SecondaryBackupChampion.Name),
                RunePage("secondary_backup_runes", Settings.Current.SecondaryBackupRunes.Name),
                MenuItem.OpenWithValue("select_a_ban", Settings.Current.Ban.Name),
                MenuItem.OpenWithValue("backup_ban", Settings.Current.BackupBan.Name),
                MenuItem.OpenWithValue("select_summoner_spell_1", Settings.Current.Spell1.Name),
                MenuItem.OpenWithValue("select_summoner_spell_2", Settings.Current.Spell2.Name),
                MenuItem.OpenOnOff("instant_chat_messages", Settings.chatMessagesEnabled
                    ? Strings.Get("enabled") + ", " + Settings.Current.ChatMessages.Count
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
                    Pickers.Champions(Settings.Current.PrimaryChampion).Open(host);
                    break;
                case "primary_runes":
                    Pickers.Runes(Settings.Current.PrimaryRunes).Open(host);
                    break;
                case "primary_backup_champion":
                    Pickers.Champions(Settings.Current.PrimaryBackupChampion).Open(host);
                    break;
                case "primary_backup_runes":
                    Pickers.Runes(Settings.Current.PrimaryBackupRunes).Open(host);
                    break;
                case "select_secondary_champion":
                    Pickers.Champions(Settings.Current.SecondaryChampion).Open(host);
                    break;
                case "secondary_runes":
                    Pickers.Runes(Settings.Current.SecondaryRunes).Open(host);
                    break;
                case "secondary_backup_champion":
                    Pickers.Champions(Settings.Current.SecondaryBackupChampion).Open(host);
                    break;
                case "secondary_backup_runes":
                    Pickers.Runes(Settings.Current.SecondaryBackupRunes).Open(host);
                    break;
                case "select_a_ban":
                    Pickers.Bans(Settings.Current.Ban).Open(host);
                    break;
                case "backup_ban":
                    Pickers.Bans(Settings.Current.BackupBan).Open(host);
                    break;
                case "select_summoner_spell_1":
                    Pickers.Spells(Settings.Current.Spell1).Open(host);
                    break;
                case "select_summoner_spell_2":
                    Pickers.Spells(Settings.Current.Spell2).Open(host);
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

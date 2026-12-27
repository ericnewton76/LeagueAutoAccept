using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    internal sealed class MainScreen : MenuScreen
    {
        private static readonly string[] Logo =
        {
            @"  _                                                 _                                     _   ",
            @" | |                                     /\        | |            /\                     | |  ",
            @" | |     ___  __ _  __ _ _   _  ___     /  \  _   _| |_ ___      /  \   ___ ___ ___ _ __ | |_ ",
            @" | |    / _ \/ _` |/ _` | | | |/ _ \   / /\ \| | | | __/ _ \    / /\ \ / __/ __/ _ \ '_ \| __|",
            @" | |___|  __/ (_| | (_| | |_| |  __/  / ____ \ |_| | || (_) |  / ____ \ (_| (_|  __/ |_) | |_ ",
            @" |______\___|\__,_|\__, |\__,_|\___| /_/    \_\__,_|\__\___/  /_/    \_\___\___\___| .__/ \__|",
            @"                    __/ |                                                          | |        ",
            @"                   |___/                                                           |_|        "
        };

        private readonly IReadOnlyList<MenuItem> rows;
        private readonly IReadOnlyList<MenuItem> buttons;

        public MainScreen()
            : this(CreateRows(), CreateButtons())
        {
        }

        private MainScreen(IReadOnlyList<MenuItem> rows, IReadOnlyList<MenuItem> buttons)
            : base(rows.Concat(buttons).ToList(), rowsAboveCenter: 1)
        {
            this.rows = rows;
            this.buttons = buttons;
        }

        public override IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            for (int i = 0; i < Logo.Length; i++)
            {
                grid.WriteCentered(grid.CenterRow - 12 + i, Logo[i], Theme.Logo);
            }

            var (left, width) = DrawRows(grid, rows);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = buttons.Select(button => button.Label()).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, buttons[i], columns[i], grid.CenterRow + rows.Count);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
            return grid;
        }

        protected override void OnEscape(ScreenHost host) => host.Push(new ExitScreen());

        private static List<MenuItem> CreateRows() => new()
        {
            MenuItem.Open("select_primary_champion", host => Pickers.Champions(Settings.currentChamp).Open(host), () => Settings.currentChamp[0]),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.currentChampRunes).Open(host), () => Settings.currentChampRunes[0]),
            MenuItem.Open("primary_backup_champion", host => Pickers.Champions(Settings.currentBackupChamp).Open(host), () => Settings.currentBackupChamp[0]),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.currentBackupChampRunes).Open(host), () => Settings.currentBackupChampRunes[0]),
            MenuItem.Open("select_secondary_champion", host => Pickers.Champions(Settings.secondaryChamp).Open(host), () => Settings.secondaryChamp[0]),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.secondaryChampRunes).Open(host), () => Settings.secondaryChampRunes[0]),
            MenuItem.Open("secondary_backup_champion", host => Pickers.Champions(Settings.secondaryBackupChamp).Open(host), () => Settings.secondaryBackupChamp[0]),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.secondaryBackupChampRunes).Open(host), () => Settings.secondaryBackupChampRunes[0]),
            MenuItem.Open("select_a_ban", host => Pickers.Bans(Settings.currentBan).Open(host), () => Settings.currentBan[0]),
            MenuItem.Open("backup_ban", host => Pickers.Bans(Settings.currentBackupBan).Open(host), () => Settings.currentBackupBan[0]),
            MenuItem.Open("select_summoner_spell_1", host => Pickers.Spells(Settings.currentSpell1).Open(host), () => Settings.currentSpell1[0]),
            MenuItem.Open("select_summoner_spell_2", host => Pickers.Spells(Settings.currentSpell2).Open(host), () => Settings.currentSpell2[0]),
            MenuItem.OpenOnOff("instant_chat_messages", host => new ChatListScreen().Open(host), () => Settings.chatMessagesEnabled
                ? Strings.Get("enabled") + ", " + Settings.chatMessages.Count
                : Strings.Get("disabled"), () => Settings.chatMessagesEnabled),
            MenuItem.OnOff("enable_auto_accept", "enabled", "disabled", () => MainLogic.isAutoAcceptOn, Settings.toggleAutoAcceptSetting)
        };

        private static List<MenuItem> CreateButtons() => new()
        {
            MenuItem.Open("nav_settings", host => host.Push(Menus.Settings())),
            MenuItem.Open("nav_arena", host => host.Push(Menus.Arena())),
            MenuItem.Open("nav_info", host => host.Push(new InfoScreen()))
        };
    }
}

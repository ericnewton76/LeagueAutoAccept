using System.Collections.Generic;
using System.Linq;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Screens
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
                grid.WriteCentered(grid.CenterRow - 12 + i, Logo[i]);
            }

            var (left, width) = DrawRows(grid, rows);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = buttons.Select(button => button.Label()).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawItem(grid, buttons[i], columns[i], grid.CenterRow + rows.Count, labels[i]);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion);
            return grid;
        }

        protected override void OnEscape(ScreenHost host) => host.Push(new ExitScreen());

        private static List<MenuItem> CreateRows() => new()
        {
            MenuItem.Open("select_primary_champion", host => LegacyScreen.OpenChampions(host, 0), () => Settings.currentChamp[0]),
            MenuItem.Open("rune_page", host => LegacyScreen.OpenRunes(host, 0), () => Settings.currentChampRunes[0]),
            MenuItem.Open("primary_backup_champion", host => LegacyScreen.OpenChampions(host, 1), () => Settings.currentBackupChamp[0]),
            MenuItem.Open("rune_page", host => LegacyScreen.OpenRunes(host, 1), () => Settings.currentBackupChampRunes[0]),
            MenuItem.Open("select_secondary_champion", host => LegacyScreen.OpenChampions(host, 2), () => Settings.secondaryChamp[0]),
            MenuItem.Open("rune_page", host => LegacyScreen.OpenRunes(host, 2), () => Settings.secondaryChampRunes[0]),
            MenuItem.Open("secondary_backup_champion", host => LegacyScreen.OpenChampions(host, 3), () => Settings.secondaryBackupChamp[0]),
            MenuItem.Open("rune_page", host => LegacyScreen.OpenRunes(host, 3), () => Settings.secondaryBackupChampRunes[0]),
            MenuItem.Open("select_a_ban", host => LegacyScreen.OpenChampions(host, 4), () => Settings.currentBan[0]),
            MenuItem.Open("backup_ban", host => LegacyScreen.OpenChampions(host, 10), () => Settings.currentBackupBan[0]),
            MenuItem.Open("select_summoner_spell_1", host => LegacyScreen.OpenSpells(host, 0), () => Settings.currentSpell1[0]),
            MenuItem.Open("select_summoner_spell_2", host => LegacyScreen.OpenSpells(host, 1), () => Settings.currentSpell2[0]),
            MenuItem.Open("instant_chat_messages", LegacyScreen.OpenChatMessages, () => Settings.chatMessagesEnabled
                ? Strings.Get("enabled") + ", " + Settings.chatMessages.Count
                : Strings.Get("disabled")),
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

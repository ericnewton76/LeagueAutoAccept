using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    internal sealed class MainScreen : MenuScreen
    {
        // Empty rows between the banner and the menu, if there is room
        private const int BannerGap = 3;

        private readonly IReadOnlyList<MenuItem> rows;
        private readonly IReadOnlyList<MenuItem> buttons;

        public MainScreen()
            : this(CreateRows(), CreateButtons())
        {
        }

        private MainScreen(IReadOnlyList<MenuItem> rows, IReadOnlyList<MenuItem> buttons)
            : base(rows.Concat(buttons).ToList(), rowsAboveCenter: 0)
        {
            this.rows = rows;
            this.buttons = buttons;
        }

        public override IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);

            // The rows, the phase and the buttons
            int menuHeight = rows.Count + 2;
            string[] banner = Banner.For(size.Width, size.Height - menuHeight - 1);
            // An empty row above the buttons, if there is room
            if (size.Height > menuHeight + banner.Length + 1)
            {
                menuHeight++;
            }
            int gap = Math.Clamp(size.Height - menuHeight - banner.Length, 1, BannerGap);
            int top = Math.Max(0, (size.Height - banner.Length - gap - menuHeight) / 2);
            for (int i = 0; i < banner.Length; i++)
            {
                grid.WriteCentered(top + i, banner[i], Theme.Logo);
            }

            int menuTop = top + banner.Length + gap;
            var (left, width) = DrawRows(grid, rows, menuTop);

            // Below auto accept, which is what acts on the phase
            Style phaseStyle = MainLogic.currentPhase is "" or "None" ? Theme.Muted : Theme.Value;
            DottedRow.Draw(grid, left, menuTop + rows.Count, width, Strings.Get("phase"), PhaseName(MainLogic.currentPhase), Style.Plain, phaseStyle);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = buttons.Select(button => button.Label()).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, buttons[i], columns[i], menuTop + menuHeight - 1);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
            return grid;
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

        protected override void OnEscape(ScreenHost host) => host.Push(new ExitScreen());

        private static List<MenuItem> CreateRows() => new()
        {
            MenuItem.Open("select_primary_champion", host => Pickers.Champions(Settings.Current.PrimaryChampion).Open(host), () => Settings.Current.PrimaryChampion.Name),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.Current.PrimaryRunes).Open(host), () => Settings.Current.PrimaryRunes.Name),
            MenuItem.Open("primary_backup_champion", host => Pickers.Champions(Settings.Current.PrimaryBackupChampion).Open(host), () => Settings.Current.PrimaryBackupChampion.Name),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.Current.PrimaryBackupRunes).Open(host), () => Settings.Current.PrimaryBackupRunes.Name),
            MenuItem.Open("select_secondary_champion", host => Pickers.Champions(Settings.Current.SecondaryChampion).Open(host), () => Settings.Current.SecondaryChampion.Name),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.Current.SecondaryRunes).Open(host), () => Settings.Current.SecondaryRunes.Name),
            MenuItem.Open("secondary_backup_champion", host => Pickers.Champions(Settings.Current.SecondaryBackupChampion).Open(host), () => Settings.Current.SecondaryBackupChampion.Name),
            MenuItem.Open("rune_page", host => Pickers.Runes(Settings.Current.SecondaryBackupRunes).Open(host), () => Settings.Current.SecondaryBackupRunes.Name),
            MenuItem.Open("select_a_ban", host => Pickers.Bans(Settings.Current.Ban).Open(host), () => Settings.Current.Ban.Name),
            MenuItem.Open("backup_ban", host => Pickers.Bans(Settings.Current.BackupBan).Open(host), () => Settings.Current.BackupBan.Name),
            MenuItem.Open("select_summoner_spell_1", host => Pickers.Spells(Settings.Current.Spell1).Open(host), () => Settings.Current.Spell1.Name),
            MenuItem.Open("select_summoner_spell_2", host => Pickers.Spells(Settings.Current.Spell2).Open(host), () => Settings.Current.Spell2.Name),
            MenuItem.OpenOnOff("instant_chat_messages", host => new ChatListScreen().Open(host), () => Settings.chatMessagesEnabled
                ? Strings.Get("enabled") + ", " + Settings.Current.ChatMessages.Count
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

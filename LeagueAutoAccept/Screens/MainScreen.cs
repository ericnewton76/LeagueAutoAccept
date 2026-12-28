using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// The bans and picks in a grid, with a column for each role that the player queues for, or for every role, and the other
    /// settings below it. Each grid row is one menu item that acts on the selected role, so Up and Down work as in
    /// any menu.
    /// </summary>
    internal sealed class MainScreen : MenuScreen
    {
        // Empty rows between the banner and the menu, if there is room
        private const int BannerGap = 3;

        private const int RowsPerPick = 3;
        public const string Title = "League Auto Accept";

        private const int MinimumColumnWidth = 17;
        private const int MaximumColumnWidth = 20;
        private const string Nothing = "-";

        // In the order of the enum
        private static readonly string[] RoleKeys = { "role_top", "role_jungle", "role_middle", "role_bottom", "role_support" };
        private static readonly string[] BanKeys = { "first_ban", "second_ban" };
        private static readonly string[] PickKeys = { "first_pick", "second_pick", "third_pick" };

        private readonly IReadOnlyList<MenuItem> rows;
        private readonly IReadOnlyList<MenuItem> buttons;
        // The role instead of its column, because the columns change with the lobby. Null until the user moves.
        private Role? selectedRole;
        private int firstColumn;

        public MainScreen()
            : this(new RoleSelection(), CreateRows(), CreateButtons())
        {
        }

        private MainScreen(RoleSelection selection, IReadOnlyList<MenuItem> rows, IReadOnlyList<MenuItem> buttons)
            : base(CreateGridItems(selection).Concat(rows).Concat(buttons).ToList(), rowsAboveCenter: 0)
        {
            selection.Get = () =>
            {
                Role[] roles = RolePicks.RolesToShow(Settings.Current);
                return roles[SelectedColumn(roles)];
            };
            this.rows = rows;
            this.buttons = buttons;
        }

        private static int GridRows => RolePicks.BanCount + RolePicks.Count * RowsPerPick;

        private bool IsInGrid => SelectedIndex < GridRows;

        private int SelectedColumn(Role[] roles) => selectedRole == null ? 0 : Math.Max(0, Array.IndexOf(roles, selectedRole.Value));

        public override IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);

            // An empty row above the buttons, which only the smallest window has no room for
            int gapAboveButtons = size.Height > AppWindow.MinimumSize.Height ? 1 : 0;

            // The role names, the bans and picks, the rows, the phase and the buttons
            int menuHeight = 1 + GridRows + rows.Count + 1 + gapAboveButtons + 1;
            string[] banner = Banner.For(size.Width, size.Height - menuHeight - 1);

            // What is left goes to the most useful places first. The smallest window has nothing left.
            int spare = Math.Max(0, size.Height - banner.Length - menuHeight);
            int bannerGap = Math.Min(spare, 1);
            spare -= bannerGap;
            // Above every pick, so the first one separates the bans from the picks
            int gapAbovePicks = spare >= RolePicks.Count ? 1 : 0;
            spare -= gapAbovePicks * RolePicks.Count;
            int gapBelowGrid = Math.Min(spare, 1);
            spare -= gapBelowGrid;
            int extraBannerGap = Math.Min(spare, BannerGap - 1);
            bannerGap += extraBannerGap;
            spare -= extraBannerGap;

            int row = spare / 2;
            foreach (string line in banner)
            {
                grid.WriteCentered(row++, line, Theme.Logo);
            }
            row += bannerGap;

            row = DrawGrid(grid, row, gapAbovePicks) + gapBelowGrid;
            var (left, width) = DrawRows(grid, rows, row);

            // Below the automation, which is what acts on the phase
            Style phaseStyle = MainLogic.currentPhase is "" or "None" ? Theme.Muted : Theme.Value;
            grid.WriteDotted(left, row + rows.Count, width, Strings.Get("phase"), PhaseName(MainLogic.currentPhase), Style.Plain, phaseStyle);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = buttons.Select(button => button.Label()).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, buttons[i], columns[i], row + rows.Count + 1 + gapAboveButtons);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
            return grid;
        }

        /// <returns>The row below the bans and picks.</returns>
        private int DrawGrid(TextGrid grid, int top, int gapAbovePicks)
        {
            Role[] roles = RolePicks.RolesToShow(Settings.Current);
            int selectedColumn = SelectedColumn(roles);
            int labelWidth = Items.Take(GridRows).Max(item => item.Label().Length) + 1;
            int visible = Math.Clamp((grid.Size.Width - labelWidth) / MinimumColumnWidth, 1, roles.Length);
            int columnWidth = Math.Min(MaximumColumnWidth, (grid.Size.Width - labelWidth) / visible);
            int left = Math.Max(0, (grid.Size.Width - labelWidth - visible * columnWidth) / 2);

            // Scroll no further than needed to show the selected role
            firstColumn = Math.Clamp(firstColumn, Math.Max(0, selectedColumn - visible + 1), selectedColumn);
            firstColumn = Math.Min(firstColumn, roles.Length - visible);

            if (firstColumn > 0)
            {
                grid.Write(left, top, "<<", Theme.Pointer);
            }
            if (firstColumn + visible < roles.Length)
            {
                grid.Write(left + 3, top, ">>", Theme.Pointer);
            }

            int bottom = top;
            for (int i = 0; i < visible; i++)
            {
                int column = firstColumn + i;
                int cellLeft = left + labelWidth + i * columnWidth + PointerWidth;
                bool isSelectedRole = IsInGrid && column == selectedColumn;
                grid.Write(cellLeft, top, Strings.Get(RoleKeys[(int)roles[column]]), isSelectedRole ? Theme.Selected : Theme.Heading);

                for (int item = 0; item < GridRows; item++)
                {
                    int gapsAbove = item < RolePicks.BanCount ? 0 : 1 + (item - RolePicks.BanCount) / RowsPerPick;
                    int row = top + 1 + item + gapsAbove * gapAbovePicks;
                    bool isSelected = isSelectedRole && item == SelectedIndex;
                    if (i == 0)
                    {
                        grid.Write(left, row, Items[item].Label(), Theme.Label(IsSelected(Items[item])));
                    }

                    var (text, isMuted) = CellOf(roles[column], item);
                    grid.Write(cellLeft, row, Fit(text, columnWidth - PointerWidth - 1), isSelected ? Theme.Selected : isMuted ? Theme.Muted : Theme.Value);
                    if (isSelected)
                    {
                        grid.Write(cellLeft - PointerWidth, row, Pointer, Theme.Pointer);
                    }
                    bottom = row + 1;
                }
            }
            return bottom;
        }

        private static (string Text, bool IsMuted) CellOf(Role role, int item)
        {
            if (item < RolePicks.BanCount)
            {
                Choice ban = Settings.Current.BansFor(role)[item];
                return (NameOf(ban), ban.IsSelected == false);
            }

            int pickRow = item - RolePicks.BanCount;
            ChampionPick pick = Settings.Current.PicksFor(role)[pickRow / RowsPerPick];
            string text = TextOf(pick, pickRow % RowsPerPick);
            return (text, text == Nothing || RolePicks.IsEmpty(pick));
        }

        private static string TextOf(ChampionPick pick, int part)
        {
            return part switch
            {
                0 => NameOf(pick.Champion),
                1 => NameOf(pick.Runes),
                _ => pick.Spell1.IsSelected || pick.Spell2.IsSelected ? NameOf(pick.Spell1) + "/" + NameOf(pick.Spell2) : Nothing
            };
        }

        private static string NameOf(Choice choice) => choice.IsSelected ? choice.Name : Nothing;

        private static string Fit(string text, int width)
        {
            return text.Length <= width ? text : text.Substring(0, width - 1) + "~";
        }

        public override void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            if (key.Key == ConsoleKey.Spacebar)
            {
                TogglePause();
                return;
            }

            int offset = key.Key switch
            {
                ConsoleKey.LeftArrow => -1,
                ConsoleKey.RightArrow => 1,
                _ => 0
            };
            if (offset == 0)
            {
                base.HandleKey(key, host);
                return;
            }

            int firstButton = Items.Count - buttons.Count;
            if (IsInGrid)
            {
                Role[] roles = RolePicks.RolesToShow(Settings.Current);
                selectedRole = roles[Math.Clamp(SelectedColumn(roles) + offset, 0, roles.Length - 1)];
            }
            else if (SelectedIndex >= firstButton)
            {
                Select(Math.Max(firstButton, SelectedIndex + offset));
            }
        }

        /// <summary>The title of the window. There is no phase while League is closed.</summary>
        internal static string WindowTitle(string phase, bool isPaused)
        {
            string title = phase == "" ? Title : $"{Title}: {PhaseName(phase)}";
            return isPaused ? $"{title} ({Strings.Get("paused")})" : title;
        }

        private static void TogglePause() => MainLogic.isPaused = MainLogic.isPaused == false;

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

        private static IEnumerable<MenuItem> CreateGridItems(RoleSelection selection)
        {
            for (int i = 0; i < RolePicks.BanCount; i++)
            {
                int index = i;
                yield return MenuItem.Open(BanKeys[i], host => Pickers.Bans(Settings.Current.BansFor(selection.Get())[index]).Open(host));
            }

            for (int i = 0; i < RolePicks.Count; i++)
            {
                int index = i;
                ChampionPick Pick() => Settings.Current.PicksFor(selection.Get())[index];

                yield return MenuItem.Open(PickKeys[i], host => Pickers.Champions(Pick()).Open(host));
                yield return MenuItem.Open("runes", host => Pickers.Runes(Pick(), selection.Get()).Open(host));
                yield return MenuItem.Open("summoners", host => host.Push(Menus.Spells(Pick(), selection.Get())));
            }
        }

        private static List<MenuItem> CreateRows() => new()
        {
            MenuItem.Toggle("show_every_role", () => Settings.Current.ShowEveryRole, () => Settings.toggle(ref Settings.Current.ShowEveryRole)),
            MenuItem.OpenOnOff("instant_chat_messages", host => new ChatListScreen().Open(host), () => Settings.chatMessagesEnabled
                ? Strings.Get("enabled") + ", " + Settings.Current.ChatMessages.Count
                : Strings.Get("disabled"), () => Settings.chatMessagesEnabled),
            MenuItem.OnOff("automation", "automation_enabled", "paused", () => MainLogic.isPaused == false, TogglePause)
        };

        private static List<MenuItem> CreateButtons() => new()
        {
            MenuItem.Open("nav_settings", host => host.Push(Menus.Settings())),
            MenuItem.Open("nav_arena", host => host.Push(Menus.Arena())),
            MenuItem.Open("nav_info", host => host.Push(new InfoScreen()))
        };

        // The items are created before the screen that knows which role is selected
        private sealed class RoleSelection
        {
            public Func<Role> Get { get; set; }
        }
    }
}

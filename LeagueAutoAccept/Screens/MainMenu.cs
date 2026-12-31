using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.GameModes;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// The bans and picks in a grid, with a column for each role that the player queues for, or for every role, and the other
    /// settings below it. Each grid row is one menu item that acts on the selected role, so Up and Down work as in
    /// any menu.
    /// </summary>
    internal sealed class MainMenu : MenuHandler
    {
        // Empty rows between the banner and the menu, if there is room
        private const int BannerGap = 3;

        private const int MinimumColumnWidth = 17;
        private const int MaximumColumnWidth = 20;
        private const string Nothing = "-";

        private static readonly string[] BanKeys = { "first_ban", "second_ban" };
        private static readonly string[] PickKeys = { "first_pick", "second_pick", "third_pick" };

        // In the order of the enum
        private static readonly string[] RoleKeys = { "role_top", "role_jungle", "role_middle", "role_bottom", "role_support" };

        private readonly MainLogic mainLogic;
        private readonly GridItem[] gridItems;
        private int rowCount;
        private int firstColumn;

        // The role instead of its column, because the columns change with the lobby. Null until the user moves.
        private Role? selectedRole;

        public MainMenu(MainLogic mainLogic)
        {
            this.mainLogic = mainLogic;
            gridItems = CreateGridItems().ToArray();
            foreach (GridItem item in gridItems)
            {
                Add(item);
            }
        }

        private int FirstButton => gridItems.Length + rowCount;

        /// <summary>Adds an item below the bans and picks.</summary>
        public void AddRow(MenuItem item)
        {
            Insert(FirstButton, item);
            rowCount++;
        }

        /// <summary>Adds one of the three items that share the line at the bottom.</summary>
        public void AddButton(MenuItem item) => Add(item);

        private bool IsInGrid => SelectedIndex < gridItems.Length;

        public Role SelectedRole
        {
            get
            {
                Role[] roles = RolePicks.RolesToShow(SettingsStore.Current);
                return roles[SelectedColumn(roles)];
            }
        }

        private int SelectedColumn(Role[] roles) => selectedRole == null ? 0 : Math.Max(0, Array.IndexOf(roles, selectedRole.Value));

        /// <param name="offset">How many columns to go to the right.</param>
        private void MoveToRole(int offset)
        {
            Role[] roles = RolePicks.RolesToShow(SettingsStore.Current);
            selectedRole = roles[Math.Clamp(SelectedColumn(roles) + offset, 0, roles.Length - 1)];
        }

        private static List<GridItem> CreateGridItems()
        {
            var items = new List<GridItem>();
            for (int i = 0; i < RolePicks.BanCount; i++)
            {
                items.Add(new GridItem(BanKeys[i], GridPart.Ban, i));
            }
            for (int i = 0; i < RolePicks.Count; i++)
            {
                items.Add(new GridItem(PickKeys[i], GridPart.Champion, i));
                items.Add(new GridItem("runes", GridPart.Runes, i));
                items.Add(new GridItem("summoners", GridPart.Spells, i));
            }
            return items;
        }

        public override void HandleKey(ConsoleKeyInfo key, MenuScreen screen, ScreenHost host)
        {
            int offset = key.Key switch
            {
                ConsoleKey.LeftArrow => -1,
                ConsoleKey.RightArrow => 1,
                _ => 0
            };
            if (offset == 0)
            {
                base.HandleKey(key, screen, host);
            }
            else if (IsInGrid)
            {
                MoveToRole(offset);
            }
            else if (SelectedIndex >= FirstButton)
            {
                Select(Math.Max(FirstButton, SelectedIndex + offset));
            }
        }

        public override void Draw(TextGrid grid)
        {
            Size size = grid.Size;

            // An empty row above the buttons, which only the smallest window has no room for
            int gapAboveButtons = size.Height > AppWindow.MinimumSize.Height ? 1 : 0;

            // The role names, the bans and picks, the rows, the phase and the buttons
            int menuHeight = 1 + gridItems.Length + rowCount + 1 + gapAboveButtons + 1;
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
            var (left, width) = DrawRows(grid, gridItems.Length, rowCount, row);

            // Below the automation, which is what acts on the phase
            DrawPhase(grid, left, row + rowCount, width);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = Items.Skip(FirstButton).Select(button => button.Label).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, FirstButton + i, columns[i], row + rowCount + 1 + gapAboveButtons);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
        }

        /// <summary>Shows what the app does next, or else the phase. There is no room for both in the smallest window.</summary>
        private void DrawPhase(TextGrid grid, int left, int row, int width)
        {
            // Only once, because another thread changes it
            NextAction next = mainLogic.nextAction;
            if (next != null)
            {
                string label = Strings.Get("next");
                bool isLeftToPlayer = next.Kind is NextActionKind.PlayerPicks or NextActionKind.PlayerBans;
                string text = NextActionText.For(next, width - label.Length - TextGrid.DotsWidth);
                grid.WriteDotted(left, row, width, label, text, Style.Plain, isLeftToPlayer ? Theme.Notice : Theme.Value);
                return;
            }

            Style phaseStyle = mainLogic.currentPhase is "" or "None" ? Theme.Muted : Theme.Value;
            string phase = mainLogic.isClientOpen ? MainScreen.PhaseName(mainLogic.currentPhase) : Strings.Get("phase_league_closed");
            grid.WriteDotted(left, row, width, Strings.Get("phase"), phase, Style.Plain, phaseStyle);
        }

        /// <returns>The row below the bans and picks.</returns>
        private int DrawGrid(TextGrid grid, int top, int gapAbovePicks)
        {
            Role[] roles = RolePicks.RolesToShow(SettingsStore.Current);
            int selectedColumn = SelectedColumn(roles);
            int labelWidth = gridItems.Max(item => item.Label.Length) + 1;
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

                for (int index = 0; index < gridItems.Length; index++)
                {
                    GridItem item = gridItems[index];
                    int gapsAbove = item.Part == GridPart.Ban ? 0 : 1 + item.Index;
                    int row = top + 1 + index + gapsAbove * gapAbovePicks;
                    bool isSelected = isSelectedRole && index == SelectedIndex;
                    if (i == 0)
                    {
                        grid.Write(left, row, item.Label, Theme.Label(index == SelectedIndex));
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

        private static (string Text, bool IsMuted) CellOf(Role role, GridItem item)
        {
            if (item.Part == GridPart.Ban)
            {
                Choice ban = SettingsStore.Current.BansFor(role)[item.Index];
                return (NameOf(ban), ban.IsSelected == false);
            }

            ChampionPick pick = SettingsStore.Current.PicksFor(role)[item.Index];
            string text = TextOf(pick, item.Part);
            return (text, text == Nothing || RolePicks.IsEmpty(pick));
        }

        private static string TextOf(ChampionPick pick, GridPart part)
        {
            return part switch
            {
                GridPart.Champion => NameOf(pick.Champion),
                GridPart.Runes => NameOf(pick.Runes),
                _ => pick.Spell1.IsSelected || pick.Spell2.IsSelected ? NameOf(pick.Spell1) + "/" + NameOf(pick.Spell2) : Nothing
            };
        }

        private static string NameOf(Choice choice) => choice.IsSelected ? choice.Name : Nothing;

        private static string Fit(string text, int width)
        {
            return text.Length <= width ? text : text.Substring(0, width - 1) + "~";
        }
    }
}

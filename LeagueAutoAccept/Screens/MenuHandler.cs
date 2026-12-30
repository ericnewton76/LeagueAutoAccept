using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// Keeps the items of a menu and governs how they look, draws them as a vertical list with the selected item's
    /// description below it, and passes the keys on to the actions of the screen.
    /// </summary>
    internal class MenuHandler
    {
        protected const string Pointer = "->";
        protected const int PointerWidth = 3;

        private const string Unselected = "Unselected";
        private const int LongestDelay = 8;
        private const int LongestChampionName = 15;
        private const int MinimumRowWidth = 44;
        private const string KeysSeparator = " · ";

        private readonly List<MenuItem> items = new();
        private readonly Dictionary<string, MenuItem> itemsById = new();

        public IReadOnlyList<MenuItem> Items => items;

        public MenuItem this[string id] => itemsById[id];

        public void Add(MenuItem item) => Insert(items.Count, item);

        protected void Insert(int index, MenuItem item)
        {
            itemsById.Add(item.Id, item);
            items.Insert(index, item);
        }

        /// <summary>How far above the middle of the window the first item goes.</summary>
        public int RowsAboveCenter { get; set; }

        /// <summary>
        /// Translation keys of what the keyboard keys do, always shown at the bottom of the window. Null for no panel.
        /// </summary>
        public IReadOnlyList<string> KeysExplanationPanel { get; set; }

        protected int SelectedIndex { get; private set; }

        /// <summary>The language can change while the menu is open.</summary>
        public void TranslateLabels()
        {
            foreach (MenuItem item in Items.Where(item => item.LabelKey != null))
            {
                item.Label = Strings.Get(item.LabelKey);
            }
        }

        public void ShowYesNo(string id, bool isOn) => ShowOnOff(id, isOn, "yes", "no");

        public void ShowOnOff(string id, bool isOn, string onKey, string offKey)
        {
            MenuItem item = this[id];
            item.Value = Strings.Get(isOn ? onKey : offKey);
            item.ValueStyle = Theme.OnOff(isOn);
            item.ValueWidth = Math.Max(Strings.Get(onKey).Length, Strings.Get(offKey).Length);
        }

        /// <summary>Shows what is chosen in the screen that the item opens.</summary>
        public void ShowChoice(string id, string name)
        {
            MenuItem item = this[id];
            item.Value = name;
            item.ValueStyle = name == Unselected ? Theme.Muted : Theme.Value;
            item.ValueWidth = LongestChampionName;
        }

        public void ShowDelay(string id, IntSetting seconds)
        {
            MenuItem item = this[id];
            item.Value = seconds.Special == null ? seconds.Value + " s" : NameOf(seconds.Special);
            item.ValueWidth = seconds.SpecialValues.Select(special => NameOf(special).Length).Append(LongestDelay).Max();
            item.KeysExplanation = seconds.SpecialValues.Select(special => special.Key + " " + Strings.Get(special.NameKey)).ToArray();
        }

        private static string NameOf(SpecialValue special) => "(" + Strings.Get(special.NameKey) + ")";

        /// <summary>Marks the item that is chosen among the items of this menu.</summary>
        public void ShowSelected(string id, bool isSelected)
        {
            MenuItem item = this[id];
            string selected = Strings.Get("selected");
            item.Value = isSelected ? selected : "";
            item.ValueStyle = Theme.On;
            item.ValueWidth = selected.Length;
        }

        public virtual void Draw(TextGrid grid)
        {
            int bottom = KeysExplanationPanel == null ? grid.Size.Height : grid.Size.Height - 1;

            // Moves up in a low window, by the same amount whichever item is selected
            int descriptionHeight = Items.Max(item => DescriptionOf(item, grid.Size.Width).Count);
            int height = Items.Count + (descriptionHeight == 0 ? 0 : 1 + descriptionHeight);
            int top = Math.Clamp(bottom - height, 0, Math.Max(0, grid.CenterRow - RowsAboveCenter));
            DrawRows(grid, 0, Items.Count, top);

            List<string> description = DescriptionOf(Items[SelectedIndex], grid.Size.Width);
            int row = Math.Min(top + Items.Count + 2, bottom - descriptionHeight);
            foreach (string line in description)
            {
                grid.WriteCentered(row++, line);
            }

            if (KeysExplanationPanel != null)
            {
                IEnumerable<string> keys = KeysExplanationPanel.Select(Strings.Get).Concat(Items[SelectedIndex].KeysExplanation);
                grid.WriteCentered(bottom, string.Join(KeysSeparator, keys), Theme.Muted);
            }
        }

        private static List<string> DescriptionOf(MenuItem item, int width)
        {
            return item.DescriptionKeys.SelectMany(key => TextGrid.Wrap(Strings.Get(key), width - 2)).ToList();
        }

        /// <summary>Moves the selection, or has the screen act on the selected item.</summary>
        public virtual void HandleKey(ConsoleKeyInfo key, MenuScreen screen, ScreenHost host)
        {
            MenuItem item = Items[SelectedIndex];
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    Select(SelectedIndex - 1);
                    break;
                case ConsoleKey.DownArrow:
                    Select(SelectedIndex + 1);
                    break;
                case ConsoleKey.LeftArrow:
                    screen.OnDecrease(item);
                    break;
                case ConsoleKey.RightArrow:
                    screen.OnIncrease(item);
                    break;
                case ConsoleKey.Enter:
                    screen.OnEnter(item, host);
                    break;
                case ConsoleKey.Escape:
                    screen.OnEscape(host);
                    break;
                case ConsoleKey.Backspace:
                    screen.OnBackspace(item);
                    break;
                default:
                    if (char.IsAsciiDigit(key.KeyChar))
                    {
                        screen.OnDigit(item, key.KeyChar - '0');
                    }
                    else if (char.IsLetter(key.KeyChar))
                    {
                        screen.OnCharacter(item, key.KeyChar);
                    }
                    break;
            }
        }

        protected void Select(int index) => SelectedIndex = Math.Clamp(index, 0, Items.Count - 1);

        /// <summary>Draws some of the items as rows, and returns where the rows start and how wide they are.</summary>
        protected (int Left, int Width) DrawRows(TextGrid grid, int first, int count, int top)
        {
            int width = WidthFor(Items.Skip(first).Take(count));
            int left = (grid.Size.Width - width) / 2;
            for (int i = first; i < first + count; i++)
            {
                MenuItem item = Items[i];
                int row = top + i - first;
                grid.WriteDotted(left, row, width, item.Label, item.Value, Theme.Label(i == SelectedIndex), item.ValueStyle);
                DrawPointer(grid, i, left, row);
            }
            return (left, width);
        }

        /// <summary>The width at which every label and the room kept for its value fit.</summary>
        private static int WidthFor(IEnumerable<MenuItem> rows)
        {
            int width = rows.Max(item => item.Label.Length + TextGrid.DotsWidth + item.ValueWidth);

            // An even width, so that the rows stay centered in the default window
            return Math.Max(MinimumRowWidth, width + width % 2);
        }

        protected void DrawButton(TextGrid grid, int index, int column, int row)
        {
            grid.Write(column, row, Items[index].Label, Theme.Label(index == SelectedIndex));
            DrawPointer(grid, index, column, row);
        }

        private void DrawPointer(TextGrid grid, int index, int column, int row)
        {
            if (index == SelectedIndex)
            {
                grid.Write(column - PointerWidth, row, Pointer, Theme.Pointer);
            }
        }
    }
}

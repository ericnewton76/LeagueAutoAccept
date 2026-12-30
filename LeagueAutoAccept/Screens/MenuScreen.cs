using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// Shows the menu of a handler as a vertical list, with the selected item's description below it, and
    /// passes the keys on to the handler.
    /// </summary>
    internal class MenuScreen : IScreen
    {
        protected const string Pointer = "->";
        protected const int PointerWidth = 3;

        private const int MinimumRowWidth = 44;
        private const string KeysSeparator = " · ";

        private readonly MenuHandler handler;

        public MenuScreen(MenuHandler handler)
        {
            this.handler = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        internal IReadOnlyList<MenuItem> Items => handler.CreateMenu().Items;

        protected int SelectedIndex { get; private set; }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            Draw(grid, handler.CreateMenu());
            return grid;
        }

        protected virtual void Draw(TextGrid grid, Menu menu)
        {
            int bottom = menu.KeysExplanationPanel == null ? grid.Size.Height : grid.Size.Height - 1;

            // Moves up in a low window, by the same amount whichever item is selected
            int descriptionHeight = menu.Items.Max(item => DescriptionOf(item, grid.Size.Width).Count);
            int height = menu.Items.Count + (descriptionHeight == 0 ? 0 : 1 + descriptionHeight);
            int top = Math.Clamp(bottom - height, 0, Math.Max(0, grid.CenterRow - menu.RowsAboveCenter));
            DrawRows(grid, menu.Items, 0, menu.Items.Count, top);

            List<string> description = DescriptionOf(menu.Items[SelectedIndex], grid.Size.Width);
            int row = Math.Min(top + menu.Items.Count + 2, bottom - descriptionHeight);
            foreach (string line in description)
            {
                grid.WriteCentered(row++, line);
            }

            if (menu.KeysExplanationPanel != null)
            {
                grid.WriteCentered(bottom, string.Join(KeysSeparator, menu.KeysExplanationPanel.Select(Strings.Get)), Theme.Muted);
            }
        }

        private static List<string> DescriptionOf(MenuItem item, int width)
        {
            return item.DescriptionKeys.SelectMany(key => TextGrid.Wrap(Strings.Get(key), width - 2)).ToList();
        }

        public virtual void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            IReadOnlyList<MenuItem> items = Items;
            MenuItem item = items[SelectedIndex];
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    SelectedIndex = Math.Max(0, SelectedIndex - 1);
                    break;
                case ConsoleKey.DownArrow:
                    SelectedIndex = Math.Min(items.Count - 1, SelectedIndex + 1);
                    break;
                case ConsoleKey.LeftArrow:
                    handler.OnStep(item, -1);
                    break;
                case ConsoleKey.RightArrow:
                    handler.OnStep(item, 1);
                    break;
                case ConsoleKey.Enter:
                    handler.OnEnter(item, host);
                    break;
                case ConsoleKey.Escape:
                    handler.OnEscape(host);
                    break;
                case ConsoleKey.Backspace:
                    handler.OnDigit(item, -1);
                    break;
                default:
                    if (char.IsAsciiDigit(key.KeyChar))
                    {
                        handler.OnDigit(item, key.KeyChar - '0');
                    }
                    break;
            }
        }

        /// <summary>Draws some of the items as rows, and returns where the rows start and how wide they are.</summary>
        protected (int Left, int Width) DrawRows(TextGrid grid, IReadOnlyList<MenuItem> items, int first, int count, int top)
        {
            int width = WidthFor(items.Skip(first).Take(count));
            int left = (grid.Size.Width - width) / 2;
            for (int i = first; i < first + count; i++)
            {
                MenuItem item = items[i];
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

        protected void DrawButton(TextGrid grid, MenuItem item, int index, int column, int row)
        {
            grid.Write(column, row, item.Label, Theme.Label(index == SelectedIndex));
            DrawPointer(grid, index, column, row);
        }

        private void DrawPointer(TextGrid grid, int index, int column, int row)
        {
            if (index == SelectedIndex)
            {
                grid.Write(column - PointerWidth, row, Pointer, Theme.Pointer);
            }
        }

        protected void Select(int index) => SelectedIndex = Math.Clamp(index, 0, Items.Count - 1);
    }
}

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
            DrawRows(grid, menu, menu.Items.Count);

            int row = grid.CenterRow - menu.RowsAboveCenter + menu.Items.Count + 2;
            foreach (string key in menu.Items[SelectedIndex].DescriptionKeys)
            {
                grid.WriteCentered(row++, Strings.Get(key));
            }
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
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

        /// <summary>Draws the first items as rows, and returns where the rows start and how wide they are.</summary>
        protected (int Left, int Width) DrawRows(TextGrid grid, Menu menu, int count)
        {
            int width = DottedRow.WidthFor(menu.Items.Take(count));
            int left = (grid.Size.Width - width) / 2;
            int top = grid.CenterRow - menu.RowsAboveCenter;
            for (int i = 0; i < count; i++)
            {
                MenuItem item = menu.Items[i];
                DottedRow.Draw(grid, left, top + i, width, item.Label, item.Value, Theme.Label(i == SelectedIndex), item.ValueStyle);
                DrawPointer(grid, i, left, top + i);
            }
            return (left, width);
        }

        protected void DrawButton(TextGrid grid, Menu menu, int index, int column, int row)
        {
            grid.Write(column, row, menu.Items[index].Label, Theme.Label(index == SelectedIndex));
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

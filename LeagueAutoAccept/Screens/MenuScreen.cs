using System;
using System.Collections.Generic;
using System.Linq;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Screens
{
    /// <summary>A vertical list of items, with the selected item's description below it.</summary>
    internal class MenuScreen : IScreen
    {
        protected const string Pointer = "->";
        protected const int PointerWidth = 3;

        private readonly IReadOnlyList<MenuItem> items;
        private readonly int rowsAboveCenter;
        private int selected;

        /// <param name="rowsAboveCenter">How far above the middle of the window the first item goes.</param>
        public MenuScreen(IReadOnlyList<MenuItem> items, int rowsAboveCenter)
        {
            this.items = items;
            this.rowsAboveCenter = rowsAboveCenter;
        }

        public virtual IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            DrawRows(grid, items);

            int row = grid.CenterRow - rowsAboveCenter + items.Count + 2;
            foreach (string key in items[selected].DescriptionKeys)
            {
                grid.WriteCentered(row++, Strings.Get(key));
            }
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    selected = Math.Max(0, selected - 1);
                    break;
                case ConsoleKey.DownArrow:
                    selected = Math.Min(items.Count - 1, selected + 1);
                    break;
                case ConsoleKey.Enter:
                    items[selected].OnEnter(host);
                    break;
                case ConsoleKey.Escape:
                    OnEscape(host);
                    break;
                case ConsoleKey.Backspace:
                    items[selected].OnDigit(-1);
                    break;
                default:
                    if (char.IsAsciiDigit(key.KeyChar))
                    {
                        items[selected].OnDigit(key.KeyChar - '0');
                    }
                    break;
            }
        }

        protected virtual void OnEscape(ScreenHost host) => host.Back();

        /// <summary>Draws the first items as rows, and returns where the rows start and how wide they are.</summary>
        protected (int Left, int Width) DrawRows(TextGrid grid, IEnumerable<MenuItem> rows)
        {
            int width = DottedRow.WidthFor(rows);
            int left = (grid.Size.Width - width) / 2;
            int top = grid.CenterRow - rowsAboveCenter;
            foreach (MenuItem item in rows)
            {
                DrawItem(grid, item, left, top++, DottedRow.Format(item.Label(), item.Value(), width));
            }
            return (left, width);
        }

        protected void DrawItem(TextGrid grid, MenuItem item, int column, int row, string text)
        {
            grid.Write(column, row, text);
            if (ReferenceEquals(item, items[selected]))
            {
                grid.Write(column - PointerWidth, row, Pointer);
            }
        }
    }
}

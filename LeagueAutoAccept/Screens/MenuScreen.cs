using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>A vertical list of items, with the selected item's description below it.</summary>
    internal class MenuScreen : IScreen
    {
        protected const string Pointer = "->";
        protected const int PointerWidth = 3;

        private const int MinimumRowWidth = 44;

        private readonly IReadOnlyList<MenuItem> items;
        private readonly int rowsAboveCenter;
        private int selected;

        /// <param name="rowsAboveCenter">How far above the middle of the window the first item goes.</param>
        public MenuScreen(IReadOnlyList<MenuItem> items, int rowsAboveCenter)
        {
            this.items = items;
            this.rowsAboveCenter = rowsAboveCenter;
        }

        internal IReadOnlyList<MenuItem> Items => items;

        public virtual IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);

            // Moves up in a low window, by the same amount whichever item is selected
            int descriptionHeight = items.Max(item => DescriptionOf(item, size.Width).Count);
            int height = items.Count + (descriptionHeight == 0 ? 0 : 1 + descriptionHeight);
            int top = Math.Clamp(size.Height - height, 0, Math.Max(0, grid.CenterRow - rowsAboveCenter));
            DrawRows(grid, items, top);

            List<string> description = DescriptionOf(items[selected], size.Width);
            int row = Math.Min(top + items.Count + 2, size.Height - descriptionHeight);
            foreach (string line in description)
            {
                grid.WriteCentered(row++, line);
            }
            return grid;
        }

        private static List<string> DescriptionOf(MenuItem item, int width)
        {
            return item.DescriptionKeys.SelectMany(key => TextGrid.Wrap(Strings.Get(key), width - 2)).ToList();
        }

        public virtual void HandleKey(ConsoleKeyInfo key, ScreenHost host)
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
        protected (int Left, int Width) DrawRows(TextGrid grid, IEnumerable<MenuItem> rows, int top)
        {
            int width = WidthFor(rows);
            int left = (grid.Size.Width - width) / 2;
            foreach (MenuItem item in rows)
            {
                grid.WriteDotted(left, top, width, item.Label(), item.Value(), Theme.Label(IsSelected(item)), item.ValueStyle());
                DrawPointer(grid, item, left, top);
                top++;
            }
            return (left, width);
        }

        /// <summary>The width at which every label and the room kept for its value fit.</summary>
        private static int WidthFor(IEnumerable<MenuItem> rows)
        {
            int width = rows.Max(item => item.Label().Length + TextGrid.DotsWidth + item.ValueWidth());

            // An even width, so that the rows stay centered in the default window
            return Math.Max(MinimumRowWidth, width + width % 2);
        }

        protected void DrawButton(TextGrid grid, MenuItem item, int column, int row)
        {
            grid.Write(column, row, item.Label(), Theme.Label(IsSelected(item)));
            DrawPointer(grid, item, column, row);
        }

        private void DrawPointer(TextGrid grid, MenuItem item, int column, int row)
        {
            if (IsSelected(item))
            {
                grid.Write(column - PointerWidth, row, Pointer, Theme.Pointer);
            }
        }

        protected bool IsSelected(MenuItem item) => ReferenceEquals(item, items[selected]);

        protected void Select(int index) => selected = Math.Clamp(index, 0, items.Count - 1);

        protected int SelectedIndex => selected;
    }
}

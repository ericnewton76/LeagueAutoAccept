using System;
using System.Collections.Generic;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Config = LeagueAutoAccept.Settings.SettingsStore;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The chat messages in pages, followed by a row that adds a new one.</summary>
    internal sealed class ChatListScreen : IScreen
    {
        private const int TopRow = 1;
        private const int PointerColumn = 2;
        private const int TextColumn = 5;

        // Position among all rows of all pages, so it is also the index of the message
        private int selected;
        private int rowsPerPage = 1;

        public ScreenPosition? Caret => null;

        private static int RowCount => Config.Current.ChatMessages.Count + 1;

        public void Open(ScreenHost host)
        {
            // Keys can arrive before the first draw, which corrects this for any later size
            rowsPerPage = RowsFor(host.Size);
            host.Push(this);
        }

        public IRenderable Render(Size size)
        {
            rowsPerPage = RowsFor(size);
            // The editor may have deleted a message
            selected = Math.Min(selected, RowCount - 1);

            var grid = new TextGrid(size);
            List<string> messages = Config.Current.ChatMessages;
            int page = selected / rowsPerPage;
            int first = page * rowsPerPage;
            int end = Math.Min(RowCount, first + rowsPerPage);
            for (int i = first; i < end; i++)
            {
                int row = TopRow + i - first;
                if (i == selected)
                {
                    grid.Write(PointerColumn, row, "->", Theme.Pointer);
                }
                string text = i < messages.Count ? Fit(messages[i], size.Width - TextColumn * 2) : Strings.Get("new_message");
                Style style = i < messages.Count ? Theme.Label(i == selected) : Theme.On;
                grid.Write(TextColumn, row, text, style);
            }

            int pages = (RowCount + rowsPerPage - 1) / rowsPerPage;
            if (pages > 1)
            {
                int row = size.Height - 2;
                grid.WriteCentered(row, Strings.Get("current_page") + (page + 1) + " / " + pages, Theme.Muted);
                grid.Write(TextColumn, row, Strings.Get("previous_page"), Theme.Muted);
                grid.Write(size.Width - 17, row, Strings.Get("next_page"), Theme.Muted);
            }
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    MoveTo(selected - 1);
                    break;
                case ConsoleKey.DownArrow:
                    MoveTo(selected + 1);
                    break;
                case ConsoleKey.LeftArrow:
                    MoveTo((selected / rowsPerPage - 1) * rowsPerPage);
                    break;
                case ConsoleKey.RightArrow:
                    MoveTo((selected / rowsPerPage + 1) * rowsPerPage);
                    break;
                case ConsoleKey.Enter:
                    host.Push(new ChatEditScreen(selected));
                    break;
                case ConsoleKey.Escape:
                    host.Back();
                    break;
            }
        }

        // The rows left after an empty one at the top, and three at the bottom for the page number
        private static int RowsFor(Size size) => Math.Max(1, size.Height - 4);

        private void MoveTo(int target)
        {
            if (target >= 0 && target < RowCount)
            {
                selected = target;
            }
        }

        private static string Fit(string message, int width)
        {
            return message.Length <= width ? message : message.Substring(0, width - 3) + "...";
        }
    }
}

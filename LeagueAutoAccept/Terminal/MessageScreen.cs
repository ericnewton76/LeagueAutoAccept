using System;
using System.Collections.Generic;
using System.Linq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>Lines of text in the middle of the window, with buttons below them if there is something to answer.</summary>
    internal sealed class MessageScreen : IScreen
    {
        private const string Pointer = "->";
        private const int PointerWidth = 3;

        private readonly Func<IReadOnlyList<string>> getLines;
        private readonly Action<ScreenHost, DialogResult> answered;
        private bool noSelected;

        /// <param name="getLines">Called for each draw, so that the text follows the language.</param>
        /// <param name="answered">Runs on the UI thread. Closing the message is up to it.</param>
        public MessageScreen(Func<IReadOnlyList<string>> getLines, MessageBoxButtons buttons = MessageBoxButtons.None,
            Action<ScreenHost, DialogResult> answered = null)
        {
            this.getLines = getLines ?? throw new ArgumentNullException(nameof(getLines));
            if (buttons != MessageBoxButtons.None)
            {
                ArgumentNullException.ThrowIfNull(answered);
            }
            this.answered = answered;
            Buttons = buttons;
        }

        public MessageBoxButtons Buttons { get; }

        public Style TextStyle { get; init; } = Theme.Notice;

        /// <summary>What Escape does in a message without buttons, or null for nothing.</summary>
        public Action<ScreenHost> Escaped { get; init; }

        /// <summary>Shown on the OK button, or null if the message stays until it's answered.</summary>
        public int? SecondsLeft { get; set; }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            List<string> lines = getLines().SelectMany(line => TextGrid.Wrap(line, Math.Max(1, size.Width))).ToList();
            int height = lines.Count + (Buttons == MessageBoxButtons.None ? 0 : 2);
            int top = Math.Max(0, grid.CenterRow - height / 2);
            for (int i = 0; i < lines.Count; i++)
            {
                grid.WriteCentered(top + i, lines[i], TextStyle);
            }

            // Visible even if the text is too long
            DrawButtons(grid, Math.Min(top + height, size.Height) - 1);
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (Buttons)
            {
                case MessageBoxButtons.None when key.Key == ConsoleKey.Escape:
                    Escaped?.Invoke(host);
                    break;
                case MessageBoxButtons.OK when key.Key is ConsoleKey.Enter or ConsoleKey.Escape:
                    answered(host, DialogResult.OK);
                    break;
                case MessageBoxButtons.YesNo:
                    HandleYesNo(key, host);
                    break;
            }
        }

        private void HandleYesNo(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.LeftArrow:
                case ConsoleKey.UpArrow:
                    noSelected = false;
                    break;
                case ConsoleKey.RightArrow:
                case ConsoleKey.DownArrow:
                    noSelected = true;
                    break;
                case ConsoleKey.Enter:
                    answered(host, noSelected ? DialogResult.No : DialogResult.Yes);
                    break;
                case ConsoleKey.Escape:
                    answered(host, DialogResult.No);
                    break;
                default:
                    if (IsAnswer(key.KeyChar, "button_yes_key", 'Y'))
                    {
                        answered(host, DialogResult.Yes);
                    }
                    else if (IsAnswer(key.KeyChar, "button_no_key", 'N'))
                    {
                        answered(host, DialogResult.No);
                    }
                    break;
            }
        }

        private void DrawButtons(TextGrid grid, int row)
        {
            switch (Buttons)
            {
                case MessageBoxButtons.OK:
                    string label = Strings.Get("button_ok") + (SecondsLeft == null ? "" : $" ({SecondsLeft})");
                    DrawButton(grid, (grid.Size.Width - label.Length) / 2, row, label, isSelected: true);
                    break;
                case MessageBoxButtons.YesNo:
                    DrawButton(grid, grid.CenterColumn - 16, row, LabelOf("button_yes", "button_yes_key"), noSelected == false);
                    DrawButton(grid, grid.CenterColumn + 10, row, LabelOf("button_no", "button_no_key"), noSelected);
                    break;
            }
        }

        private static void DrawButton(TextGrid grid, int column, int row, string label, bool isSelected)
        {
            grid.Write(column, row, label, Theme.Label(isSelected));
            if (isSelected)
            {
                grid.Write(column - PointerWidth, row, Pointer, Theme.Pointer);
            }
        }

        private static string LabelOf(string answerKey, string letterKey) => $"{Strings.Get(answerKey)} ({Strings.Get(letterKey)})";

        // The English letters work in every language
        private static bool IsAnswer(char typed, string letterKey, char englishLetter)
        {
            char letter = char.ToUpperInvariant(typed);
            return letter == englishLetter || letter.ToString() == Strings.Get(letterKey);
        }
    }
}

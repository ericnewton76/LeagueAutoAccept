using System;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Config = LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.Screens
{
    /// <summary>Edits one chat message, or a new one if there is none at the index.</summary>
    internal sealed class ChatEditScreen : IScreen
    {
        private const int MaximumLength = 200;
        private const int LineLength = 100;
        private const int PointerWidth = 3;

        // Start of each button, counted from the start of the first
        private static readonly int[] ButtonColumns = { 0, 14, 29 };
        private static readonly string[] ButtonKeys = { "save_button", "delete_button", "cancel_button" };

        private readonly int index;
        private string text;
        private int selected;

        public ChatEditScreen(int index)
        {
            this.index = index;
            text = index < Config.chatMessages.Count ? Config.chatMessages[index] : "";
        }

        public ScreenPosition? Caret { get; private set; }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            int top = grid.CenterRow - 2;

            string firstLine = text.Substring(0, Math.Min(LineLength, text.Length));
            string secondLine = text.Substring(firstLine.Length);
            grid.WriteCentered(top, firstLine, Theme.Value);
            grid.WriteCentered(top + 1, secondLine, Theme.Value);

            string lastLine = secondLine.Length > 0 ? secondLine : firstLine;
            Caret = new ScreenPosition(
                (size.Width - lastLine.Length) / 2 + lastLine.Length,
                secondLine.Length > 0 ? top + 1 : top);

            int left = (size.Width - ButtonColumns[^1] - Strings.Get(ButtonKeys[^1]).Length) / 2;
            for (int i = 0; i < ButtonKeys.Length; i++)
            {
                grid.Write(left + ButtonColumns[i], top + 3, Strings.Get(ButtonKeys[i]), Theme.Label(i == selected));
            }
            grid.Write(left + ButtonColumns[selected] - PointerWidth, top + 3, "->", Theme.Pointer);
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.LeftArrow:
                case ConsoleKey.UpArrow:
                    selected = Math.Max(0, selected - 1);
                    break;
                case ConsoleKey.RightArrow:
                case ConsoleKey.DownArrow:
                    selected = Math.Min(ButtonKeys.Length - 1, selected + 1);
                    break;
                case ConsoleKey.Enter:
                    PressButton();
                    host.Back();
                    break;
                case ConsoleKey.Escape:
                    host.Back();
                    break;
                case ConsoleKey.Backspace:
                    if (text.Length > 0)
                    {
                        text = text.Substring(0, text.Length - 1);
                    }
                    break;
                default:
                    if (CanType(key.KeyChar) && text.Length < MaximumLength)
                    {
                        text += key.KeyChar;
                    }
                    break;
            }
        }

        // Keys such as F1, Home or Tab don't type anything visible, and the separator would split
        // the message in two when the settings are loaded again
        private static bool CanType(char character)
        {
            return char.IsControl(character) == false && character != Config.ChatMessageSeparator;
        }

        private void PressButton()
        {
            switch (selected)
            {
                case 0 when text.Length > 0:
                    Config.saveChatMessage(index, text);
                    break;
                case 0:
                case 1:
                    Config.deleteChatMessage(index);
                    break;
            }
        }
    }
}

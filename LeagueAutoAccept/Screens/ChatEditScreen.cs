using System;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Config = LeagueAutoAccept.Settings.SettingsStore;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// Edits one chat message, or a new one if there is none at the index. The keys go either to the text
    /// or to the buttons below it. Enter saves while they go to the text.
    /// </summary>
    internal sealed class ChatEditScreen : IScreen
    {
        private const int MaximumLength = 200;
        private const int LongestLine = 100;
        private const int PointerWidth = 3;
        private const int SaveButton = 0;
        private const int DeleteButton = 1;
        private const string KeysSeparator = " · ";

        // Start of each button, counted from the start of the first
        private static readonly int[] ButtonColumns = { 0, 14, 29 };
        private static readonly string[] ButtonKeys = { "button_save", "button_delete", "button_cancel" };

        // Translation keys of what the keyboard keys do, for each row at the bottom of the window
        private static readonly string[][] KeysExplanation =
        {
            new[] { "keys_move", "keys_move_by_word", "keys_select" },
            new[] { "keys_select_all", "keys_undo", "keys_redo" },
            new[] { "keys_save", "keys_delete" },
            new[] { "keys_buttons", "keys_go_back" }
        };

        private readonly int index;
        private readonly TextEditor editor;
        private int lineLength = LongestLine;
        private bool isOnButtons;
        private int selected;

        public ChatEditScreen(int index)
        {
            this.index = index;
            editor = new TextEditor(index < Config.Current.ChatMessages.Count ? Config.Current.ChatMessages[index] : "", MaximumLength);
        }

        public ScreenPosition? Caret { get; private set; }

        private int LastLine => Math.Max(0, editor.Text.Length - 1) / lineLength;

        // After a full last line, the caret stays at the end of it
        private int CaretLine => Math.Min(editor.Caret / lineLength, LastLine);

        private int CaretColumn => editor.Caret - CaretLine * lineLength;

        public IRenderable Render(Size size)
        {
            lineLength = Math.Min(LongestLine, size.Width - 2);

            var grid = new TextGrid(size);
            int top = grid.CenterRow - 2;
            grid.WriteCentered(top - 2, editor.Text.Length + " / " + MaximumLength, Theme.Muted);

            int textLeft = (size.Width - Math.Min(lineLength, editor.Text.Length)) / 2;
            for (int i = 0; i < editor.Text.Length; i++)
            {
                bool isSelected = i >= editor.SelectionStart && i < editor.SelectionStart + editor.SelectionLength;
                grid.Write(textLeft + i % lineLength, top + i / lineLength, editor.Text[i].ToString(), isSelected ? Theme.SelectedText : Theme.Value);
            }
            Caret = isOnButtons ? null : new ScreenPosition(textLeft + CaretColumn, top + CaretLine);

            // In the same place however much is typed
            int buttonRow = top + (MaximumLength + lineLength - 1) / lineLength + 1;

            int left = (size.Width - ButtonColumns[^1] - Strings.Get(ButtonKeys[^1]).Length) / 2;
            for (int i = 0; i < ButtonKeys.Length; i++)
            {
                grid.Write(left + ButtonColumns[i], buttonRow, Strings.Get(ButtonKeys[i]), Theme.Label(isOnButtons && i == selected));
            }
            grid.Write(left + ButtonColumns[selected] - PointerWidth, buttonRow, "->", isOnButtons ? Theme.Pointer : Theme.Muted);

            for (int i = 0; i < KeysExplanation.Length; i++)
            {
                string keys = string.Join(KeysSeparator, KeysExplanation[i].Select(Strings.Get));
                grid.WriteCentered(size.Height - KeysExplanation.Length + i, keys, Theme.Muted);
            }
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            bool isShift = key.Modifiers.HasFlag(ConsoleModifiers.Shift);
            bool isControl = TextEditor.IsControl(key);
            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    PressButton(selected);
                    host.Back();
                    break;
                case ConsoleKey.S when isControl:
                    PressButton(SaveButton);
                    host.Back();
                    break;
                case ConsoleKey.D when isControl:
                    PressButton(DeleteButton);
                    host.Back();
                    break;
                case ConsoleKey.Escape:
                    host.Back();
                    break;
                case ConsoleKey.Tab:
                    MoveFocus(isShift ? -1 : 1);
                    break;
                case ConsoleKey.LeftArrow when isOnButtons:
                    selected = Math.Max(0, selected - 1);
                    break;
                case ConsoleKey.RightArrow when isOnButtons:
                    selected = Math.Min(ButtonKeys.Length - 1, selected + 1);
                    break;
                case ConsoleKey.UpArrow when isOnButtons:
                    FocusText();
                    break;
                case ConsoleKey.DownArrow when isOnButtons:
                    break;
                case ConsoleKey.UpArrow:
                    editor.MoveTo(CaretLine == 0 ? 0 : (CaretLine - 1) * lineLength + Math.Min(CaretColumn, lineLength - 1), isShift);
                    break;
                case ConsoleKey.DownArrow when CaretLine < LastLine || isShift:
                    editor.MoveTo(CaretLine == LastLine ? editor.Text.Length : (CaretLine + 1) * lineLength + CaretColumn, isShift);
                    break;
                case ConsoleKey.DownArrow:
                    isOnButtons = true;
                    break;
                default:
                    // Typing goes to the text, also from the buttons
                    if (editor.HandleKey(key))
                    {
                        FocusText();
                    }
                    break;
            }
        }

        /// <summary>Goes around the text and the buttons.</summary>
        private void MoveFocus(int offset)
        {
            int stops = ButtonKeys.Length + 1;
            int current = isOnButtons ? selected + 1 : 0;
            int next = (current + offset + stops) % stops;
            isOnButtons = next > 0;
            selected = Math.Max(0, next - 1);
        }

        private void FocusText()
        {
            isOnButtons = false;
            // What Enter does from the text
            selected = SaveButton;
        }

        private void PressButton(int button)
        {
            switch (button)
            {
                case SaveButton when editor.Text.Length > 0:
                    Config.saveChatMessage(index, editor.Text);
                    break;
                case SaveButton:
                case DeleteButton:
                    Config.deleteChatMessage(index);
                    break;
            }
        }
    }
}

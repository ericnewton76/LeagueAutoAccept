using System;
using LeagueAutoAccept.Terminal;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public sealed class TextEditorTests
    {
        private const ConsoleModifiers None = ConsoleModifiers.None;
        private const ConsoleModifiers Shift = ConsoleModifiers.Shift;
        private const ConsoleModifiers Control = ConsoleModifiers.Control;

        private static bool Press(TextEditor editor, ConsoleKey key, ConsoleModifiers modifiers = None, char character = '\0')
        {
            return editor.HandleKey(new ConsoleKeyInfo(character, key, modifiers.HasFlag(Shift), modifiers.HasFlag(ConsoleModifiers.Alt), modifiers.HasFlag(Control)));
        }

        private static void Type(TextEditor editor, string text)
        {
            foreach (char character in text)
            {
                Press(editor, ConsoleKey.NoName, None, character);
            }
        }

        /// <summary>Creates an editor for a text in which | is the caret.</summary>
        private static TextEditor Create(string marked, int maximumLength = 50)
        {
            var editor = new TextEditor(marked.Replace("|", ""), maximumLength);
            editor.MoveTo(marked.IndexOf('|'), false);
            return editor;
        }

        private static string Marked(TextEditor editor) => editor.Text.Insert(editor.Caret, "|");

        private static string Selected(TextEditor editor) => editor.Text.Substring(editor.SelectionStart, editor.SelectionLength);

        [Theory]
        [InlineData("ab|c", ConsoleKey.LeftArrow, None, "a|bc")]
        [InlineData("ab|c", ConsoleKey.RightArrow, None, "abc|")]
        [InlineData("|abc", ConsoleKey.LeftArrow, None, "|abc")]
        [InlineData("abc|", ConsoleKey.RightArrow, None, "abc|")]
        [InlineData("ab|c", ConsoleKey.Home, None, "|abc")]
        [InlineData("ab|c", ConsoleKey.End, None, "abc|")]
        [InlineData("one two  |", ConsoleKey.LeftArrow, Control, "one |two  ")]
        [InlineData("one t|wo", ConsoleKey.LeftArrow, Control, "one |two")]
        [InlineData("o|ne  two", ConsoleKey.RightArrow, Control, "one  |two")]
        [InlineData("one t|wo", ConsoleKey.RightArrow, Control, "one two|")]
        [InlineData("a😀|b", ConsoleKey.LeftArrow, None, "a|😀b")]
        [InlineData("a|😀b", ConsoleKey.RightArrow, None, "a😀|b")]
        [InlineData("ab|c", ConsoleKey.Backspace, None, "a|c")]
        [InlineData("|abc", ConsoleKey.Backspace, None, "|abc")]
        [InlineData("a|bc", ConsoleKey.Delete, None, "a|c")]
        [InlineData("abc|", ConsoleKey.Delete, None, "abc|")]
        [InlineData("one two| three", ConsoleKey.Backspace, Control, "one | three")]
        [InlineData("one |two three", ConsoleKey.Delete, Control, "one |three")]
        [InlineData("a😀|b", ConsoleKey.Backspace, None, "a|b")]
        public void WhenAKeyIsPressed_ThenTheTextAndCaretChange(string before, ConsoleKey key, ConsoleModifiers modifiers, string after)
        {
            TextEditor editor = Create(before);
            Assert.True(Press(editor, key, modifiers));
            Assert.Equal(after, Marked(editor));
        }

        [Fact]
        public void WhenTypingInTheMiddle_ThenTheTextIsInsertedThere()
        {
            TextEditor editor = Create("a|d");
            Type(editor, "bc");
            Assert.Equal("abc|d", Marked(editor));
        }

        [Theory]
        [InlineData(ConsoleKey.LeftArrow, Shift, "t")]
        [InlineData(ConsoleKey.RightArrow, Shift, "w")]
        [InlineData(ConsoleKey.LeftArrow, Shift | Control, "t")]
        [InlineData(ConsoleKey.RightArrow, Shift | Control, "wo ")]
        [InlineData(ConsoleKey.Home, Shift, "one t")]
        [InlineData(ConsoleKey.End, Shift, "wo three")]
        [InlineData(ConsoleKey.A, Control, "one two three")]
        public void WhenTextIsSelected_ThenTypingReplacesItAndDeletingRemovesIt(ConsoleKey key, ConsoleModifiers modifiers, string selected)
        {
            TextEditor typed = Create("one t|wo three");
            Press(typed, key, modifiers);
            Assert.Equal(selected, Selected(typed));
            int start = typed.SelectionStart;
            string rest = typed.Text.Remove(start, selected.Length);
            Type(typed, "X");
            Assert.Equal(rest.Insert(start, "X|"), Marked(typed));

            TextEditor deleted = Create("one t|wo three");
            Press(deleted, key, modifiers);
            Press(deleted, ConsoleKey.Delete);
            Assert.Equal(rest.Insert(start, "|"), Marked(deleted));
        }

        [Theory]
        [InlineData(ConsoleKey.LeftArrow, "a|bcd")]
        [InlineData(ConsoleKey.RightArrow, "abc|d")]
        public void WhenTheCaretMovesWithoutShift_ThenItGoesToThatEndOfTheSelection(ConsoleKey key, string after)
        {
            TextEditor editor = Create("a|bcd");
            Press(editor, ConsoleKey.RightArrow, Shift);
            Press(editor, ConsoleKey.RightArrow, Shift);
            Press(editor, key);
            Assert.Equal(after, Marked(editor));
            Assert.Equal(0, editor.SelectionLength);
        }

        [Fact]
        public void WhenTypingIsUndone_ThenItGoesBackAWordAtATimeAndCanBeRedone()
        {
            TextEditor editor = Create("|");
            Type(editor, "one two");
            Press(editor, ConsoleKey.Z, Control);
            Assert.Equal("one|", Marked(editor));
            Press(editor, ConsoleKey.Z, Control);
            Press(editor, ConsoleKey.Z, Control);
            Assert.Equal("|", Marked(editor));

            Press(editor, ConsoleKey.Y, Control);
            Assert.Equal("one|", Marked(editor));
            Press(editor, ConsoleKey.Z, Control | Shift);
            Assert.Equal("one two|", Marked(editor));
        }

        [Fact]
        public void WhenSomethingIsTypedAfterUndo_ThenThereIsNothingToRedo()
        {
            TextEditor editor = Create("|");
            Type(editor, "a");
            Press(editor, ConsoleKey.Z, Control);
            Type(editor, "b");
            Press(editor, ConsoleKey.Y, Control);
            Assert.Equal("b|", Marked(editor));
        }

        [Fact]
        public void WhenADeletedSelectionIsUndone_ThenItIsSelectedAgain()
        {
            TextEditor editor = Create("one |two");
            Press(editor, ConsoleKey.End, Shift);
            Press(editor, ConsoleKey.Backspace);
            Press(editor, ConsoleKey.Z, Control);
            Assert.Equal("one two", editor.Text);
            Assert.Equal("two", Selected(editor));
        }

        [Fact]
        public void WhenTheTextIsFull_ThenTypingOnlyReplacesTheSelection()
        {
            TextEditor editor = Create("ab|c", 3);
            Type(editor, "X");
            Assert.Equal("ab|c", Marked(editor));
            Press(editor, ConsoleKey.LeftArrow, Shift);
            Type(editor, "X");
            Assert.Equal("aX|c", Marked(editor));
        }

        [Fact]
        public void WhenAltGrTypesACharacter_ThenItIsNotTakenForAShortcut()
        {
            TextEditor editor = Create("a|");
            Press(editor, ConsoleKey.Z, Control | ConsoleModifiers.Alt, 'ż');
            Assert.Equal("aż|", Marked(editor));
        }

        [Theory]
        [InlineData(ConsoleKey.F1, None, '\0')]
        [InlineData(ConsoleKey.Tab, None, '\t')]
        [InlineData(ConsoleKey.B, Control, '\x02')]
        public void WhenAKeyDoesNotEditText_ThenItIsNotHandled(ConsoleKey key, ConsoleModifiers modifiers, char character)
        {
            TextEditor editor = Create("a|");
            Assert.False(Press(editor, key, modifiers, character));
            Assert.Equal("a|", Marked(editor));
        }
    }
}

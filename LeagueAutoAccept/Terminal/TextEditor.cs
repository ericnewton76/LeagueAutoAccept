using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>A text with a caret, a selection and undo, and the keys that edit it. Doesn't draw anything.</summary>
    internal sealed class TextEditor
    {
        private readonly int maximumLength;
        private readonly Stack<Snapshot> undo = new();
        private readonly Stack<Snapshot> redo = new();

        // The other end of the selection, or the same as the caret if nothing is selected
        private int anchor;
        private EditKind lastEdit;

        public TextEditor(string text, int maximumLength)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            this.maximumLength = maximumLength;
            Caret = text.Length;
            anchor = Caret;
        }

        private enum EditKind
        {
            None,
            Type,
            Delete
        }

        public string Text { get; private set; }

        /// <summary>Index of the character that the caret is in front of.</summary>
        public int Caret { get; private set; }

        public int SelectionStart => Math.Min(anchor, Caret);

        public int SelectionLength => Math.Abs(anchor - Caret);

        private int SelectionEnd => Math.Max(anchor, Caret);

        /// <summary>Whether Ctrl is held. Not for AltGr, which arrives as Ctrl+Alt and types characters such as @.</summary>
        public static bool IsControl(ConsoleKeyInfo key)
        {
            return key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Modifiers.HasFlag(ConsoleModifiers.Alt) == false;
        }

        /// <returns>False if the key has nothing to do with editing text.</returns>
        public bool HandleKey(ConsoleKeyInfo key)
        {
            bool isShift = key.Modifiers.HasFlag(ConsoleModifiers.Shift);
            bool isControl = IsControl(key);

            switch (key.Key)
            {
                case ConsoleKey.LeftArrow when isControl:
                    MoveTo(PreviousWord(), isShift);
                    return true;
                case ConsoleKey.LeftArrow:
                    MoveTo(SelectionLength > 0 && isShift == false ? SelectionStart : PreviousCharacter(), isShift);
                    return true;
                case ConsoleKey.RightArrow when isControl:
                    MoveTo(NextWord(), isShift);
                    return true;
                case ConsoleKey.RightArrow:
                    MoveTo(SelectionLength > 0 && isShift == false ? SelectionEnd : NextCharacter(), isShift);
                    return true;
                case ConsoleKey.Home:
                    MoveTo(0, isShift);
                    return true;
                case ConsoleKey.End:
                    MoveTo(Text.Length, isShift);
                    return true;
                case ConsoleKey.Backspace:
                    Delete(isControl ? PreviousWord() : PreviousCharacter(), Caret);
                    return true;
                case ConsoleKey.Delete:
                    Delete(Caret, isControl ? NextWord() : NextCharacter());
                    return true;
                case ConsoleKey.A when isControl:
                    MoveTo(0, false);
                    MoveTo(Text.Length, true);
                    return true;
                case ConsoleKey.Z when isControl && isShift:
                case ConsoleKey.Y when isControl:
                    Restore(redo, undo);
                    return true;
                case ConsoleKey.Z when isControl:
                    Restore(undo, redo);
                    return true;
                default:
                    // Keys such as F1 or Tab don't type anything visible
                    if (char.IsControl(key.KeyChar))
                    {
                        return false;
                    }
                    Type(key.KeyChar);
                    return true;
            }
        }

        /// <param name="isSelecting">Whether to select the text on the way, or to end the selection.</param>
        public void MoveTo(int index, bool isSelecting)
        {
            // Never into the middle of a character that is stored as several, such as an emoji
            index = Math.Clamp(index, 0, Text.Length);
            Caret = index == Text.Length ? index : CharacterStarts().Last(start => start <= index);
            if (isSelecting == false)
            {
                anchor = Caret;
            }
            lastEdit = EditKind.None;
        }

        private void Type(char character)
        {
            if (Text.Length - SelectionLength >= maximumLength)
            {
                return;
            }

            // Undo takes back a word at a time
            bool startsWord = char.IsWhiteSpace(character) && Caret > 0 && char.IsWhiteSpace(Text[Caret - 1]) == false;
            Replace(SelectionStart, SelectionEnd, character.ToString(), EditKind.Type, startsWord);
        }

        /// <summary>Deletes the selection, or this range if nothing is selected.</summary>
        private void Delete(int start, int end)
        {
            if (SelectionLength > 0)
            {
                start = SelectionStart;
                end = SelectionEnd;
            }
            if (start < end)
            {
                Replace(start, end, "", EditKind.Delete, false);
            }
        }

        private void Replace(int start, int end, string replacement, EditKind kind, bool isNewStep)
        {
            if (isNewStep || kind != lastEdit || SelectionLength > 0)
            {
                undo.Push(new Snapshot(Text, Caret, anchor));
            }
            redo.Clear();
            lastEdit = kind;

            Text = string.Concat(Text.AsSpan(0, start), replacement, Text.AsSpan(end));
            Caret = start + replacement.Length;
            anchor = Caret;
        }

        private void Restore(Stack<Snapshot> from, Stack<Snapshot> to)
        {
            if (from.TryPop(out Snapshot snapshot))
            {
                to.Push(new Snapshot(Text, Caret, anchor));
                Text = snapshot.Text;
                Caret = snapshot.Caret;
                anchor = snapshot.Anchor;
            }
            lastEdit = EditKind.None;
        }

        private int[] CharacterStarts() => StringInfo.ParseCombiningCharacters(Text);

        private int PreviousCharacter() => CharacterStarts().LastOrDefault(start => start < Caret);

        private int NextCharacter() => CharacterStarts().Where(start => start > Caret).Append(Text.Length).First();

        /// <summary>Start of the word that the caret is in or after.</summary>
        private int PreviousWord()
        {
            int index = Caret;
            while (index > 0 && char.IsWhiteSpace(Text[index - 1]))
            {
                index--;
            }
            while (index > 0 && char.IsWhiteSpace(Text[index - 1]) == false)
            {
                index--;
            }
            return index;
        }

        /// <summary>Start of the word after the one that the caret is in.</summary>
        private int NextWord()
        {
            int index = Caret;
            while (index < Text.Length && char.IsWhiteSpace(Text[index]) == false)
            {
                index++;
            }
            while (index < Text.Length && char.IsWhiteSpace(Text[index]))
            {
                index++;
            }
            return index;
        }

        private readonly record struct Snapshot(string Text, int Caret, int Anchor);
    }
}

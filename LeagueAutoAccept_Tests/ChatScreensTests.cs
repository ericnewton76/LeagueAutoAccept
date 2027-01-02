using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class ChatScreensTests : IDisposable
    {
        // A window 30 rows high shows 26 rows per page
        private readonly GridConsole grid = new(120, 30);
        private readonly ScreenHost host;
        private readonly UiThread ui;

        public ChatScreensTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            Assert.False(SettingsStore.saveSettings);
            host = new ScreenHost(new FakeScreen("root"), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
            ui.ProcessQueue(0);
        }

        public void Dispose()
        {
            SettingsStore.Current.ChatMessages = new List<string>();
            SettingsStore.saveSettings = false;
            File.Delete(TestSettingsFile.Path);
        }

        private string Shown => string.Join('\n', grid.Lines);

        private string PointedAt => grid.Lines.Single(line => line.StartsWith("  ->")).Substring(5).TrimEnd();

        private void Open(params string[] messages)
        {
            SettingsStore.Current.ChatMessages = messages.ToList();
            ui.Post(() => new ChatListScreen().Open(host));
            ui.ProcessQueue(0);
        }

        private void OpenMany(int count) => Open(Enumerable.Range(1, count).Select(i => "Message" + i).ToArray());

        private void Press(ConsoleKey key, int times = 1, char character = '\0')
        {
            for (int i = 0; i < times; i++)
            {
                ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, false, false)));
            }
            ui.ProcessQueue(0);
        }

        private void PressControl(ConsoleKey key, char character, bool alt = false)
        {
            ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, alt, true)));
            ui.ProcessQueue(0);
        }

        private void Type(string text)
        {
            foreach (char character in text)
            {
                Press(ConsoleKey.NoName, character: character);
            }
        }

        private void Resize(int width, int height)
        {
            grid.Resize(width, height);
            ui.ProcessQueue(0);
        }

        [Fact]
        public void WhenTheFirstMessageIsSaved_ThenItIsAddedAndChatTurnsOn()
        {
            Open();
            Assert.Equal("[new message]", PointedAt);
            Press(ConsoleKey.Enter);
            Type("hello");
            Press(ConsoleKey.Spacebar, character: ' ');
            Type("team");
            Press(ConsoleKey.Enter);

            Assert.Equal(new[] { "hello team" }, SettingsStore.Current.ChatMessages);
            Assert.True(SettingsStore.chatMessagesEnabled);
            Assert.Equal("hello team", PointedAt);
        }

        [Fact]
        public void WhenAMessageOnTheSecondPageIsEdited_ThenOnlyThatMessageChanges()
        {
            OpenMany(30);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.DownArrow);
            Assert.Contains("Current page: 2 / 2", Shown);
            Assert.Equal("Message28", PointedAt);

            Press(ConsoleKey.Enter);
            Assert.Contains("Message28", Shown);
            Type("!");
            Press(ConsoleKey.Enter);

            Assert.Equal("Message28!", SettingsStore.Current.ChatMessages[27]);
            Assert.Equal("Message2", SettingsStore.Current.ChatMessages[1]);
            Assert.Equal(30, SettingsStore.Current.ChatMessages.Count);
            Assert.Equal("Message28!", PointedAt);
        }

        [Fact]
        public void WhenAMessageOnTheSecondPageIsDeleted_ThenOnlyThatMessageIsRemoved()
        {
            OpenMany(30);
            Press(ConsoleKey.DownArrow, 27);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal(29, SettingsStore.Current.ChatMessages.Count);
            Assert.DoesNotContain("Message28", SettingsStore.Current.ChatMessages);
        }

        [Fact]
        public void WhenMovingPastEitherEndOfTheList_ThenThePointerStopsThere()
        {
            OpenMany(30);
            Press(ConsoleKey.DownArrow, 100);
            Assert.Equal("[new message]", PointedAt);
            Press(ConsoleKey.RightArrow);
            Assert.Equal("[new message]", PointedAt);
            Press(ConsoleKey.LeftArrow);
            Assert.Equal("Message1", PointedAt);
            Press(ConsoleKey.LeftArrow);
            Press(ConsoleKey.UpArrow);
            Assert.Equal("Message1", PointedAt);
        }

        [Theory]
        [InlineData(25, false)]
        [InlineData(26, true)]
        public void WhenMessagesFillThePage_ThenTheNewMessageRowMovesToTheNextPage(int messages, bool paged)
        {
            OpenMany(messages);
            Assert.Equal(paged, Shown.Contains("Current page: 1 / 2"));
            Assert.Equal(paged == false, Shown.Contains("[new message]"));
        }

        [Fact]
        public void WhenTheWindowIsResized_ThenThePointerStaysOnItsMessage()
        {
            OpenMany(40);
            Press(ConsoleKey.DownArrow, 28);
            Assert.Equal("Message29", PointedAt);
            Resize(140, 40);
            Assert.Equal("Message29", PointedAt);
            Resize(120, 30);
            Assert.Equal("Message29", PointedAt);
        }

        [Fact]
        public void WhenAnEmptiedMessageIsSaved_ThenItIsDeleted()
        {
            Open("ab", "c");
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.Backspace, 3);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "c" }, SettingsStore.Current.ChatMessages);
        }

        [Fact]
        public void WhenTheLastMessageIsDeleted_ThenChatTurnsOff()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Enter);
            Assert.Empty(SettingsStore.Current.ChatMessages);
            Assert.False(SettingsStore.chatMessagesEnabled);
            Assert.Equal("[new message]", PointedAt);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenEditingIsCancelled_ThenNothingChanges(bool escape)
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Type("bc");
            if (escape)
            {
                Press(ConsoleKey.Escape);
            }
            else
            {
                Press(ConsoleKey.DownArrow);
                Press(ConsoleKey.RightArrow, 5);
                Press(ConsoleKey.Enter);
            }
            Assert.Equal(new[] { "a" }, SettingsStore.Current.ChatMessages);
            Assert.Equal("a", PointedAt);

            Press(ConsoleKey.Escape);
            Assert.Contains("root", Shown);
        }

        [Fact]
        public void WhenTypingMoreThan200Characters_ThenTheTextStopsAt200OnTwoLines()
        {
            Open();
            Press(ConsoleKey.Enter);
            Type(new string('a', 100) + new string('b', 101));
            Assert.Contains(grid.Lines, line => line.Trim() == new string('a', 100));
            Assert.Contains(grid.Lines, line => line.Trim() == new string('b', 100));
            Press(ConsoleKey.Enter);
            Assert.Equal(200, SettingsStore.Current.ChatMessages[0].Length);
            Assert.EndsWith("...", PointedAt);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        public void WhenACharacterThatDoesNotBelongInAMessageIsTyped_ThenItIsIgnored(ConsoleKey key, char character)
        {
            Open();
            Press(ConsoleKey.Enter);
            Type("hi");
            Press(key, character: character);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "hi" }, SettingsStore.Current.ChatMessages);
        }

        [Fact]
        public void WhenTheWindowIsResizedWhileEditing_ThenUnsavedTextAndTheChosenButtonAreKept()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Type("bc");
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.RightArrow);
            Resize(140, 40);
            Assert.Contains("abc", Shown);
            Assert.Contains("-> Delete", Shown);
        }

        [Fact]
        public void WhenTheButtonsAreChosen_ThenTheCaretIsHiddenUntilTypingGoesBackToTheText()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Assert.True(grid.CursorVisible);
            Press(ConsoleKey.Tab, 2, '\t');
            Assert.False(grid.CursorVisible);

            Type("b");
            Assert.True(grid.CursorVisible);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "ab" }, SettingsStore.Current.ChatMessages);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        public void WhenCtrlSIsPressed_ThenTheMessageIsSavedWhicheverButtonIsChosen(int tabs)
        {
            Open("a", "c");
            Press(ConsoleKey.Enter);
            Type("b");
            Press(ConsoleKey.Tab, tabs, '\t');
            PressControl(ConsoleKey.S, '\x13');
            Assert.Equal(new[] { "ab", "c" }, SettingsStore.Current.ChatMessages);
            Assert.Equal("ab", PointedAt);
        }

        [Fact]
        public void WhenCtrlDIsPressed_ThenTheMessageIsDeleted()
        {
            Open("a", "c");
            Press(ConsoleKey.Enter);
            Type("b");
            PressControl(ConsoleKey.D, '\x04');
            Assert.Equal(new[] { "c" }, SettingsStore.Current.ChatMessages);
            Assert.Equal("c", PointedAt);
        }

        [Fact]
        public void WhenAltGrTypesACharacterWithSOrD_ThenItIsNotTakenForAShortcut()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            PressControl(ConsoleKey.S, 'ś', alt: true);
            PressControl(ConsoleKey.D, 'đ', alt: true);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "aśđ" }, SettingsStore.Current.ChatMessages);
        }

        [Fact]
        public void WhenTabGoesPastTheLastButton_ThenTheTextIsEditedAgain()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.Tab, 4, '\t');
            Press(ConsoleKey.LeftArrow);
            Type("b");
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "ba" }, SettingsStore.Current.ChatMessages);
        }

        [Fact]
        public void WhenTheCaretMovesInAMessageOfTwoLines_ThenItIsShownWhereTextIsInserted()
        {
            Open(new string('a', 100) + new string('b', 50));
            Press(ConsoleKey.Enter);
            (int column, int row) = grid.CursorPosition;

            Press(ConsoleKey.UpArrow);
            Assert.Equal((column, row - 1), grid.CursorPosition);
            Type("X");
            Assert.Equal('X', grid.Lines[row - 1][column]);
            Press(ConsoleKey.DownArrow);
            Assert.Equal((column + 1, row), grid.CursorPosition);
        }

        [Fact]
        public void WhenTheLastLineIsFull_ThenTheCaretStaysAtItsEnd()
        {
            Open(new string('a', 200));
            Press(ConsoleKey.Enter);
            (int column, int row) = grid.CursorPosition;
            Assert.EndsWith("a", grid.Lines[row].Substring(0, column));

            Press(ConsoleKey.UpArrow);
            Assert.Equal((column - 1, row - 1), grid.CursorPosition);
        }

        [Fact]
        public void WhenMessagesAreSavedToTheFile_ThenTheyAreAJsonArray()
        {
            Open("a");
            SettingsStore.saveSettings = true;
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Type("b|c");
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "a", "b|c" }, SettingsJsonFile.Load(out _).ChatMessages);
        }

        [Fact]
        public void WhenMessagesChangeWhileBeingRead_ThenTheReaderIsNotDisturbed()
        {
            Open("a", "b");
            foreach (string _ in SettingsStore.Current.ChatMessages)
            {
                SettingsStore.saveChatMessage(9, "c");
            }
            Assert.Equal(new[] { "a", "b", "c", "c" }, SettingsStore.Current.ChatMessages);
        }
    }
}

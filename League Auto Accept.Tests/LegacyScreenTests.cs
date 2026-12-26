using System;
using System.Collections.Generic;
using System.Linq;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Xunit;

namespace League_Auto_Accept.Tests
{
    /// <summary>
    /// Covers the to-do bugs fixed in the bridge. These tests must never turn on Settings.saveSettings:
    /// that would write to the real settings file.
    /// </summary>
    [Collection("Static state")]
    public class LegacyScreenTests
    {
        private readonly GridConsole grid = new(120, 30);
        private readonly ScreenHost host;
        private readonly UiThread ui;

        public LegacyScreenTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            Assert.False(Settings.saveSettings);

            Navigation.currentPos = 0;
            Navigation.lastPosMainNav = 0;
            Navigation.currentInput = "";
            UI.currentWindow = "initializing";
            Print.Canvas.Resize(new Size(1, 1));
            Settings.chatMessages = new List<string>();
            Data.champsSorted = Enumerable.Range(1, 30)
                .Select(i => new itemList { name = "Champion" + i, id = i.ToString(), free = true })
                .ToList();

            host = new ScreenHost(new LegacyScreen(), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, LegacyScreen.ClientChanged);
            ui.ProcessQueue(0);
        }

        private string Shown => string.Join('\n', grid.Lines);

        private void Press(ConsoleKey key, char character = '\0')
        {
            ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, false, false)));
            ui.ProcessQueue(0);
        }

        private void Type(string text)
        {
            foreach (char character in text)
            {
                Press(ConsoleKey.NoName, character);
            }
        }

        private void Resize(int width, int height)
        {
            grid.Resize(width, height);
            ui.ProcessQueue(0);
        }

        [Fact]
        public void First_message_is_translated()
        {
            Assert.Contains("Initializing...", Shown);
        }

        [Fact]
        public void Arena_menu_returns_after_the_window_was_too_small()
        {
            ui.Post(UI.arenaMenu);
            Press(ConsoleKey.DownArrow);
            string before = Shown;

            Resize(120, 20);
            Assert.Contains("too small", Shown);
            Press(ConsoleKey.A, 'a');
            Resize(120, 30);

            Assert.Equal(before, Shown);
        }

        [Fact]
        public void Arena_menu_is_drawn_again_for_a_new_size()
        {
            ui.Post(UI.arenaMenu);
            Press(ConsoleKey.DownArrow);

            Resize(140, 40);

            Assert.Equal(1, Navigation.currentPos);
            Assert.Equal("->", grid.Lines[17].Substring(45, 2));
        }

        [Fact]
        public void Message_editor_keeps_unsaved_text_after_a_resize()
        {
            ui.Post(UI.chatMessagesEdit);
            Type("hello");
            Press(ConsoleKey.RightArrow);

            Resize(140, 40);

            Assert.Contains("hello", Shown);
            Assert.Equal("hello", Navigation.currentInput);
            Assert.Equal(1, Navigation.currentPos);
            Assert.True(grid.CursorVisible);
        }

        [Fact]
        public void Picker_keeps_its_filter_after_a_resize()
        {
            ui.Post(UI.champSelector);
            Type("champion2");

            Resize(140, 40);

            Assert.Contains("champion2", grid.Lines[39]);
            Assert.DoesNotContain("Champion1", Shown);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        public void Keys_without_a_character_are_not_typed(ConsoleKey key, char character)
        {
            ui.Post(UI.champSelector);
            Type("ch");
            Press(key, character);
            Assert.Equal("ch", Navigation.currentInput);

            ui.Post(UI.chatMessagesEdit);
            Type("hi");
            Press(key, character);
            Assert.Equal("hi", Navigation.currentInput);
        }

        [Fact]
        public void Client_changes_switch_screens_except_on_the_exit_prompt()
        {
            ui.ClientClosed();
            ui.ProcessQueue(0);
            Assert.Equal("leagueClientIsClosedMessage", UI.currentWindow);

            ui.ClientOpened();
            ui.ProcessQueue(0);
            Assert.Equal("mainScreen", UI.currentWindow);

            Press(ConsoleKey.Escape);
            ui.ClientClosed();
            ui.ProcessQueue(0);
            Assert.Equal("exitMenu", UI.currentWindow);
        }

        [Fact]
        public void Lochel_shows_the_heart()
        {
            ui.Post(UI.champSelector);
            Type("Lochel");
            Assert.Contains("oooo   oooo", Shown);
        }
    }
}

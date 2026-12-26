using System;
using System.Collections.Generic;
using LeagueAutoAccept;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    /// <summary>
    /// Covers the to-do bugs fixed in the screens that still run in the bridge.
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

            Settings.chatMessages = new List<string>();

            host = new ScreenHost(new FakeScreen("root"), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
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
        public void Message_editor_keeps_unsaved_text_after_a_resize()
        {
            ui.Post(() => LegacyScreen.OpenChatMessages(host));
            Press(ConsoleKey.Enter);
            Type("hello");
            Press(ConsoleKey.RightArrow);

            Resize(140, 40);

            Assert.Contains("hello", Shown);
            Assert.Equal("hello", Navigation.currentInput);
            Assert.Equal(1, Navigation.currentPos);
            Assert.True(grid.CursorVisible);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        public void Keys_without_a_character_are_not_typed(ConsoleKey key, char character)
        {
            ui.Post(() => LegacyScreen.OpenChatMessages(host));
            Press(ConsoleKey.Enter);
            Type("hi");
            Press(key, character);
            Assert.Equal("hi", Navigation.currentInput);
        }
    }
}

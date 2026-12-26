using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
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
            Assert.False(Settings.saveSettings);
            host = new ScreenHost(new FakeScreen("root"), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
            ui.ProcessQueue(0);
        }

        public void Dispose()
        {
            Settings.chatMessages = new List<string>();
            Settings.chatMessagesEnabled = false;
            Settings.saveSettings = false;
            File.Delete(TestSettingsFile.Path);
        }

        private string Shown => string.Join('\n', grid.Lines);

        private string PointedAt => grid.Lines.Single(line => line.StartsWith("  ->")).Substring(5).TrimEnd();

        private void Open(params string[] messages)
        {
            Settings.chatMessages = messages.ToList();
            Settings.chatMessagesEnabled = messages.Length > 0;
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
        public void When_the_first_message_is_saved_Then_it_is_added_and_chat_turns_on()
        {
            Open();
            Assert.Equal("[new message]", PointedAt);
            Press(ConsoleKey.Enter);
            Type("hello");
            Press(ConsoleKey.Enter);

            Assert.Equal(new[] { "hello" }, Settings.chatMessages);
            Assert.True(Settings.chatMessagesEnabled);
            Assert.Equal("hello", PointedAt);
        }

        [Fact]
        public void When_a_message_on_the_second_page_is_edited_Then_only_that_message_changes()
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

            Assert.Equal("Message28!", Settings.chatMessages[27]);
            Assert.Equal("Message2", Settings.chatMessages[1]);
            Assert.Equal(30, Settings.chatMessages.Count);
            Assert.Equal("Message28!", PointedAt);
        }

        [Fact]
        public void When_a_message_on_the_second_page_is_deleted_Then_only_that_message_is_removed()
        {
            OpenMany(30);
            Press(ConsoleKey.DownArrow, 27);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal(29, Settings.chatMessages.Count);
            Assert.DoesNotContain("Message28", Settings.chatMessages);
        }

        [Fact]
        public void When_moving_past_either_end_of_the_list_Then_the_pointer_stops_there()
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
        public void When_messages_fill_the_page_Then_the_new_message_row_moves_to_the_next_page(int messages, bool paged)
        {
            OpenMany(messages);
            Assert.Equal(paged, Shown.Contains("Current page: 1 / 2"));
            Assert.Equal(paged == false, Shown.Contains("[new message]"));
        }

        [Fact]
        public void When_the_window_is_resized_Then_the_pointer_stays_on_its_message()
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
        public void When_an_emptied_message_is_saved_Then_it_is_deleted()
        {
            Open("ab", "c");
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.Backspace, 3);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "c" }, Settings.chatMessages);
        }

        [Fact]
        public void When_the_last_message_is_deleted_Then_chat_turns_off()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.Empty(Settings.chatMessages);
            Assert.False(Settings.chatMessagesEnabled);
            Assert.Equal("[new message]", PointedAt);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void When_editing_is_cancelled_Then_nothing_changes(bool escape)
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
                Press(ConsoleKey.RightArrow, 5);
                Press(ConsoleKey.Enter);
            }
            Assert.Equal(new[] { "a" }, Settings.chatMessages);
            Assert.Equal("a", PointedAt);

            Press(ConsoleKey.Escape);
            Assert.Contains("root", Shown);
        }

        [Fact]
        public void When_typing_more_than_200_characters_Then_the_text_stops_at_200_on_two_lines()
        {
            Open();
            Press(ConsoleKey.Enter);
            Type(new string('a', 100) + new string('b', 101));
            Assert.Contains(grid.Lines, line => line.Trim() == new string('a', 100));
            Assert.Contains(grid.Lines, line => line.Trim() == new string('b', 100));
            Press(ConsoleKey.Enter);
            Assert.Equal(200, Settings.chatMessages[0].Length);
            Assert.EndsWith("...", PointedAt);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        [InlineData(ConsoleKey.NoName, '|')]
        public void When_a_character_that_does_not_belong_in_a_message_is_typed_Then_it_is_ignored(ConsoleKey key, char character)
        {
            Open();
            Press(ConsoleKey.Enter);
            Type("hi");
            Press(key, character: character);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "hi" }, Settings.chatMessages);
        }

        [Fact]
        public void When_the_window_is_resized_while_editing_Then_unsaved_text_and_the_chosen_button_are_kept()
        {
            Open("a");
            Press(ConsoleKey.Enter);
            Type("bc");
            Press(ConsoleKey.RightArrow);
            Resize(140, 40);
            Assert.Contains("abc", Shown);
            Assert.Contains("-> Delete", Shown);
            Assert.True(grid.CursorVisible);
        }

        [Fact]
        public void When_messages_are_saved_to_the_file_Then_the_format_is_unchanged()
        {
            Open("a");
            Settings.saveSettings = true;
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Type("b");
            Press(ConsoleKey.Enter);
            Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes("a|b")), File.ReadAllText(TestSettingsFile.Path));
        }

        [Fact]
        public void When_messages_change_while_being_read_Then_the_reader_is_not_disturbed()
        {
            Open("a", "b");
            foreach (string _ in Settings.chatMessages)
            {
                Settings.saveChatMessage(9, "c");
            }
            Assert.Equal(new[] { "a", "b", "c", "c" }, Settings.chatMessages);
        }
    }
}

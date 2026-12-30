using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LeagueAutoAccept;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    internal sealed class FakeScreen : IScreen
    {
        private readonly string name;

        public FakeScreen(string name)
        {
            this.name = name;
        }

        public List<ConsoleKey> Keys { get; } = new();
        public Action<ConsoleKeyInfo> OnKey { get; set; } = _ => { };
        public ScreenPosition? Caret => new ScreenPosition(1, 0);

        public IRenderable Render(Size size) => new Text(name);

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            Keys.Add(key.Key);
            OnKey(key);
        }
    }

    // Shares a collection with LegacyScreenTests because Strings is static
    [Collection("Static state")]
    public class ScreenHostTests
    {
        private static readonly Size Minimum = new(20, 5);

        private readonly FakeScreen root = new("root");
        private readonly GridConsole grid = new(40, 10);
        private readonly ScreenHost host;
        private readonly UiThread ui;
        private readonly List<bool> clientChanges = new();

        public ScreenHostTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            host = new ScreenHost(root, () => Minimum);
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, clientChanges.Add);
        }

        private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

        private static void RunOnOtherThread(Action action)
        {
            var thread = new Thread(() => action());
            thread.Start();
            thread.Join();
        }

        private string Shown => string.Join('\n', grid.Lines.Select(line => line.Trim()).Where(line => line != ""));

        [Fact]
        public void Back_returns_to_the_same_screen_and_keeps_the_first()
        {
            var second = new FakeScreen("second");
            host.Push(second);
            Assert.Same(second, host.Current);

            host.Back();
            host.Back();

            Assert.Same(root, host.Current);
        }

        [Fact]
        public void Reset_closes_every_screen()
        {
            var other = new FakeScreen("other");
            host.Push(new FakeScreen("second"));

            host.Reset(other);
            host.Back();

            Assert.Same(other, host.Current);
        }

        [Fact]
        public void Too_small_message_covers_the_screen_until_there_is_room()
        {
            ui.ProcessQueue(0);
            Assert.Equal("root", Shown);

            grid.Resize(40, 4);
            ui.ProcessQueue(0);
            Assert.Contains("height is too small", Shown);
            Assert.False(grid.CursorVisible);

            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            Assert.Empty(root.Keys);

            grid.Resize(40, 10);
            ui.ProcessQueue(0);
            Assert.Equal("root", Shown);

            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            Assert.Equal(new[] { ConsoleKey.Enter }, root.Keys);
        }

        [Fact]
        public void Status_covers_the_screen_and_blocks_keys_until_disposed()
        {
            ui.ProcessQueue(0);

            IDisposable status = null;
            RunOnOtherThread(() => status = ui.Show("Loading [data]", "", "please wait"));
            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            Assert.Equal("Loading [data]\nplease wait", Shown);
            Assert.Empty(root.Keys);

            RunOnOtherThread(status.Dispose);
            ui.ProcessQueue(0);
            Assert.Equal("root", Shown);
        }

        [Fact]
        public void Disposing_an_older_status_keeps_the_newer_one()
        {
            ui.ProcessQueue(0);
            IDisposable older = ui.Show("older");
            ui.Show("newer");

            older.Dispose();

            Assert.Equal(new[] { "newer" }, host.Status);
        }

        [Fact]
        public void Status_shows_at_once_while_a_screen_blocks_the_ui_thread()
        {
            string shownWhileLoading = null;
            root.OnKey = _ =>
            {
                using (ui.Show("loading"))
                {
                    shownWhileLoading = Shown;
                }
            };

            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);

            Assert.Equal("loading", shownWhileLoading);
            Assert.Equal("root", Shown);
        }

        [Fact]
        public void A_failing_action_does_not_stop_the_queue()
        {
            ui.Post(() => throw new InvalidOperationException());
            ui.ClientOpened();
            ui.ClientClosed();

            ui.ProcessQueue(0);

            Assert.Equal(new[] { true, false }, clientChanges);
            Assert.Equal("root", Shown);
        }

        [Fact]
        public void Messages_wider_than_the_window_wrap()
        {
            grid.Resize(20, 6);
            host.Status = new[] { "a message that is too long for one line" };

            ui.ProcessQueue(0);

            Assert.Equal("a message that is\ntoo long for one\nline", Shown);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
        public ScreenPosition? Caret => new ScreenPosition(1, 0);

        public IRenderable Render(Size size) => new Text(name);

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            Keys.Add(key.Key);
        }
    }

    // Shares a collection with ChatScreensTests because Strings is static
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
        public void WhenGoingBack_ThenThePreviousScreenReturnsAndTheFirstIsKept()
        {
            var second = new FakeScreen("second");
            host.Push(second);
            Assert.Same(second, host.Current);

            host.Back();
            host.Back();

            Assert.Same(root, host.Current);
        }

        [Fact]
        public void WhenTheHostIsReset_ThenEveryScreenIsClosed()
        {
            var other = new FakeScreen("other");
            host.Push(new FakeScreen("second"));

            host.Reset(other);
            host.Back();

            Assert.Same(other, host.Current);
        }

        [Fact]
        public void WhenTheWindowIsTooSmall_ThenAMessageCoversTheScreenUntilThereIsRoom()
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
        public void WhenAStatusIsShown_ThenItCoversTheScreenAndBlocksKeysUntilDisposed()
        {
            ui.ProcessQueue(0);

            IDisposable status = null;
            RunOnOtherThread(() => status = ui.ShowWhile("Loading [data]", "", "please wait"));
            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            Assert.Equal("Loading [data]\nplease wait", Shown);
            Assert.Empty(root.Keys);

            RunOnOtherThread(status.Dispose);
            ui.ProcessQueue(0);
            Assert.Equal("root", Shown);
        }

        [Fact]
        public void WhenAnOlderStatusIsDisposed_ThenTheNewerOneIsKept()
        {
            ui.ProcessQueue(0);
            IDisposable older = ui.ShowWhile("older");
            ui.ShowWhile("newer");

            older.Dispose();
            ui.ProcessQueue(0);

            Assert.Equal("newer", Shown);
        }

        [Fact]
        public void WhenAQueuedActionFails_ThenTheQueueContinues()
        {
            ui.Post(() => throw new InvalidOperationException());
            ui.ClientOpened();
            ui.ClientClosed();

            ui.ProcessQueue(0);

            Assert.Equal(new[] { true, false }, clientChanges);
            Assert.Equal("root", Shown);
        }

        [Theory]
        [InlineData(MessageBoxButtons.OK, ConsoleKey.Enter, DialogResult.OK)]
        [InlineData(MessageBoxButtons.OK, ConsoleKey.Escape, DialogResult.OK)]
        [InlineData(MessageBoxButtons.YesNo, ConsoleKey.Enter, DialogResult.Yes)]
        [InlineData(MessageBoxButtons.YesNo, ConsoleKey.Escape, DialogResult.No)]
        internal async Task WhenAMessageIsAnswered_ThenTheWaitingThreadGetsTheAnswerAndTheNextKeyReachesTheScreen(
            MessageBoxButtons buttons, ConsoleKey key, DialogResult expected)
        {
            Task<DialogResult> answer = ShowMessage(buttons);
            ui.Post(() => host.HandleKey(Key(ConsoleKey.Tab)));
            ui.ProcessQueue(0);
            Assert.Contains("Imported", Shown);
            Assert.False(answer.IsCompleted);
            Assert.Empty(root.Keys);

            ui.Post(() => host.HandleKey(Key(key)));
            ui.Post(() => host.HandleKey(Key(ConsoleKey.F1)));
            ui.ProcessQueue(0);
            WaitUntil(() => answer.IsCompleted);
            Assert.Equal(expected, await answer);
            Assert.Equal("root", Shown);
            Assert.Equal(new[] { ConsoleKey.F1 }, root.Keys);
        }

        [Fact]
        public async Task WhenAMessageHasATimeout_ThenItCountsDownAndClosesByItself()
        {
            Task<DialogResult> answer = ShowMessage(MessageBoxButtons.OK, timeoutSeconds: 2);
            WaitUntil(() => Shown.Contains("-> OK (2)"));
            WaitUntil(() => Shown.Contains("-> OK (1)"));
            WaitUntil(() => Shown == "root");
            WaitUntil(() => answer.IsCompleted);
            Assert.Equal(DialogResult.OK, await answer);
        }

        [Fact]
        public void WhenProgressIsShownOverAMessage_ThenTheMessageComesBackAndCanBeAnswered()
        {
            Task<DialogResult> answer = ShowMessage(MessageBoxButtons.OK);
            IDisposable progress = ui.ShowWhile("Loading");
            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            Assert.Equal("Loading", Shown);

            progress.Dispose();
            ui.ProcessQueue(0);
            Assert.Contains("Imported", Shown);
            ui.Post(() => host.HandleKey(Key(ConsoleKey.Enter)));
            ui.ProcessQueue(0);
            WaitUntil(() => answer.IsCompleted);
        }

        [Fact]
        public void WhenTheUiThreadAsksForAnAnswer_ThenItFailsInsteadOfWaitingForever()
        {
            ui.ProcessQueue(0);
            Assert.Throws<InvalidOperationException>(() => ui.ShowMessage(new[] { "a" }, MessageBoxButtons.OK));
            Assert.Throws<ArgumentException>(() => ui.ShowMessage(new[] { "a" }, MessageBoxButtons.None));
            Assert.Throws<ArgumentException>(() => ui.ShowMessage(new[] { "a" }, MessageBoxButtons.YesNo, timeoutSeconds: 1));
        }

        [Theory]
        [InlineData("en")]
        [InlineData("pt-BR")]
        public void WhenTheImportNoticeIsShownInTheSmallestWindow_ThenAllOfItIsVisible(string language)
        {
            Strings.CurrentLanguage = language;
            string[] lines = { Strings.Get("settings_imported"), Strings.Get("picks_not_imported") };
            grid.Resize(AppWindow.MinimumSize.Width, AppWindow.MinimumSize.Height);
            host.ShowStatus(new MessageScreen(() => lines, MessageBoxButtons.OK, (_, _) => { }));
            ui.ProcessQueue(0);
            Strings.CurrentLanguage = "en";

            Assert.Equal(string.Join(' ', lines) + " -> OK", Shown.Replace('\n', ' '));
        }

        // Returns once the message is queued, because only this thread draws and handles keys
        private Task<DialogResult> ShowMessage(MessageBoxButtons buttons, int? timeoutSeconds = null)
        {
            ui.ProcessQueue(0);
            Task<DialogResult> answer = Task.Factory.StartNew(() => ui.ShowMessage(new[] { "Imported" }, buttons, timeoutSeconds), TaskCreationOptions.LongRunning);
            WaitUntil(() => host.Status != null);
            return answer;
        }

        private void WaitUntil(Func<bool> condition)
        {
            var elapsed = Stopwatch.StartNew();
            while (condition() == false)
            {
                Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10), "Shown: " + Shown);
                ui.ProcessQueue(10);
            }
        }

        [Fact]
        public void WhenAMessageIsWiderThanTheWindow_ThenItWraps()
        {
            grid.Resize(20, 6);
            ui.ShowWhile("a message that is too long for one line");

            ui.ProcessQueue(0);

            Assert.Equal("a message that is\ntoo long for one\nline", Shown);
        }
    }
}

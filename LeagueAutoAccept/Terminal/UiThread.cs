using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Spectre.Console;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>
    /// The only thread that changes screens or draws. Everything else, including key presses, reaches
    /// it through a queue.
    /// </summary>
    internal sealed class UiThread : IAppUi
    {
        private const int ResizePollMilliseconds = 200;
        private const int KeyErrorDelayMilliseconds = 1000;

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private readonly BlockingCollection<Action> queue = new();
        private readonly SynchronizedAnsiConsole console;
        private readonly FrameRenderer renderer;
        private readonly ScreenHost host;
        private readonly Action<bool> clientChanged;
        private readonly Action drawing;
        private Size drawnSize;
        private volatile int threadId;

        /// <param name="clientChanged">Runs on the UI thread with true when League opens, false when it closes.</param>
        /// <param name="drawing">Runs on the UI thread before each draw, to update what is outside the screens.</param>
        public UiThread(SynchronizedAnsiConsole console, ScreenHost host, Action<bool> clientChanged, Action drawing = null)
        {
            this.console = console ?? throw new ArgumentNullException(nameof(console));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.clientChanged = clientChanged ?? throw new ArgumentNullException(nameof(clientChanged));
            this.drawing = drawing;
            renderer = new FrameRenderer(console);
            host.Post = Post;
        }

        /// <summary>Starts drawing and reading keys on background threads.</summary>
        public Thread Start()
        {
            var thread = new Thread(Run) { IsBackground = true, Name = "UI" };
            thread.Start();
            new Thread(ReadKeys) { IsBackground = true, Name = "Keys" }.Start();
            return thread;
        }

        public void Post(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            queue.Add(action);
        }

        public void ClientOpened() => Post(() => clientChanged(true));

        public void ClientClosed() => Post(() => clientChanged(false));

        /// <summary>Draws again, after something changed that a screen shows. Any thread may use it.</summary>
        public void Redraw() => Post(() => { });

        public IDisposable ShowWhile(params string[] lines)
        {
            var message = new MessageScreen(() => lines);
            Post(() => host.ShowStatus(message));
            return new ShownMessage(this, message);
        }

        public DialogResult ShowMessage(IReadOnlyList<string> lines, MessageBoxButtons buttons, int? timeoutSeconds = null)
        {
            if (buttons == MessageBoxButtons.None)
            {
                throw new ArgumentException("A message without buttons can't be answered.", nameof(buttons));
            }
            if (timeoutSeconds != null && buttons != MessageBoxButtons.OK)
            {
                throw new ArgumentException("Only OK can be answered without the user.", nameof(timeoutSeconds));
            }
            if (Environment.CurrentManagedThreadId == threadId)
            {
                throw new InvalidOperationException("The UI thread can't wait for an answer.");
            }

            var answer = new TaskCompletionSource<DialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            MessageScreen message = null;
            message = new MessageScreen(() => lines, buttons, (_, result) =>
            {
                // Right away, so that the next key reaches the screen behind it
                host.HideStatus(message);
                answer.TrySetResult(result);
            }) { SecondsLeft = timeoutSeconds };
            Post(() => host.ShowStatus(message));
            using (new ShownMessage(this, message))
            {
                if (timeoutSeconds == null)
                {
                    return answer.Task.GetAwaiter().GetResult();
                }

                for (int seconds = timeoutSeconds.Value; seconds > 0; seconds--)
                {
                    int secondsLeft = seconds;
                    Post(() => message.SecondsLeft = secondsLeft);
                    if (answer.Task.Wait(TimeSpan.FromSeconds(1)))
                    {
                        break;
                    }
                }
                return DialogResult.OK;
            }
        }

        /// <summary>Runs everything queued so far, then draws if something may have changed or a time is running.</summary>
        /// <param name="waitMilliseconds">How long to wait for the first action.</param>
        internal void ProcessQueue(int waitMilliseconds)
        {
            threadId = Environment.CurrentManagedThreadId;
            bool changed = drawnSize.Equals(CurrentSize) == false;
            while (queue.TryTake(out Action action, changed ? 0 : waitMilliseconds))
            {
                changed = true;
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "A UI action failed.");
                }
            }

            if (changed || host.IsCountingDown || drawnSize.Equals(CurrentSize) == false)
            {
                Draw();
            }
        }

        private Size CurrentSize => new(console.Profile.Width, console.Profile.Height);

        private void Run()
        {
            while (true)
            {
                try
                {
                    ProcessQueue(ResizePollMilliseconds);
                }
                catch (Exception ex)
                {
                    // Typically the window changing size halfway through a frame, so start over
                    Log.Error(ex, "Drawing failed.");
                    renderer.Invalidate();
                    drawnSize = default;
                    Thread.Sleep(ResizePollMilliseconds);
                }
            }
        }

        private void Draw()
        {
            drawing?.Invoke();
            Size size = CurrentSize;
            var (content, caret) = host.Render(size);
            renderer.Render(content, caret);
            drawnSize = size;
        }

        private void ReadKeys()
        {
            while (true)
            {
                try
                {
                    ConsoleKeyInfo? key = console.Input.ReadKey(true);
                    if (key != null)
                    {
                        Post(() => host.HandleKey(key.Value));
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Reading a key failed.");
                    Thread.Sleep(KeyErrorDelayMilliseconds);
                }
            }
        }

        private sealed class ShownMessage : IDisposable
        {
            private readonly UiThread owner;
            private readonly MessageScreen message;

            public ShownMessage(UiThread owner, MessageScreen message)
            {
                this.owner = owner;
                this.message = message;
            }

            public void Dispose() => owner.Post(() => owner.host.HideStatus(message));
        }
    }
}

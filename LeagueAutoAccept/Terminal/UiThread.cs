using System;
using System.Collections.Concurrent;
using System.Threading;
using Spectre.Console;

namespace League_Auto_Accept.Terminal
{
    /// <summary>
    /// The only thread that changes screens or draws. Everything else, including key presses, reaches
    /// it through a queue.
    /// </summary>
    internal sealed class UiThread : IAppStatus
    {
        private const int ResizePollMilliseconds = 200;
        private const int KeyErrorDelayMilliseconds = 1000;

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private readonly BlockingCollection<Action> queue = new();
        private readonly SynchronizedAnsiConsole console;
        private readonly FrameRenderer renderer;
        private readonly ScreenHost host;
        private readonly Action<bool> clientChanged;
        private Size drawnSize;
        private int threadId;

        /// <param name="clientChanged">Runs on the UI thread with true when League opens, false when it closes.</param>
        public UiThread(SynchronizedAnsiConsole console, ScreenHost host, Action<bool> clientChanged)
        {
            this.console = console ?? throw new ArgumentNullException(nameof(console));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.clientChanged = clientChanged ?? throw new ArgumentNullException(nameof(clientChanged));
            renderer = new FrameRenderer(console);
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

        public IDisposable Show(params string[] lines)
        {
            var message = new StatusMessage(this, lines);
            RunOrPost(() =>
            {
                host.Status = lines;

                // A screen may load data on this thread, and the queue won't move until it's done
                if (IsUiThread)
                {
                    Draw();
                }
            });
            return message;
        }

        /// <summary>Runs everything queued so far, then draws if something may have changed.</summary>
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

            if (changed || drawnSize.Equals(CurrentSize) == false)
            {
                Draw();
            }
        }

        private Size CurrentSize => new(console.Profile.Width, console.Profile.Height);

        private bool IsUiThread => Environment.CurrentManagedThreadId == threadId;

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

        private void RunOrPost(Action action)
        {
            if (IsUiThread)
            {
                action();
            }
            else
            {
                Post(action);
            }
        }

        private sealed class StatusMessage : IDisposable
        {
            private readonly UiThread owner;
            private readonly string[] lines;

            public StatusMessage(UiThread owner, string[] lines)
            {
                this.owner = owner;
                this.lines = lines;
            }

            public void Dispose()
            {
                owner.RunOrPost(() =>
                {
                    // Another thread may have replaced the message in the meantime
                    if (ReferenceEquals(owner.host.Status, lines))
                    {
                        owner.host.Status = null;
                    }
                });
            }
        }
    }
}

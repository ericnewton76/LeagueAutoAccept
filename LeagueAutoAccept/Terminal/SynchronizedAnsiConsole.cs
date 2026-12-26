using System;
using System.Threading;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Terminal
{
    /// <summary>
    /// Thread-safe wrapper around another <see cref="IAnsiConsole"/>. Spectre's own console locks each
    /// write, but not its cursor calls, and it has no way to keep "move the cursor, then write" together.
    /// Here all output, cursor calls included, shares one re-entrant lock that <see cref="Synchronize"/>
    /// can hold across several calls. This does not make Spectre's prompts or live displays thread-safe.
    /// </summary>
    internal sealed class SynchronizedAnsiConsole : IAnsiConsole
    {
        private readonly IAnsiConsole inner;
        private readonly Lock outputLock = new();

        public SynchronizedAnsiConsole(IAnsiConsole inner)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            Cursor = new SynchronizedCursor(this);
        }

        public Profile Profile => inner.Profile;
        public IAnsiConsoleCursor Cursor { get; }

        // Not locked: a blocking ReadKey would otherwise stop all drawing until a key is pressed.
        public IAnsiConsoleInput Input => inner.Input;

        public IExclusivityMode ExclusivityMode => inner.ExclusivityMode;
        public RenderPipeline Pipeline => inner.Pipeline;

        /// <summary>Runs several console calls without output from other threads in between.</summary>
        public void Synchronize(Action<IAnsiConsole> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            lock (outputLock)
            {
                action(this);
            }
        }

        public void Clear(bool home)
        {
            lock (outputLock)
            {
                inner.Clear(home);
            }
        }

        public void Write(IRenderable renderable)
        {
            lock (outputLock)
            {
                inner.Write(renderable);
            }
        }

        public void WriteAnsi(Action<AnsiWriter> action)
        {
            lock (outputLock)
            {
                inner.WriteAnsi(action);
            }
        }

        private sealed class SynchronizedCursor : IAnsiConsoleCursor
        {
            private readonly SynchronizedAnsiConsole owner;

            public SynchronizedCursor(SynchronizedAnsiConsole owner)
            {
                this.owner = owner;
            }

            public void Show(bool show)
            {
                lock (owner.outputLock)
                {
                    owner.inner.Cursor.Show(show);
                }
            }

            public void SetPosition(int column, int line)
            {
                lock (owner.outputLock)
                {
                    owner.inner.Cursor.SetPosition(column, line);
                }
            }

            public void Move(CursorDirection direction, int steps)
            {
                lock (owner.outputLock)
                {
                    owner.inner.Cursor.Move(direction, steps);
                }
            }
        }
    }
}

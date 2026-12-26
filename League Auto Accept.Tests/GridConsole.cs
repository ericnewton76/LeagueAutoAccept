using System;
using System.Linq;
using System.Threading;
using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;

namespace League_Auto_Accept.Tests
{
    /// <summary>
    /// Keeps what a real console window would show. It is deliberately not thread-safe, and counts
    /// the calls that overlap so tests can prove that the wrapper serialises them.
    /// </summary>
    internal sealed class GridConsole : IAnsiConsole, IAnsiConsoleCursor
    {
        private readonly TestConsole services = new();
        private char[][] cells;
        private int column;
        private int row;
        private int activeCalls;

        public GridConsole(int width, int height, bool ansi = true)
        {
            Resize(width, height);
            Profile.Capabilities.Ansi = ansi;
        }

        public int OverlappingCalls;
        public int WriteCount { get; private set; }
        public int ClearCount { get; private set; }
        public bool CursorVisible { get; private set; } = true;

        /// <summary>Zero-based, whichever origin the console mode uses.</summary>
        public (int Column, int Row) CursorPosition => (column, row);

        public string[] Lines => cells.Select(line => new string(line).TrimEnd()).ToArray();

        public Profile Profile => services.Profile;
        public IAnsiConsoleCursor Cursor => this;
        public IAnsiConsoleInput Input => services.Input;
        public IExclusivityMode ExclusivityMode => services.ExclusivityMode;
        public RenderPipeline Pipeline => services.Pipeline;

        public void Resize(int width, int height)
        {
            Profile.Width = width;
            Profile.Height = height;
            // Leftovers that a correct redraw has to remove
            cells = Enumerable.Range(0, height).Select(_ => new string('#', width).ToCharArray()).ToArray();
        }

        public void Clear(bool home) => Track(() =>
        {
            ClearCount++;
            foreach (char[] line in cells)
            {
                Array.Fill(line, ' ');
            }
            if (home)
            {
                column = 0;
                row = 0;
            }
        });

        public void Write(IRenderable renderable) => Track(() =>
        {
            WriteCount++;
            foreach (char character in string.Concat(renderable.GetSegments(this).Select(segment => segment.Text)))
            {
                cells[row][column] = character;
                column++;
                if (column == Profile.Width)
                {
                    column = 0;
                    row++;
                }
            }
        });

        public void WriteAnsi(Action<AnsiWriter> action) => Track(() => { });

        public void Show(bool show) => Track(() => CursorVisible = show);

        public void SetPosition(int column, int line) => Track(() =>
        {
            int origin = Profile.Capabilities.Ansi ? 1 : 0;
            this.column = column - origin;
            row = line - origin;
        });

        public void Move(CursorDirection direction, int steps) => Track(() => { });

        private void Track(Action action)
        {
            if (Interlocked.Increment(ref activeCalls) > 1)
            {
                Interlocked.Increment(ref OverlappingCalls);
            }
            try
            {
                Thread.Yield();
                action();
            }
            finally
            {
                Interlocked.Decrement(ref activeCalls);
            }
        }
    }
}

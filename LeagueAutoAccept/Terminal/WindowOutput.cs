using System;
using System.IO;
using System.Text;
using Spectre.Console;

namespace League_Auto_Accept.Terminal
{
    /// <summary>
    /// Standard output sized to the visible window. Spectre's own output reports the width of the
    /// console buffer, which stays wider than the window after the window shrinks.
    /// </summary>
    internal sealed class WindowOutput : IAnsiConsoleOutput
    {
        private readonly AnsiConsoleOutput inner = new(Console.Out);

        public TextWriter Writer => inner.Writer;
        public bool IsTerminal => inner.IsTerminal;
        public int Width => IsTerminal ? Math.Max(1, Console.WindowWidth) : inner.Width;
        public int Height => IsTerminal ? Math.Max(1, Console.WindowHeight) : inner.Height;

        public void SetEncoding(Encoding encoding) => inner.SetEncoding(encoding);
    }
}

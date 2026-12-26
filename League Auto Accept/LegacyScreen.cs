using System;
using System.Collections.Generic;
using System.Linq;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept
{
    /// <summary>
    /// Bridge that runs every screen not yet ported (UI, Navigation, Print) as one screen. They print to
    /// a canvas instead of the console. To be removed once all of them are ported.
    /// </summary>
    internal sealed class LegacyScreen : IScreen
    {
        public ScreenPosition? Caret => UI.showCursor
            ? new ScreenPosition(UI.cursorPosition[0], UI.cursorPosition[1])
            : null;

        public IRenderable Render(Size size)
        {
            if (Print.Canvas.Size.Equals(size) == false)
            {
                Print.Canvas.Resize(size);
                SizeHandler.setWindowSize(size.Width, size.Height);
                UI.reloadWindow();
            }
            return Print.Canvas;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host) => Navigation.HandleKey(key);

        public static void ClientChanged(bool isOpen)
        {
            if (UI.currentWindow == "exitMenu")
            {
                return;
            }

            if (isOpen)
            {
                UI.mainScreen();
            }
            else if (UI.currentWindow != "leagueClientIsClosedMessage")
            {
                UI.leagueClientIsClosedMessage();
            }
        }
    }

    /// <summary>A grid of characters. Text outside of it is dropped.</summary>
    internal sealed class LegacyCanvas : IRenderable
    {
        private char[][] rows = Array.Empty<char[]>();

        public Size Size { get; private set; }

        public void Resize(Size size)
        {
            Size = size;
            rows = Enumerable.Range(0, size.Height).Select(_ => new char[size.Width]).ToArray();
            Clear();
        }

        public void Clear()
        {
            foreach (char[] row in rows)
            {
                Array.Fill(row, ' ');
            }
        }

        public void Write(int left, int top, string text)
        {
            if (top < 0 || top >= rows.Length)
            {
                return;
            }

            for (int i = 0; i < text.Length; i++)
            {
                if (left + i >= 0 && left + i < Size.Width)
                {
                    rows[top][left + i] = text[i];
                }
            }
        }

        public Measurement Measure(RenderOptions options, int maxWidth) => new(Size.Width, Size.Width);

        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
        {
            foreach (char[] row in rows)
            {
                yield return new Segment(new string(row));
                yield return Segment.LineBreak;
            }
        }
    }
}

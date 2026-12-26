using System;
using System.Collections.Generic;
using System.Linq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Terminal
{
    /// <summary>A window-sized grid of characters. Text outside of it is dropped.</summary>
    internal sealed class TextGrid : IRenderable
    {
        private readonly char[][] rows;

        public TextGrid(Size size)
        {
            Size = size;
            rows = Enumerable.Range(0, size.Height).Select(_ => new char[size.Width]).ToArray();
            Clear();
        }

        public Size Size { get; }

        public int CenterColumn => Size.Width / 2;

        public int CenterRow => Size.Height / 2;

        public void Clear()
        {
            foreach (char[] row in rows)
            {
                Array.Fill(row, ' ');
            }
        }

        public void Write(int column, int row, string text)
        {
            if (row < 0 || row >= rows.Length)
            {
                return;
            }

            for (int i = 0; i < text.Length; i++)
            {
                if (column + i >= 0 && column + i < Size.Width)
                {
                    rows[row][column + i] = text[i];
                }
            }
        }

        public void WriteCentered(int row, string text) => Write((Size.Width - text.Length) / 2, row, text);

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

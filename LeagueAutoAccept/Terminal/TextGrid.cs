using System;
using System.Collections.Generic;
using System.Linq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>A window-sized grid of styled characters. Text outside of it is dropped.</summary>
    internal sealed class TextGrid : IRenderable
    {
        private readonly char[][] rows;
        private readonly Style[][] styles;

        public TextGrid(Size size)
        {
            Size = size;
            rows = Enumerable.Range(0, size.Height).Select(_ => new char[size.Width]).ToArray();
            styles = Enumerable.Range(0, size.Height).Select(_ => new Style[size.Width]).ToArray();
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
            foreach (Style[] row in styles)
            {
                Array.Fill(row, Style.Plain);
            }
        }

        /// <param name="style">How the text looks, or null for the default color.</param>
        public void Write(int column, int row, string text, Style? style = null)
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
                    styles[row][column + i] = style ?? Style.Plain;
                }
            }
        }

        public void WriteCentered(int row, string text, Style? style = null) => Write((Size.Width - text.Length) / 2, row, text, style);

        /// <summary>Splits text into lines of at most this width, between words where possible.</summary>
        public static List<string> Wrap(string text, int width)
        {
            var lines = new List<string>();
            while (text.Length > width)
            {
                int space = text.LastIndexOf(' ', width);
                int end = space > 0 ? space : width;
                lines.Add(text.Substring(0, end));
                text = text.Substring(end).TrimStart();
            }
            lines.Add(text);
            return lines;
        }

        public Measurement Measure(RenderOptions options, int maxWidth) => new(Size.Width, Size.Width);

        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                // One segment for each run of characters with the same style
                int start = 0;
                for (int end = 1; end <= Size.Width; end++)
                {
                    if (end == Size.Width || styles[row][end].Equals(styles[row][start]) == false)
                    {
                        yield return new Segment(new string(rows[row], start, end - start), styles[row][start]);
                        start = end;
                    }
                }
                yield return Segment.LineBreak;
            }
        }
    }
}

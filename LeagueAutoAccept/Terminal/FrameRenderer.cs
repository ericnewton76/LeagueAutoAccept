using System;
using System.Collections.Generic;
using System.Linq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Terminal
{
    /// <summary>A zero-based position on the screen.</summary>
    internal readonly record struct ScreenPosition(int Column, int Row);

    /// <summary>
    /// Draws full-screen frames and writes only the lines that changed since the previous one.
    /// </summary>
    internal sealed class FrameRenderer
    {
        private readonly SynchronizedAnsiConsole console;
        private List<SegmentLine> previousLines;
        private Size previousSize;

        public FrameRenderer(SynchronizedAnsiConsole console)
        {
            this.console = console ?? throw new ArgumentNullException(nameof(console));
        }

        /// <summary>Makes the next frame clear the screen and draw every line.</summary>
        public void Invalidate()
        {
            console.Synchronize(_ => previousLines = null);
        }

        /// <param name="content">What to draw. Anything outside the window is cropped.</param>
        /// <param name="caret">Where to show the text cursor, or null to hide it.</param>
        public void Render(IRenderable content, ScreenPosition? caret = null)
        {
            ArgumentNullException.ThrowIfNull(content);

            console.Synchronize(output =>
            {
                var size = new Size(output.Profile.Width, output.Profile.Height);
                List<SegmentLine> lines = BuildLines(output, content, size);

                output.Cursor.Show(false);

                if (previousLines == null || previousSize.Equals(size) == false)
                {
                    output.Clear(true);
                    previousLines = null;
                }

                for (int row = 0; row < lines.Count; row++)
                {
                    if (previousLines != null && AreEqual(previousLines[row], lines[row]))
                    {
                        continue;
                    }

                    MoveTo(output, new ScreenPosition(0, row));
                    output.Write(new LineRenderable(lines[row]));
                }

                previousLines = lines;
                previousSize = size;

                if (caret != null)
                {
                    MoveTo(output, new ScreenPosition(
                        Math.Clamp(caret.Value.Column, 0, size.Width - 1),
                        Math.Clamp(caret.Value.Row, 0, size.Height - 1)));
                    output.Cursor.Show(true);
                }
            });
        }

        private static List<SegmentLine> BuildLines(IAnsiConsole output, IRenderable content, Size size)
        {
            IEnumerable<Segment> segments = content
                .Render(RenderOptions.Create(output), size.Width)
                .Where(segment => segment.IsControlCode == false);
            List<SegmentLine> rendered = Segment.SplitLines(segments);

            var lines = new List<SegmentLine>(size.Height);
            for (int row = 0; row < size.Height; row++)
            {
                // Writing the bottom-right cell scrolls the console, so the last line stops one cell short
                int width = row == size.Height - 1 ? size.Width - 1 : size.Width;
                lines.Add(FitToWidth(row < rendered.Count ? rendered[row] : new SegmentLine(), width));
            }
            return lines;
        }

        private static SegmentLine FitToWidth(SegmentLine line, int width)
        {
            var result = new SegmentLine();
            int remaining = width;

            foreach (Segment segment in line)
            {
                Segment cropped = Segment.Truncate(segment, remaining);
                if (cropped == null)
                {
                    break;
                }

                result.Add(cropped);
                remaining -= cropped.CellCount();

                if (cropped.Text.Length < segment.Text.Length)
                {
                    break;
                }
            }

            // Padding overwrites whatever the previous frame had on the rest of the line
            if (remaining > 0)
            {
                result.Add(Segment.Padding(remaining));
            }
            return result;
        }

        private static bool AreEqual(SegmentLine first, SegmentLine second)
        {
            return first.Count == second.Count
                && first.Zip(second).All(pair => pair.First.Text == pair.Second.Text
                    && pair.First.Style.Equals(pair.Second.Style)
                    && Equals(pair.First.Link, pair.Second.Link));
        }

        private static void MoveTo(IAnsiConsole output, ScreenPosition position)
        {
            // Spectre passes the position straight through: ANSI counts from 1, the legacy console API from 0
            int origin = output.Profile.Capabilities.Ansi ? 1 : 0;
            output.Cursor.SetPosition(position.Column + origin, position.Row + origin);
        }

        private sealed class LineRenderable : IRenderable
        {
            private readonly SegmentLine line;

            public LineRenderable(SegmentLine line)
            {
                this.line = line;
            }

            public Measurement Measure(RenderOptions options, int maxWidth)
            {
                int width = line.CellCount();
                return new Measurement(width, width);
            }

            public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => line;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Xunit;

namespace League_Auto_Accept.Tests
{
    public class FrameRendererTests
    {
        private static IRenderable Lines(params string[] lines) => new Text(string.Join('\n', lines));

        private static (GridConsole Grid, FrameRenderer Renderer) Create(int width, int height, bool ansi = true)
        {
            var grid = new GridConsole(width, height, ansi);
            return (grid, new FrameRenderer(new SynchronizedAnsiConsole(grid)));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Draws_every_line_in_place(bool ansi)
        {
            var (grid, renderer) = Create(10, 4, ansi);

            renderer.Render(Lines("one", "", "three"));

            Assert.Equal(new[] { "one", "", "three", "" }, grid.Lines);
        }

        [Fact]
        public void Writes_only_the_lines_that_changed()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two", "three"));
            int writes = grid.WriteCount;

            renderer.Render(Lines("one", "2", "three"));

            Assert.Equal(1, grid.WriteCount - writes);
            Assert.Equal(1, grid.ClearCount);
            Assert.Equal(new[] { "one", "2", "three", "" }, grid.Lines);
        }

        [Fact]
        public void Removes_lines_that_are_gone()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two", "three"));

            renderer.Render(Lines("one"));

            Assert.Equal(new[] { "one", "", "", "" }, grid.Lines);
        }

        [Fact]
        public void Redraws_everything_after_a_resize()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two"));

            grid.Resize(6, 3);
            renderer.Render(Lines("one", "two"));

            Assert.Equal(new[] { "one", "two", "" }, grid.Lines);
        }

        [Fact]
        public void Redraws_everything_after_invalidate()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two"));
            grid.Resize(10, 4);

            renderer.Invalidate();
            renderer.Render(Lines("one", "two"));

            Assert.Equal(new[] { "one", "two", "", "" }, grid.Lines);
        }

        [Fact]
        public void Crops_to_the_window_without_writing_the_last_cell()
        {
            var (grid, renderer) = Create(5, 2);

            renderer.Render(new Oversized());

            Assert.Equal(new[] { "abcde", "abcd" }, grid.Lines);
        }

        [Fact]
        public void Shows_square_brackets_as_typed()
        {
            var (grid, renderer) = Create(20, 2);

            renderer.Render(new Text("[red]my [page]"));

            Assert.Equal("[red]my [page]", grid.Lines[0]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Places_the_caret_or_hides_it(bool ansi)
        {
            var (grid, renderer) = Create(10, 4, ansi);

            renderer.Render(Lines("one"), new ScreenPosition(3, 2));
            Assert.True(grid.CursorVisible);
            Assert.Equal((3, 2), grid.CursorPosition);

            renderer.Render(Lines("one"), new ScreenPosition(50, 50));
            Assert.Equal((9, 3), grid.CursorPosition);

            renderer.Render(Lines("one"));
            Assert.False(grid.CursorVisible);
        }

        [Fact]
        public void Frames_from_several_threads_never_mix()
        {
            var grid = new GridConsole(12, 6);
            var console = new SynchronizedAnsiConsole(grid);
            var renderer = new FrameRenderer(console);
            var mixed = new List<string>();

            Parallel.For(0, 4, new ParallelOptions { MaxDegreeOfParallelism = 4 }, id =>
            {
                string[] frame = Enumerable.Repeat(new string((char)('a' + id), 8), 6).ToArray();
                for (int i = 0; i < 200; i++)
                {
                    renderer.Render(Lines(frame));
                    console.Synchronize(_ =>
                    {
                        if (grid.Lines.Distinct().Count() != 1)
                        {
                            mixed.Add(string.Join('|', grid.Lines));
                        }
                    });
                }
            });

            Assert.Empty(mixed);
            Assert.Equal(0, grid.OverlappingCalls);
        }

        /// <summary>Ignores the width it is given, unlike Spectre's own renderables.</summary>
        private sealed class Oversized : IRenderable
        {
            public Measurement Measure(RenderOptions options, int maxWidth) => new(8, 8);

            public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
            {
                for (int i = 0; i < 4; i++)
                {
                    yield return new Segment("abc");
                    yield return new Segment("defgh");
                    yield return Segment.LineBreak;
                }
            }
        }
    }
}

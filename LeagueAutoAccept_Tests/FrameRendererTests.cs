using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Xunit;

namespace LeagueAutoAccept_Tests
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
        public void When_a_frame_is_rendered_Then_every_line_is_drawn_in_place(bool ansi)
        {
            var (grid, renderer) = Create(10, 4, ansi);

            renderer.Render(Lines("one", "", "three"));

            Assert.Equal(new[] { "one", "", "three", "" }, grid.Lines);
        }

        [Fact]
        public void When_one_line_changes_Then_only_that_line_is_written()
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
        public void When_a_frame_has_fewer_lines_Then_the_old_lines_are_removed()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two", "three"));

            renderer.Render(Lines("one"));

            Assert.Equal(new[] { "one", "", "", "" }, grid.Lines);
        }

        [Fact]
        public void When_the_window_is_resized_Then_everything_is_redrawn()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two"));

            grid.Resize(6, 3);
            renderer.Render(Lines("one", "two"));

            Assert.Equal(new[] { "one", "two", "" }, grid.Lines);
        }

        [Fact]
        public void When_the_renderer_is_invalidated_Then_everything_is_redrawn()
        {
            var (grid, renderer) = Create(10, 4);
            renderer.Render(Lines("one", "two"));
            grid.Resize(10, 4);

            renderer.Invalidate();
            renderer.Render(Lines("one", "two"));

            Assert.Equal(new[] { "one", "two", "", "" }, grid.Lines);
        }

        [Fact]
        public void When_a_frame_is_larger_than_the_window_Then_it_is_cropped_without_writing_the_last_cell()
        {
            var (grid, renderer) = Create(5, 2);

            renderer.Render(new Oversized());

            Assert.Equal(new[] { "abcde", "abcd" }, grid.Lines);
        }

        [Fact]
        public void When_text_has_square_brackets_Then_they_are_shown_as_typed()
        {
            var (grid, renderer) = Create(20, 2);

            renderer.Render(new Text("[red]my [page]"));

            Assert.Equal("[red]my [page]", grid.Lines[0]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void When_a_caret_position_is_given_or_left_out_Then_the_caret_is_placed_or_hidden(bool ansi)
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
        public void When_several_threads_render_Then_their_frames_never_mix()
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

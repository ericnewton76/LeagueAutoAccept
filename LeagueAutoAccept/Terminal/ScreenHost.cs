using System;
using System.Collections.Generic;
using System.Linq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>
    /// Holds the open screens, and the messages that can temporarily cover them. Covering a screen
    /// doesn't change it, so it comes back as it was. Only the UI thread may use this class, except for Post.
    /// </summary>
    internal sealed class ScreenHost
    {
        private readonly Stack<IScreen> screens = new();
        private readonly Func<Size> getMinimumSize;

        public ScreenHost(IScreen root, Func<Size> getMinimumSize)
        {
            screens.Push(root ?? throw new ArgumentNullException(nameof(root)));
            this.getMinimumSize = getMinimumSize ?? throw new ArgumentNullException(nameof(getMinimumSize));
        }

        /// <summary>The window size at the last draw.</summary>
        public Size Size { get; private set; }

        public IScreen Current => screens.Peek();

        /// <summary>
        /// Runs an action on the UI thread and then draws. The only member that any thread may use.
        /// </summary>
        public Action<Action> Post { get; set; } = _ => throw new InvalidOperationException("There is no UI thread yet.");

        /// <summary>Message lines covering the current screen, or null for none.</summary>
        public IReadOnlyList<string> Status { get; set; }

        public void Push(IScreen screen)
        {
            screens.Push(screen ?? throw new ArgumentNullException(nameof(screen)));
        }

        /// <summary>Goes back one screen. The first screen always stays.</summary>
        public void Back()
        {
            if (screens.Count > 1)
            {
                screens.Pop();
            }
        }

        /// <summary>Closes every screen and starts again from this one.</summary>
        public void Reset(IScreen root)
        {
            ArgumentNullException.ThrowIfNull(root);
            screens.Clear();
            screens.Push(root);
        }

        public void HandleKey(ConsoleKeyInfo key)
        {
            // Keys must not act on a screen that the user can't see
            if (Status == null && GetTooSmallMessage() == null)
            {
                Current.HandleKey(key, this);
            }
        }

        public (IRenderable Content, ScreenPosition? Caret) Render(Size windowSize)
        {
            Size = windowSize;

            IReadOnlyList<string> message = GetTooSmallMessage() ?? Status;
            if (message != null)
            {
                return (new CenteredMessage(message), null);
            }

            IRenderable content = Current.Render(windowSize);
            return (content, Current.Caret);
        }

        private string[] GetTooSmallMessage()
        {
            // Nothing has been drawn yet
            if (Size.Width == 0)
            {
                return null;
            }

            Size minimum = getMinimumSize();
            if (Size.Width < minimum.Width)
            {
                return new[]
                {
                    Strings.Get("console_width_too_small"),
                    Strings.Get("minimum_width_label") + minimum.Width + Strings.Get("current_width_label") + Size.Width
                };
            }
            if (Size.Height < minimum.Height)
            {
                return new[]
                {
                    Strings.Get("console_height_too_small"),
                    Strings.Get("minimum_height_label") + minimum.Height + Strings.Get("current_height_label") + Size.Height
                };
            }
            return null;
        }

        private sealed class CenteredMessage : IRenderable
        {
            private readonly IReadOnlyList<string> lines;

            public CenteredMessage(IReadOnlyList<string> lines)
            {
                this.lines = lines;
            }

            public Measurement Measure(RenderOptions options, int maxWidth) => new(maxWidth, maxWidth);

            public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
            {
                // Long text wraps, so the lines have to be laid out before they can be centered vertically
                List<SegmentLine> laidOut = lines
                    .SelectMany(line => line.Length == 0
                        ? new List<SegmentLine> { new() }
                        : Segment.SplitLines(((IRenderable)new Text(line, Theme.Notice).Centered()).Render(options, maxWidth)))
                    .ToList();

                int top = Math.Max(0, (options.ConsoleSize.Height - laidOut.Count) / 2);
                for (int row = 0; row < top; row++)
                {
                    yield return Segment.LineBreak;
                }

                foreach (SegmentLine line in laidOut)
                {
                    foreach (Segment segment in line)
                    {
                        yield return segment;
                    }
                    yield return Segment.LineBreak;
                }
            }
        }
    }
}

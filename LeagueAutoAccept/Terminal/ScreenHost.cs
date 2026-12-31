using System;
using System.Collections.Generic;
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
        private readonly List<MessageScreen> statuses = new();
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

        /// <summary>The message covering the current screen, or null for none.</summary>
        public MessageScreen Status => statuses.Count == 0 ? null : statuses[^1];

        /// <summary>Whether what the user sees has to be drawn again as time passes.</summary>
        public bool IsCountingDown => (Status ?? Current).IsCountingDown;

        /// <summary>Covers the current screen, and any earlier message until this one is hidden.</summary>
        public void ShowStatus(MessageScreen message)
        {
            statuses.Add(message ?? throw new ArgumentNullException(nameof(message)));
        }

        public void HideStatus(MessageScreen message) => statuses.Remove(message);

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
            if (GetTooSmallMessage() == null)
            {
                (Status ?? Current).HandleKey(key, this);
            }
        }

        public (IRenderable Content, ScreenPosition? Caret) Render(Size windowSize)
        {
            Size = windowSize;

            string[] tooSmall = GetTooSmallMessage();
            IScreen screen = tooSmall != null ? new MessageScreen(() => tooSmall) : Status ?? Current;
            IRenderable content = screen.Render(windowSize);
            return (content, screen.Caret);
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
    }
}

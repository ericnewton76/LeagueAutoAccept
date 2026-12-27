using System;

namespace LeagueAutoAccept
{
    /// <summary>Somewhere to show progress. Safe to call from any thread.</summary>
    internal interface IStatusDisplay
    {
        /// <summary>Shows a message until the result is disposed.</summary>
        IDisposable Show(params string[] lines);
    }

    /// <summary>
    /// How code outside the UI tells the user what is going on. Its messages cover the whole screen.
    /// Safe to call from any thread.
    /// </summary>
    internal interface IAppStatus : IStatusDisplay
    {
        void ClientOpened();

        void ClientClosed();

        /// <summary>Draws again, after something changed that a screen shows.</summary>
        void Refresh();
    }

    internal static class AppStatus
    {
        /// <summary>Discards everything, for work that the user doesn't need to know about.</summary>
        public static IAppStatus None { get; } = new NoStatus();

        /// <summary>Discards everything until the UI starts.</summary>
        public static IAppStatus Current { get; set; } = None;

        private sealed class NoStatus : IAppStatus, IDisposable
        {
            public IDisposable Show(params string[] lines) => this;

            public void ClientOpened()
            {
            }

            public void ClientClosed()
            {
            }

            public void Refresh()
            {
            }

            public void Dispose()
            {
            }
        }
    }
}

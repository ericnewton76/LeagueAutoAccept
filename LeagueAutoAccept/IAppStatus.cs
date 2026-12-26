using System;

namespace League_Auto_Accept
{
    /// <summary>
    /// How code outside the UI tells the user what is going on. Safe to call from any thread.
    /// </summary>
    internal interface IAppStatus
    {
        /// <summary>Covers the screen with a message until the result is disposed.</summary>
        IDisposable Show(params string[] lines);

        void ClientOpened();

        void ClientClosed();
    }

    internal static class AppStatus
    {
        /// <summary>Discards everything until the UI starts.</summary>
        public static IAppStatus Current { get; set; } = new NoStatus();

        private sealed class NoStatus : IAppStatus, IDisposable
        {
            public IDisposable Show(params string[] lines) => this;

            public void ClientOpened()
            {
            }

            public void ClientClosed()
            {
            }

            public void Dispose()
            {
            }
        }
    }
}

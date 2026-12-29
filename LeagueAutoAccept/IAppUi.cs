using System;
using System.Collections.Generic;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept
{
    /// <summary>Somewhere to show progress. Safe to call from any thread.</summary>
    internal interface IStatusDisplay
    {
        /// <summary>Shows a message until the result is disposed.</summary>
        IDisposable ShowWhile(params string[] lines);
    }

    /// <summary>
    /// How code outside the UI tells the user what is going on. Its messages cover the whole screen.
    /// Safe to call from any thread, except for ShowMessage.
    /// </summary>
    internal interface IAppUi : IStatusDisplay
    {
        /// <summary>Shows a message and waits for the answer.</summary>
        /// <param name="timeoutSeconds">When to answer OK without the user, or null to wait for as long as it takes.</param>
        /// <exception cref="InvalidOperationException">This is the UI thread, which can't wait for itself.</exception>
        DialogResult ShowMessage(IReadOnlyList<string> lines, MessageBoxButtons buttons, int? timeoutSeconds = null);

        void ClientOpened();

        void ClientClosed();
    }

    internal static class AppStatus
    {
        /// <summary>Discards everything, for work that the user doesn't need to know about.</summary>
        public static IStatusDisplay None { get; } = new NoStatus();

        private sealed class NoStatus : IStatusDisplay, IDisposable
        {
            public IDisposable ShowWhile(params string[] lines) => this;

            public void Dispose()
            {
            }
        }
    }
}

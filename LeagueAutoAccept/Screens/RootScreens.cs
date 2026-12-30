using System;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The screens at the bottom of the back stack. Which one is there depends on League.</summary>
    internal sealed class RootScreens
    {
        // Kept, so that the main menu remembers the selected item
        private readonly IScreen main;
        private readonly IScreen clientClosed = new MessageScreen(() => new[] { Strings.Get("league_client_not_found") })
        {
            Escaped = host => host.Push(ExitPrompt())
        };

        public RootScreens(MainLogic mainLogic)
        {
            main = new MainScreen(mainLogic);
        }

        public IScreen Initializing { get; } = new MessageScreen(() => new[] { Strings.Get("initializing") });

        /// <param name="exit">Closes the app, or null for the real thing.</param>
        public static MessageScreen ExitPrompt(Action exit = null) => new(() => new[] { Strings.Get("confirm_exit") }, MessageBoxButtons.YesNo, (host, result) =>
        {
            if (result == DialogResult.Yes)
            {
                (exit ?? (() => Environment.Exit(0)))();
            }
            else
            {
                host.Back();
            }
        });

        public void ClientChanged(ScreenHost host, bool isOpen)
        {
            // Don't take the exit prompt away from someone about to answer it
            var exitPrompt = host.Current is MessageScreen { Buttons: MessageBoxButtons.YesNo } ? host.Current : null;

            host.Reset(isOpen ? main : clientClosed);
            if (exitPrompt != null)
            {
                host.Push(exitPrompt);
            }
        }
    }
}

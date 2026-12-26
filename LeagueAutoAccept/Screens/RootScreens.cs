using League_Auto_Accept.Terminal;

namespace League_Auto_Accept.Screens
{
    /// <summary>The screens at the bottom of the back stack. Which one is there depends on League.</summary>
    internal sealed class RootScreens
    {
        // Kept, so that the main menu remembers the selected item
        private readonly IScreen main = new MainScreen();
        private readonly IScreen clientClosed = new MessageScreen("league_client_not_found", canExit: true);

        public IScreen Initializing { get; } = new MessageScreen("initializing", canExit: false);

        public void ClientChanged(ScreenHost host, bool isOpen)
        {
            // Don't take the exit prompt away from someone about to answer it
            var exitPrompt = host.Current as ExitScreen;

            host.Reset(isOpen ? main : clientClosed);
            if (exitPrompt != null)
            {
                host.Push(exitPrompt);
            }
        }
    }
}

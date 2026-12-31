using System;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The screens at the bottom of the back stack.</summary>
    internal sealed class RootScreens
    {
        // Kept, so that the main menu remembers the selected item
        private readonly IScreen main;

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

        /// <summary>
        /// Shows the main menu once it's known whether League is open. After that the screens stay as they are when League
        /// opens or closes, because the user may be changing something.
        /// </summary>
        public void ClientChanged(ScreenHost host)
        {
            if (host.Current == Initializing)
            {
                host.Reset(main);
            }
        }
    }
}

using System;
using League_Auto_Accept.Terminal;

namespace League_Auto_Accept.Screens
{
    /// <summary>Creates a menu, and defines what its items do.</summary>
    internal abstract class MenuHandler
    {
        /// <summary>
        /// Called for every draw and key press, so the menu always follows the settings and the language.
        /// The number of items and their order must stay the same.
        /// </summary>
        public abstract Menu CreateMenu();

        public virtual void OnEnter(MenuItem item, ScreenHost host)
        {
        }

        /// <param name="digit">The typed digit, or -1 for Backspace.</param>
        public virtual void OnDigit(MenuItem item, int digit)
        {
        }

        public virtual void OnEscape(ScreenHost host) => host.Back();

        protected static ArgumentException UnknownItem(string id) => new($"The menu has no action for '{id}'.");
    }
}

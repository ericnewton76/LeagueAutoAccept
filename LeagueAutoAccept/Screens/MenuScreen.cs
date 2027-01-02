using System;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// Defines the items of a menu, the values they show and what they do. The <see cref="MenuHandler"/> draws
    /// them and decides which key does what.
    /// </summary>
    internal abstract class MenuScreen : IScreen
    {
        protected MenuScreen()
            : this(new MenuHandler())
        {
        }

        /// <param name="menu">For a menu that looks or handles keys differently.</param>
        protected MenuScreen(MenuHandler menu)
        {
            Menu = menu ?? throw new ArgumentNullException(nameof(menu));
        }

        internal MenuHandler Menu { get; }

        public virtual bool IsCountingDown => false;

        public IRenderable Render(Size size)
        {
            Menu.TranslateLabels();
            UpdateItems();

            var grid = new TextGrid(size);
            Menu.Draw(grid);
            return grid;
        }

        public virtual void HandleKey(ConsoleKeyInfo key, ScreenHost host) => Menu.HandleKey(key, this, host);

        /// <summary>Called before every draw, to give the items their current values.</summary>
        protected virtual void UpdateItems()
        {
        }

        public virtual void OnEnter(MenuItem item, ScreenHost host)
        {
        }

        public virtual void OnDigit(MenuItem item, int digit)
        {
        }

        /// <param name="character">The typed letter.</param>
        public virtual void OnCharacter(MenuItem item, char character)
        {
        }

        public virtual void OnBackspace(MenuItem item)
        {
        }

        /// <summary>The left arrow.</summary>
        public virtual void OnDecrease(MenuItem item)
        {
        }

        /// <summary>The right arrow.</summary>
        public virtual void OnIncrease(MenuItem item)
        {
        }

        public virtual void OnEscape(ScreenHost host) => host.Back();

        protected static ArgumentException UnknownItem(string id) => new($"The menu has no action for '{id}'.");
    }
}

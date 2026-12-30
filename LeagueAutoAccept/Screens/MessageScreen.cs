using System;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>One line of text, for when there is nothing to do but wait.</summary>
    internal sealed class MessageScreen : IScreen
    {
        private readonly string key;
        private readonly bool canExit;

        public MessageScreen(string key, bool canExit)
        {
            this.key = key;
            this.canExit = canExit;
        }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            grid.WriteCentered(grid.CenterRow, Strings.Get(key), Theme.Notice);
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo pressed, ScreenHost host)
        {
            if (canExit && pressed.Key == ConsoleKey.Escape)
            {
                host.Push(new ExitScreen());
            }
        }
    }
}

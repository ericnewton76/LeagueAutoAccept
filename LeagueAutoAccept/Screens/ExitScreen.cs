using System;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    internal sealed class ExitScreen : IScreen
    {
        private readonly Action exit;
        private bool noSelected;

        public ExitScreen()
            : this(() => Environment.Exit(0))
        {
        }

        internal ExitScreen(Action exit)
        {
            this.exit = exit;
        }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            int row = grid.CenterRow + 1;
            int yesColumn = grid.CenterColumn - 16;
            int noColumn = grid.CenterColumn + 14;

            grid.WriteCentered(row - 2, Strings.Get("confirm_exit"), Theme.Notice);
            grid.Write(yesColumn, row, Strings.Get("yes"), Theme.Label(noSelected == false));
            grid.Write(noColumn, row, Strings.Get("no"), Theme.Label(noSelected));
            grid.Write((noSelected ? noColumn : yesColumn) - 3, row, "->", Theme.Pointer);
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.LeftArrow:
                case ConsoleKey.UpArrow:
                    noSelected = false;
                    break;
                case ConsoleKey.RightArrow:
                case ConsoleKey.DownArrow:
                    noSelected = true;
                    break;
                case ConsoleKey.Enter when noSelected == false:
                    exit();
                    break;
                case ConsoleKey.Enter:
                case ConsoleKey.Escape:
                    host.Back();
                    break;
            }
        }
    }
}

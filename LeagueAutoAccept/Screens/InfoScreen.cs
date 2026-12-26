using System;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Screens
{
    internal sealed class InfoScreen : IScreen
    {
        private readonly string[] contributors =
        {
            "IxPrumxI",
            "ivelmiskin3",
            "mrmark1998",
            "mrcyclo",
            "considerate-mouth",
            "DanielBiondi",
            "ericnewton76"
        };

        public InfoScreen()
        {
            // Nobody is always first
            Random.Shared.Shuffle(contributors);
        }

        public IRenderable Render(Size size)
        {
            var grid = new TextGrid(size);
            int center = grid.CenterRow;

            grid.WriteCentered(center - 5, DottedRow.Format(Strings.Get("made_by"), "sweetriverfish"));
            grid.WriteCentered(center - 4, DottedRow.Format(Strings.Get("version_label"), Updater.appVersion));

            grid.WriteCentered(center - 2, Strings.Get("source_code"));
            grid.WriteCentered(center - 1, " github.com/sweetriverfish/LeagueAutoAccept");

            grid.WriteCentered(center + 1, Strings.Get("contributors"));
            for (int i = 0; i < contributors.Length; i++)
            {
                grid.WriteCentered(center + 2 + i, contributors[i]);
            }
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            if (key.Key == ConsoleKey.Escape)
            {
                host.Back();
            }
        }
    }
}

using System;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    internal sealed class InfoScreen : IScreen
    {
        private const int RowWidth = 44;

        private readonly string[] contributors =
        {
            "IxPrumxI",
            "ivelmiskin3",
            "mrmark1998",
            "mrcyclo",
            "considerate-mouth",
            "DanielBiondi",
            "ericnewton76",
            "GabrielBruno7",
            "Elektrikar"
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

            DrawRow(grid, center - 5, "made_by", "sweetriverfish");
            DrawRow(grid, center - 4, "version_label", Updater.appVersion);

            grid.WriteCentered(center - 2, Strings.Get("source_code"), Theme.Heading);
            grid.WriteCentered(center - 1, " github.com/sweetriverfish/LeagueAutoAccept", Theme.Value);

            grid.WriteCentered(center + 1, Strings.Get("contributors"), Theme.Heading);
            for (int i = 0; i < contributors.Length; i++)
            {
                grid.WriteCentered(center + 2 + i, contributors[i]);
            }
            return grid;
        }

        private static void DrawRow(TextGrid grid, int row, string labelKey, string value)
        {
            int column = (grid.Size.Width - RowWidth) / 2;
            grid.WriteDotted(column, row, RowWidth, Strings.Get(labelKey), value, Style.Plain, Theme.Value);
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

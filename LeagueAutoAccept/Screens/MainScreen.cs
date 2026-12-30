using System.Linq;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class MainScreen : MenuScreen
    {
        private static readonly string[] Logo =
        {
            @"  _                                                 _                                     _   ",
            @" | |                                     /\        | |            /\                     | |  ",
            @" | |     ___  __ _  __ _ _   _  ___     /  \  _   _| |_ ___      /  \   ___ ___ ___ _ __ | |_ ",
            @" | |    / _ \/ _` |/ _` | | | |/ _ \   / /\ \| | | | __/ _ \    / /\ \ / __/ __/ _ \ '_ \| __|",
            @" | |___|  __/ (_| | (_| | |_| |  __/  / ____ \ |_| | || (_) |  / ____ \ (_| (_|  __/ |_) | |_ ",
            @" |______\___|\__,_|\__, |\__,_|\___| /_/    \_\__,_|\__\___/  /_/    \_\___\___\___| .__/ \__|",
            @"                    __/ |                                                          | |        ",
            @"                   |___/                                                           |_|        "
        };

        public MainScreen()
            : base(new MainMenu())
        {
        }

        protected override void Draw(TextGrid grid, Menu menu)
        {
            for (int i = 0; i < Logo.Length; i++)
            {
                grid.WriteCentered(grid.CenterRow - 12 + i, Logo[i], Theme.Logo);
            }

            int rowCount = menu.Items.Count - MainMenu.ButtonCount;
            var (left, width) = DrawRows(grid, menu, rowCount);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = menu.Items.Skip(rowCount).Select(button => button.Label).ToArray();
            int[] columns = { left, (grid.Size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, menu, rowCount + i, columns[i], grid.CenterRow + rowCount);
            }

            grid.Write(0, grid.Size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
        }
    }
}

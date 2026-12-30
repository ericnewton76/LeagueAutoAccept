using System;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    internal sealed class MainScreen : MenuScreen
    {
        // Empty rows between the banner and the menu, if there is room
        private const int BannerGap = 3;

        public MainScreen()
            : base(new MainMenu())
        {
        }

        protected override void Draw(TextGrid grid, Menu menu)
        {
            Size size = grid.Size;
            int rowCount = menu.Items.Count - MainMenu.ButtonCount;

            // The rows, an empty one and the buttons
            int menuHeight = rowCount + 2;
            string[] banner = Banner.For(size.Width, size.Height - menuHeight - 1);
            int gap = Math.Clamp(size.Height - menuHeight - banner.Length, 1, BannerGap);
            int top = Math.Max(0, (size.Height - banner.Length - gap - menuHeight) / 2);
            for (int i = 0; i < banner.Length; i++)
            {
                grid.WriteCentered(top + i, banner[i], Theme.Logo);
            }

            int menuTop = top + banner.Length + gap;
            var (left, width) = DrawRows(grid, menu, rowCount, menuTop);

            // The buttons share one line: at the left edge of the rows, in the middle and at the right edge
            string[] labels = menu.Items.Skip(rowCount).Select(button => button.Label).ToArray();
            int[] columns = { left, (size.Width - labels[1].Length) / 2, left + width - labels[2].Length };
            for (int i = 0; i < labels.Length; i++)
            {
                DrawButton(grid, menu, rowCount + i, columns[i], menuTop + rowCount + 1);
            }

            grid.Write(0, size.Height - 1, "v" + Updater.appVersion, Theme.Muted);
        }
    }
}

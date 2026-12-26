using System;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept
{
    internal class SizeHandler
    {
        public static int minWidth = 120;
        public static int minHeight = 30;

        public static int WindowWidth = minWidth;
        public static int WindowHeight = minHeight;
        public static int WidthCenter = WindowWidth / 2;
        public static int HeightCenter = WindowHeight / 2;

        public static void initialize()
        {
            ConsoleWindow.TryResize(minWidth, minHeight);
        }

        public static void setWindowSize(int width, int height)
        {
            WindowWidth = width;
            WindowHeight = height;
            CalculateCenter();
            UI.totalRows = WindowHeight - 2;
        }

        public static void CalculateCenter()
        {
            WidthCenter = WindowWidth / 2;
            HeightCenter = WindowHeight / 2;
        }
    }
}
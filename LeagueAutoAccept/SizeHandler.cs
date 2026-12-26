using System;
using League_Auto_Accept.Terminal;

namespace League_Auto_Accept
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

        public static void resizeBasedOnChampsCount()
        {
            // Calculate the amount of items the current console size can have
            int totalRows = minHeight - 2;
            int totalItems = totalRows * minWidth / 20; // 20 is the current column size for a champion name

            int totalOptions = Data.champsSorted.Count + 2; // 2 calulcates "Unselected" and "None"

            // Check if the minimum console size too small
            if (totalItems < totalOptions)
            {
                // Figure out the needed size
                double neededHeight = totalOptions / 6; // 6 is the current amount of columns in a champions list
                int newHeight = (int)Math.Ceiling(neededHeight) + 3;

                // Set the new minimum console size
                minHeight = newHeight;

                // Resize if the current console is too small
                if (WindowHeight < minHeight)
                {
                    initialize();
                }
            }
        }
    }
}

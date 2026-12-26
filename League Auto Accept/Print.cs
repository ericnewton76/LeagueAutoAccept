using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using League_Auto_Accept.Terminal;
using Spectre.Console;

namespace League_Auto_Accept
{
    internal class Print
    {
        /// <summary>What the screens print to. Only the UI thread may use it.</summary>
        public static TextGrid Canvas = new TextGrid(new Size(0, 0));
        private static int lastRow = 0;

        public static void printWhenPossible(string text, int top = -1, int left = 0, bool newLine = true)
        {
            if (top < 0)
            {
                top = lastRow;
            }
            Canvas.Write(left, top, text);
            if (newLine)
            {
                lastRow = top + 1;
            }
        }

        public static void printCentered(string text, int row = -1, bool newLine = true, bool updateCursor = false)
        {
            string[] paddedText = centerString(text);
            printWhenPossible(paddedText[0], row, 0, newLine);

            if (updateCursor)
            {
                int posLeft = Int32.Parse(paddedText[1]) + Int32.Parse(paddedText[2]);
                UI.cursorPosition = new int[] { posLeft, row };
            }
        }

        public static string[] centerString(string text)
        {
            int windowWidth = SizeHandler.WindowWidth;
            int textLength = text.Length;

            int leftPadding = (windowWidth - textLength) / 2;
            int rightPadding = windowWidth - textLength - leftPadding;

            string paddedText = text.PadLeft(leftPadding + textLength).PadRight(rightPadding + leftPadding + textLength);

            // return paddedText;
            return new string[] { paddedText, leftPadding.ToString(), textLength.ToString() };
        }

        public static string replaceAt(string text, string replacement, int replaceIndex)
        {
            if (text.Length >= replaceIndex)
            {
                return text.Substring(0, replaceIndex) + replacement + text.Substring(replaceIndex + replacement.Length);
            }
            else
            {
                return "";
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    /// <summary>Rows such as "Language ........ English".</summary>
    internal static class DottedRow
    {
        public const int MinimumWidth = 44;

        // A space and at least two dots, and another space
        private const int Separator = 4;

        public static string Format(string label, string value, int width = MinimumWidth)
        {
            var (dots, shownValue) = Layout(label, value, width);
            return label + dots + shownValue;
        }

        public static void Draw(TextGrid grid, int column, int row, int width, string label, string value, Style labelStyle, Style valueStyle)
        {
            var (dots, shownValue) = Layout(label, value, width);
            grid.Write(column, row, label, labelStyle);
            grid.Write(column + label.Length, row, dots, Theme.Muted);
            grid.Write(column + label.Length + dots.Length, row, shownValue, valueStyle);
        }

        private static (string Dots, string Value) Layout(string label, string value, int width)
        {
            int room = Math.Max(1, width - label.Length - Separator);
            if (value.Length > room)
            {
                value = value.Substring(0, room - 1) + "~";
            }

            int dots = Math.Max(2, width - label.Length - value.Length - 2);
            return (" " + new string('.', dots) + " ", value);
        }

        /// <summary>The width at which every label and the room kept for its value fit.</summary>
        public static int WidthFor(IEnumerable<MenuItem> items)
        {
            int width = items.Max(item => item.Label().Length + Separator + item.ValueWidth());

            // An even width, so that the rows stay centered in the default window
            return Math.Max(MinimumWidth, width + width % 2);
        }
    }
}

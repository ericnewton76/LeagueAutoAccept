using System;
using System.Linq;
using Figgle;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The app's name in large letters, drawn by Figgle when the app is built.</summary>
    [GenerateFiggleText("Large", "big", "League Auto Accept")]
    [GenerateFiggleText("Medium", "small", "League Auto Accept")]
    [GenerateFiggleText("Small", "straight", "League Auto Accept")]
    internal static partial class Banner
    {
        // From large to small. Lazy, because the generated fields may be initialized after this one.
        private static readonly Lazy<string[][]> Sizes = new(() => new[] { Large, Medium, Small }.Select(ToLines).ToArray());

        /// <summary>The largest banner that fits, or the smallest one if none does.</summary>
        public static string[] For(int width, int height)
        {
            return Sizes.Value.FirstOrDefault(lines => lines[0].Length <= width && lines.Length <= height) ?? Sizes.Value[^1];
        }

        // Every line keeps the same length, so that they stay aligned when each is centered
        private static string[] ToLines(string text)
        {
            string[] lines = text.ReplaceLineEndings("\n").Split('\n')
                .Select(line => line.TrimEnd())
                .SkipWhile(line => line.Length == 0)
                .Reverse().SkipWhile(line => line.Length == 0).Reverse()
                .ToArray();
            int width = lines.Max(line => line.Length);
            return lines.Select(line => line.PadRight(width)).ToArray();
        }
    }
}

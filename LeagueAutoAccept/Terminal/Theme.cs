using Spectre.Console;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>
    /// The colors by meaning. Only the 16 standard ANSI colors, so that they work in every console and
    /// follow the user's color scheme. Text without a style has the default color of the console.
    /// </summary>
    internal static class Theme
    {
        public static readonly Style Logo = new(Color.Olive);
        public static readonly Style Heading = new(Color.Olive);
        public static readonly Style Pointer = new(Color.Aqua);
        public static readonly Style Selected = new(Color.White);
        public static readonly Style Value = new(Color.Aqua);
        /// <summary>For the part of a text that is selected while editing it.</summary>
        public static readonly Style SelectedText = new(Color.Black, Color.Aqua);

        public static readonly Style On = new(Color.Lime);

        /// <summary>For what is off, not chosen, or only there to guide the eye.</summary>
        public static readonly Style Muted = new(Color.Grey);

        public static readonly Style Notice = new(Color.Yellow);
        public static readonly Style Error = new(Color.Red);

        public static Style OnOff(bool isOn) => isOn ? On : Muted;

        public static Style Label(bool isSelected) => isSelected ? Selected : Style.Plain;
    }
}

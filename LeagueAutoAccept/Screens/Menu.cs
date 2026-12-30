using System.Collections.Generic;

namespace LeagueAutoAccept.Screens
{
    /// <summary>What a menu shows at one moment.</summary>
    internal sealed record Menu
    {
        public IReadOnlyList<MenuItem> Items { get; init; }

        /// <summary>How far above the middle of the window the first item goes.</summary>
        public int RowsAboveCenter { get; init; }

        /// <summary>
        /// Translation keys of what the keyboard keys do, always shown at the bottom of the window. Null for no panel.
        /// </summary>
        public IReadOnlyList<string> KeysExplanationPanel { get; init; }
    }
}

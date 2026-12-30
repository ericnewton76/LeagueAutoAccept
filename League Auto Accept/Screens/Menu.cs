using System.Collections.Generic;

namespace League_Auto_Accept.Screens
{
    /// <summary>What a menu shows at one moment.</summary>
    internal sealed record Menu
    {
        public IReadOnlyList<MenuItem> Items { get; init; }

        /// <summary>How far above the middle of the window the first item goes.</summary>
        public int RowsAboveCenter { get; init; }
    }
}

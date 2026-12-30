namespace LeagueAutoAccept.Screens
{
    internal enum GridPart
    {
        Ban,
        Champion,
        Runes,
        Spells
    }

    /// <summary>A row of the grid in the main menu, which has a cell for each role.</summary>
    internal sealed class GridItem : MenuItem
    {
        public GridItem(string labelKey, GridPart part, int index)
            : base($"{part} {index}")
        {
            LabelKey = labelKey;
            Part = part;
            Index = index;
        }

        public GridPart Part { get; }

        /// <summary>Which of the role's bans or picks it is about.</summary>
        public int Index { get; }
    }
}

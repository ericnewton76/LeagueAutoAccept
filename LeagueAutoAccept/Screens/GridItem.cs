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
    internal sealed record GridItem : MenuItem
    {
        public GridPart Part { get; init; }

        /// <summary>Which of the role's bans or picks it is about.</summary>
        public int Index { get; init; }

        public static GridItem Create(string labelKey, GridPart part, int index)
        {
            return new GridItem { Id = $"{part} {index}", Label = Strings.Get(labelKey), Part = part, Index = index };
        }
    }
}

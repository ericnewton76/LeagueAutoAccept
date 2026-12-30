namespace LeagueAutoAccept.GameModes
{
    /// <summary>How far setting the runes is in the current champ select.</summary>
    internal enum RuneState
    {
        /// <summary>No champion is locked in yet.</summary>
        Waiting,

        /// <summary>A champion is locked in, but its runes are not set.</summary>
        NotSet,

        /// <summary>The runes are set, or there is nothing to set, or League refused them too often.</summary>
        Done
    }
}

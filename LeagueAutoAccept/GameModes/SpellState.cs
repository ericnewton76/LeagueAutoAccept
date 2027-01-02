namespace LeagueAutoAccept.GameModes
{
    /// <summary>How far setting the summoner spells is in the current champ select.</summary>
    internal enum SpellState
    {
        /// <summary>No champion is locked in yet.</summary>
        Waiting,

        /// <summary>A champion is locked in, but its spells are not set.</summary>
        NotSet,

        /// <summary>The spells are set, or there is nothing to set.</summary>
        Done
    }
}

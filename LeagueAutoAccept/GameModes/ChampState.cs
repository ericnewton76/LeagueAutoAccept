namespace LeagueAutoAccept.GameModes
{
    /// <summary>How far the pick of the player is in the current champ select.</summary>
    internal enum ChampState
    {
        /// <summary>The app has not hovered a champion.</summary>
        NotPicked,

        /// <summary>A champion is hovered, but not locked in.</summary>
        NotLocked,

        /// <summary>A champion is locked in.</summary>
        Picked
    }
}

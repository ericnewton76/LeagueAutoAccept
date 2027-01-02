namespace LeagueAutoAccept.GameModes
{
    /// <summary>How far the ban of the player is in the current champ select.</summary>
    internal enum BanState
    {
        /// <summary>The app has not hovered a ban.</summary>
        NotPicked,

        /// <summary>A ban is hovered, but not locked in. In Arena that can be banning no one.</summary>
        NotLocked,

        /// <summary>The ban is locked in.</summary>
        Picked
    }
}

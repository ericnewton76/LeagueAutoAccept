using System;

namespace LeagueAutoAccept.GameModes
{
    internal enum NextActionKind
    {
        /// <summary>Accept the game that was found.</summary>
        Accept,

        HoverPick,
        LockPick,

        /// <summary>Pick once it is the player's turn.</summary>
        PickOnTurn,

        HoverBan,
        LockBan,

        /// <summary>Ban once it is the player's turn.</summary>
        BanOnTurn,

        /// <summary>It is the player's turn, and the app has nothing that it can pick.</summary>
        PlayerPicks,

        /// <summary>It is the player's turn, and the app has nothing that it can ban.</summary>
        PlayerBans
    }

    /// <summary>What the app does next in League if nothing changes, to show it to the user.</summary>
    /// <param name="ChampionId">0 or less for bravery, banning no one, and where there is no champion.</param>
    /// <param name="ChampionName">Null if it isn't known.</param>
    /// <param name="DueAt">When it happens, on the clock of <see cref="Environment.TickCount64"/>, or null if that isn't known.</param>
    internal sealed record NextAction(NextActionKind Kind, int ChampionId = 0, string ChampionName = null, long? DueAt = null)
    {
        /// <summary>What League calls picking a random champion in Arena.</summary>
        public const int Bravery = -3;

        /// <summary>Null if it isn't known when it happens.</summary>
        public long? MillisecondsLeft => DueAt == null ? null : Math.Max(0, DueAt.Value - Environment.TickCount64);

        /// <summary>Whether it is the same action, maybe at another time.</summary>
        public bool IsSameAs(NextAction other) => other != null && this with { DueAt = null } == other with { DueAt = null };
    }
}

using System.Collections.Generic;

namespace LeagueAutoAccept
{
    /// <summary>
    /// The picks of versions up to 3.7: two champions for whichever role the player preferred, two for their second
    /// choice, and one pair of spells. Only read, to import them. The names are the ones in the settings file.
    /// </summary>
    internal sealed class OldPicks
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        public Choice PrimaryChampion = new();
        public Choice PrimaryRunes = new();
        public Choice PrimaryBackupChampion = new();
        public Choice PrimaryBackupRunes = new();
        public Choice SecondaryChampion = new();
        public Choice SecondaryRunes = new();
        public Choice SecondaryBackupChampion = new();
        public Choice SecondaryBackupRunes = new();
        public Choice Spell1 = new();
        public Choice Spell2 = new();

        /// <summary>
        /// Uses the primary champions for every role, which is when they were used. The secondary ones have no place:
        /// the old settings don't say which role they are for, and they would be picked in the wrong one.
        /// </summary>
        public void CopyTo(SettingsData data)
        {
            foreach (Role role in RolePicks.Roles)
            {
                List<ChampionPick> picks = data.PicksFor(role);
                Copy(PrimaryChampion, PrimaryRunes, picks[0]);
                Copy(PrimaryBackupChampion, PrimaryBackupRunes, picks[1]);
                foreach (ChampionPick pick in picks)
                {
                    pick.Spell1.Set(Spell1.Name, Spell1.Id);
                    pick.Spell2.Set(Spell2.Name, Spell2.Id);
                }
            }

            if (SecondaryChampion.IsSelected || SecondaryBackupChampion.IsSelected)
            {
                Log.Warn("The secondary champions {0} and {1} aren't imported, because their role isn't known.",
                    SecondaryChampion.Name, SecondaryBackupChampion.Name);
            }
        }

        private static void Copy(Choice champion, Choice runes, ChampionPick pick)
        {
            pick.Champion.Set(champion.Name, champion.Id);
            pick.Runes.Set(runes.Name, runes.Id);
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace LeagueAutoAccept
{
    /// <summary>A chosen champion, rune page or summoner spell.</summary>
    internal sealed class Choice
    {
        public string Name { get; set; } = "Unselected";

        public string Id { get; set; } = "0";
    }

    /// <summary>
    /// Everything that is kept in the settings file, with the defaults. Each field is one property in the JSON,
    /// so renaming a field loses its saved value.
    /// </summary>
    internal sealed class SettingsData
    {
        public const int CrowdFavouriteCount = 5;

        public Choice PrimaryChampion = new();
        public Choice PrimaryRunes = new();
        public Choice PrimaryBackupChampion = new();
        public Choice PrimaryBackupRunes = new();
        public Choice SecondaryChampion = new();
        public Choice SecondaryRunes = new();
        public Choice SecondaryBackupChampion = new();
        public Choice SecondaryBackupRunes = new();
        public Choice Ban = new();
        public Choice BackupBan = new();
        public Choice Spell1 = new();
        public Choice Spell2 = new();

        public bool Bravery;
        public bool BanCrowdFavourite;
        public List<Choice> CrowdFavourites = Enumerable.Range(0, CrowdFavouriteCount).Select(_ => new Choice()).ToList();

        public List<string> ChatMessages = new();

        public bool AutoAcceptOn;
        public bool PreloadData;
        public bool InstaLock;
        public bool InstaBan;
        public bool DisableUpdateCheck;
        public bool AutoPickOrderTrade;
        public bool InstantHover;
        public bool AutoRestartQueue;
        public bool CancelQueueAfterDodge;

        /// <summary>Null until the user chooses one or it is taken from the League client.</summary>
        public string Language;

        // All in milliseconds
        public int PickHoverDelay = 10000;
        public int PickLockDelayStart = 999999999;
        public int PickLockDelayEnd = 1000;
        public int BanHoverDelay = 1500;
        public int BanLockDelayStart = 999999999;
        public int BanLockDelayEnd = 1000;
        public int MaxQueueTime = 300000;
        public int ChatMessagesDelay = 100;
    }
}

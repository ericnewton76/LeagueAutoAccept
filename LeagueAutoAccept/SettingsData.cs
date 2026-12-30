using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace LeagueAutoAccept
{
    /// <summary>A chosen champion, rune page or summoner spell.</summary>
    internal sealed class Choice
    {
        public const string NoName = "Unselected";
        public const string NoId = "0";

        public string Name { get; set; } = NoName;

        public string Id { get; set; } = NoId;

        [JsonIgnore]
        public bool IsSelected => Id != NoId;

        public void Set(string name, string id)
        {
            Name = name;
            Id = id;
        }
    }

    /// <summary>
    /// Everything that is kept in the settings file, with the defaults. Each field is one property in the JSON,
    /// so renaming a field loses its saved value.
    /// </summary>
    internal sealed class SettingsData
    {
        public const int CrowdFavouriteCount = 5;

        /// <summary>How long League lets players accept a game.</summary>
        public const int MaxAcceptDelaySeconds = 10;

        /// <summary>The longest delay that can be set, which is long enough to mean never.</summary>
        public const int MaxDelaySeconds = 999999;

        // One field for each role, so that a value that can't be read only loses that role
        public List<ChampionPick> TopPicks = RolePicks.CreateDefault(Role.Top);
        public List<ChampionPick> JunglePicks = RolePicks.CreateDefault(Role.Jungle);
        public List<ChampionPick> MiddlePicks = RolePicks.CreateDefault(Role.Middle);
        public List<ChampionPick> BottomPicks = RolePicks.CreateDefault(Role.Bottom);
        public List<ChampionPick> SupportPicks = RolePicks.CreateDefault(Role.Support);

        /// <summary>Shows the picks of all roles, instead of only the two that the player queues for.</summary>
        public bool ShowEveryRole;

        /// <summary>The roles last selected in the lobby, or null if they aren't known yet. Any means Fill.</summary>
        public Role? PrimaryRole;
        public Role? SecondaryRole;

        // In order of priority
        public List<Choice> TopBans = RolePicks.CreateBans();
        public List<Choice> JungleBans = RolePicks.CreateBans();
        public List<Choice> MiddleBans = RolePicks.CreateBans();
        public List<Choice> BottomBans = RolePicks.CreateBans();
        public List<Choice> SupportBans = RolePicks.CreateBans();

        public bool Bravery;
        public bool BanCrowdFavourite;
        public List<Choice> CrowdFavourites = Enumerable.Range(0, CrowdFavouriteCount).Select(_ => new Choice()).ToList();

        public List<string> ChatMessages = new();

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

        public int AcceptDelaySeconds = 7;
        public int PickHoverDelaySeconds = 10;
        public int PickLockDelayStartSeconds = MaxDelaySeconds;
        public int PickLockDelayEndSeconds = 1;
        public int BanHoverDelaySeconds = 2;
        public int BanLockDelayStartSeconds = MaxDelaySeconds;
        public int BanLockDelayEndSeconds = 1;
        public int MaxQueueTimeSeconds = 300;
        public int ChatMessagesDelaySeconds = 1;

        /// <summary>
        /// For delays saved before they were in seconds. Rounds up, because locking in 0 seconds before the end is a dodge.
        /// </summary>
        public static int ToSeconds(int milliseconds) => (int)Math.Clamp((milliseconds + 999L) / 1000, 0, MaxDelaySeconds);

        public List<ChampionPick> PicksFor(Role role) => role switch
        {
            Role.Top => TopPicks,
            Role.Jungle => JunglePicks,
            Role.Middle => MiddlePicks,
            Role.Bottom => BottomPicks,
            Role.Support => SupportPicks,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
        };

        public List<Choice> BansFor(Role role) => role switch
        {
            Role.Top => TopBans,
            Role.Jungle => JungleBans,
            Role.Middle => MiddleBans,
            Role.Bottom => BottomBans,
            Role.Support => SupportBans,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
        };
    }
}

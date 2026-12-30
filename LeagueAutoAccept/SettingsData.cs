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

        /// <summary>The longest delay that can be set.</summary>
        public const int MaxDelaySeconds = 999999;

        /// <summary>For the delays that don't have to end.</summary>
        public const int Never = -1;

        // One field for each role, so that a value that can't be read only loses that role
        public List<ChampionPick> TopPicks = RolePicks.CreateDefault(Role.Top);
        public List<ChampionPick> JunglePicks = RolePicks.CreateDefault(Role.Jungle);
        public List<ChampionPick> MiddlePicks = RolePicks.CreateDefault(Role.Middle);
        public List<ChampionPick> BottomPicks = RolePicks.CreateDefault(Role.Bottom);
        public List<ChampionPick> SupportPicks = RolePicks.CreateDefault(Role.Support);

        /// <summary>Shows the picks of all roles, instead of only the two that the player queues for.</summary>
        public readonly BoolSetting ShowEveryRole = new();

        /// <summary>The roles last selected in the lobby, or null if they aren't known yet. Any means Fill.</summary>
        public Role? PrimaryRole;
        public Role? SecondaryRole;

        // In order of priority
        public List<Choice> TopBans = RolePicks.CreateBans();
        public List<Choice> JungleBans = RolePicks.CreateBans();
        public List<Choice> MiddleBans = RolePicks.CreateBans();
        public List<Choice> BottomBans = RolePicks.CreateBans();
        public List<Choice> SupportBans = RolePicks.CreateBans();

        public readonly BoolSetting Bravery = new();
        public readonly BoolSetting BanCrowdFavourite = new();
        public List<Choice> CrowdFavourites = Enumerable.Range(0, CrowdFavouriteCount).Select(_ => new Choice()).ToList();

        public List<string> ChatMessages = new();

        public readonly BoolSetting PreloadData = new() { NeedsSaving = true };
        public readonly BoolSetting InstaLock = new();
        public readonly BoolSetting InstaBan = new();
        public readonly BoolSetting DisableUpdateCheck = new() { NeedsSaving = true };
        public readonly BoolSetting AutoPickOrderTrade = new();
        public readonly BoolSetting InstantHover = new();
        public readonly BoolSetting AutoRestartQueue = new();
        public readonly BoolSetting CancelQueueAfterDodge = new();

        /// <summary>Null until the user chooses one or it is taken from the League client.</summary>
        public string Language;

        public readonly IntSetting AcceptDelaySeconds = new(0, MaxAcceptDelaySeconds, 7);
        public readonly IntSetting PickHoverDelaySeconds = new(0, MaxDelaySeconds, 10);
        public readonly IntSetting PickLockDelayStartSeconds = new(0, MaxDelaySeconds, Never, new SpecialValue(Never, "never"));
        public readonly IntSetting PickLockDelayEndSeconds = new(0, MaxDelaySeconds, 1);
        public readonly IntSetting BanHoverDelaySeconds = new(0, MaxDelaySeconds, 2);
        public readonly IntSetting BanLockDelayStartSeconds = new(0, MaxDelaySeconds, Never, new SpecialValue(Never, "never"));
        public readonly IntSetting BanLockDelayEndSeconds = new(0, MaxDelaySeconds, 1);
        public readonly IntSetting MaxQueueTimeSeconds = new(0, MaxDelaySeconds, 300);
        public readonly IntSetting ChatMessagesDelaySeconds = new(0, MaxDelaySeconds, 1);

        /// <summary>
        /// For delays saved before they were in seconds. Rounds up, because locking in 0 seconds before the end is a dodge.
        /// </summary>
        public static int ToSeconds(int milliseconds) => (int)Math.Clamp((milliseconds + 999L) / 1000, 0, MaxDelaySeconds);

        /// <summary>For settings saved when the longest delay was used to mean never.</summary>
        public void ConvertOldNever()
        {
            foreach (IntSetting delay in new[] { PickLockDelayStartSeconds, BanLockDelayStartSeconds })
            {
                if (delay.Value == MaxDelaySeconds)
                {
                    delay.Value = Never;
                }
            }
        }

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

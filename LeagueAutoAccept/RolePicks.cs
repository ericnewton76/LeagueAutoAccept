using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace LeagueAutoAccept
{
    /// <summary>The roles, in the order that they are shown.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    internal enum Role
    {
        Top,
        Jungle,
        Middle,
        Bottom,
        Support,

        /// <summary>For modes that don't assign a role, and for roles that nothing is chosen for.</summary>
        Any
    }

    /// <summary>A champion, with the rune page and summoner spells to play it with.</summary>
    internal sealed class ChampionPick
    {
        public Choice Champion { get; set; } = new();

        public Choice Runes { get; set; } = new();

        public Choice Spell1 { get; set; } = new();

        public Choice Spell2 { get; set; } = new();
    }

    /// <summary>Decides what to play in a role.</summary>
    internal static class RolePicks
    {
        /// <summary>The first pick and its alternates, for when a champion is banned or taken.</summary>
        public const int Count = 3;

        /// <summary>The first ban and its alternate, for when a champion is banned already or a teammate wants it.</summary>
        public const int BanCount = 2;

        /// <param name="assignedPosition">The position as League names it, which is empty in modes without roles.</param>
        public static Role ParseRole(string assignedPosition) => assignedPosition?.ToLowerInvariant() switch
        {
            "top" => Role.Top,
            "jungle" => Role.Jungle,
            "middle" => Role.Middle,
            "bottom" => Role.Bottom,
            "utility" => Role.Support,
            _ => Role.Any
        };

        public static List<Choice> CreateBans() => Enumerable.Range(0, BanCount).Select(_ => new Choice()).ToList();

        public static List<ChampionPick> CreateDefault(Role role)
        {
            var picks = Enumerable.Range(0, Count).Select(_ => new ChampionPick()).ToList();
            if (role == Role.Jungle)
            {
                picks.ForEach(SummonerSpells.AddSmite);
            }
            return picks;
        }

        /// <summary>Reads a role that the player queues for. Fill is any role, and null means none is selected.</summary>
        public static Role? ParseQueuedRole(string preference) => preference?.ToUpperInvariant() switch
        {
            null or "" or "UNSELECTED" => null,
            _ => ParseRole(preference)
        };

        /// <summary>
        /// Whether to use the picks of all roles, instead of only the two that the player queues for. Always so if
        /// these aren't known yet, or if the player queues as Fill.
        /// </summary>
        public static bool UsesEveryRole(SettingsData settings)
        {
            return settings.ShowEveryRole
                || settings.PrimaryRole is null or Role.Any
                || settings.SecondaryRole is null or Role.Any;
        }

        private static bool HasFallback(SettingsData settings)
        {
            return settings.AnyRolePicks.Any(pick => IsEmpty(pick) == false)
                || settings.AnyRoleBans.Any(ban => ban.IsSelected);
        }

        /// <summary>Every role, or the two that the player queues for. The fallback is added to those if it's in use.</summary>
        public static Role[] RolesToShow(SettingsData settings)
        {
            if (UsesEveryRole(settings))
            {
                return Enum.GetValues<Role>();
            }

            IEnumerable<Role> roles = new[] { settings.PrimaryRole.Value, settings.SecondaryRole.Value }.Distinct();
            return (HasFallback(settings) ? roles.Append(Role.Any) : roles).ToArray();
        }

        /// <summary>
        /// Whether League assigned a role that the player didn't queue for and there is no fallback, so that they pick
        /// for themselves.
        /// </summary>
        public static bool IsLeftToPlayer(SettingsData settings, Role role)
        {
            return role != Role.Any && HasFallback(settings) == false && RolesToShow(settings).Contains(role) == false;
        }

        // What is saved for a role that isn't shown isn't used either
        private static Role RoleOrFallback(SettingsData settings, Role role)
        {
            return RolesToShow(settings).Contains(role) ? role : Role.Any;
        }

        /// <summary>
        /// The picks to use for a role. A role that nothing is chosen for uses the ones for any role. There are none
        /// if the role is left to the player.
        /// </summary>
        public static IReadOnlyList<ChampionPick> For(SettingsData settings, Role role)
        {
            if (IsLeftToPlayer(settings, role))
            {
                return Array.Empty<ChampionPick>();
            }
            List<ChampionPick> picks = settings.PicksFor(RoleOrFallback(settings, role));
            return picks.Any(pick => IsEmpty(pick) == false) ? picks : settings.PicksFor(Role.Any);
        }

        /// <summary>The bans to use for a role, in order of priority. They follow the same rules as the picks.</summary>
        public static IReadOnlyList<Choice> BansFor(SettingsData settings, Role role)
        {
            if (IsLeftToPlayer(settings, role))
            {
                return Array.Empty<Choice>();
            }

            List<Choice> bans = settings.BansFor(RoleOrFallback(settings, role));
            return bans.Any(ban => ban.IsSelected) ? bans : settings.BansFor(Role.Any);
        }

        /// <summary>Whether nothing is chosen. Smite on its own doesn't count, because junglers always have it.</summary>
        public static bool IsEmpty(ChampionPick pick)
        {
            return pick.Champion.IsSelected == false
                && pick.Runes.IsSelected == false
                && new[] { pick.Spell1, pick.Spell2 }.All(spell => spell.IsSelected == false || spell.Id == SummonerSpells.SmiteId);
        }

        /// <summary>The runes and spells for a champion that isn't one of the picks.</summary>
        public static ChampionPick WithoutChampion(IEnumerable<ChampionPick> picks)
        {
            return picks.FirstOrDefault(pick => pick.Champion.IsSelected == false && IsEmpty(pick) == false) ?? new ChampionPick();
        }
    }

    internal static class SummonerSpells
    {
        public const string SmiteId = "11";

        private const int Smite = 11;
        private const int Flash = 4;

        /// <summary>
        /// Chooses a spell. If the other slot has it already, the slots are swapped. A jungler's Smite moves to the
        /// other slot instead of being replaced.
        /// </summary>
        public static void Select(Choice slot, Choice otherSlot, string name, string id, bool needsSmite)
        {
            // Also by name, because the other slot can have the same spell with the id of another game mode
            bool isInOtherSlot = id != Choice.NoId && (id == otherSlot.Id || name == otherSlot.Name);
            bool isSmiteLost = needsSmite && slot.Id == SmiteId && id != SmiteId;
            if (isInOtherSlot || isSmiteLost)
            {
                otherSlot.Set(slot.Name, slot.Id);
            }
            slot.Set(name, id);
        }

        /// <summary>Makes sure that one of the spells is Smite. Keeps Flash if there is a choice.</summary>
        public static void AddSmite(ChampionPick pick)
        {
            if (pick.Spell1.Id == SmiteId || pick.Spell2.Id == SmiteId)
            {
                return;
            }

            bool isFirst = SlotForSmite(ToInt(pick.Spell1.Id), ToInt(pick.Spell2.Id), ToInt(pick.Spell1.Id), ToInt(pick.Spell2.Id)) == 1;
            (isFirst ? pick.Spell1 : pick.Spell2).Set("Smite", SmiteId);
        }

        /// <summary>Clears Smite, for the roles that can't have it.</summary>
        public static void RemoveSmite(ChampionPick pick)
        {
            foreach (Choice spell in new[] { pick.Spell1, pick.Spell2 })
            {
                // Also by name, because older versions could save the id of another game mode
                if (spell.Id == SmiteId || spell.Name == "Smite")
                {
                    spell.Set(Choice.NoName, Choice.NoId);
                }
            }
        }

        /// <summary>Works out both spells, because League doesn't allow the same one twice. 0 means none.</summary>
        /// <param name="wanted1">The chosen spell, or 0 to keep the current one.</param>
        /// <param name="wanted2">The chosen spell, or 0 to keep the current one.</param>
        public static (int Spell1, int Spell2) Resolve(int wanted1, int wanted2, int current1, int current2, bool needsSmite)
        {
            if (wanted1 == wanted2)
            {
                wanted2 = 0;
            }

            int spell1 = wanted1 != 0 ? wanted1 : current1;
            int spell2 = wanted2 != 0 ? wanted2 : current2;
            if (spell1 == spell2)
            {
                // The chosen spell is currently in the other slot, so swap them
                if (wanted1 != 0)
                {
                    spell2 = current1;
                }
                else
                {
                    spell1 = current2;
                }
            }

            // With only Smite chosen, it must not cost the player Flash
            if (wanted1 == Smite && wanted2 == 0 && current1 == Flash)
            {
                spell2 = Flash;
            }
            else if (wanted2 == Smite && wanted1 == 0 && current2 == Flash)
            {
                spell1 = Flash;
            }

            if (needsSmite && spell1 != Smite && spell2 != Smite)
            {
                if (SlotForSmite(wanted1, wanted2, spell1, spell2) == 1)
                {
                    spell1 = Smite;
                }
                else
                {
                    spell2 = Smite;
                }
            }
            return (spell1, spell2);
        }

        // A slot that nothing is chosen for goes first, and then the one that isn't Flash
        private static int SlotForSmite(int wanted1, int wanted2, int spell1, int spell2)
        {
            if ((wanted1 == 0) != (wanted2 == 0))
            {
                return wanted1 == 0 ? 1 : 2;
            }
            return spell1 == Flash ? 2 : 1;
        }

        private static int ToInt(string id) => int.TryParse(id, out int value) ? value : 0;
    }
}

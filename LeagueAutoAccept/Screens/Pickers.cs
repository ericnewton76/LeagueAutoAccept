using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The pickers. Each saves its choice in the setting it is given.</summary>
    internal static class Pickers
    {
        // League's champions with higher ids only exist in special game modes
        private const int FirstSpecialChampionId = 10000;

        // Room for the names of recommended runes
        private const int RuneColumnWidth = 90;

        public static PickerScreen<LeagueItem> Champions(Choice setting) => Champions(isBan: false, champion => SettingsStore.select(setting, champion.name, champion.id));

        /// <summary>The champion of a pick, instead of one without runes.</summary>
        public static PickerScreen<LeagueItem> Champions(ChampionPick pick) => Champions(isBan: false, champion => SettingsStore.selectChampion(pick, champion.name, champion.id));

        public static PickerScreen<LeagueItem> Bans(Choice setting) => Champions(isBan: true, champion => SettingsStore.select(setting, champion.name, champion.id));

        /// <summary>The pages that the user made, and then the ones that League recommends for the champion.</summary>
        public static PickerScreen<LeagueItem> Runes(ChampionPick pick, Role role)
        {
            // Asked for each time, because they are only for this champion and change with patches
            bool hasChampion = pick.Champion.IsSelected;
            var recommended = new List<LeagueItem>();
            return new(new PickerSource<LeagueItem>
            {
                Name = rune => recommended.Contains(rune) ? Strings.Get("recommended") + ": " + rune.name : rune.name,
                IsLoaded = () => hasChampion == false && LeagueData.runesList.Count > 0,
                Load = status =>
                {
                    if (LeagueData.loadRunesList(status) == false)
                    {
                        return false;
                    }
                    if (hasChampion)
                    {
                        using (status.ShowWhile(Strings.Get("getting_runes_list")))
                        {
                            recommended = RecommendedRunes.Load(pick.Champion.Id, role);
                        }
                    }
                    return true;
                },
                Items = () => LeagueData.runesList.Prepend(Unselected).Concat(recommended).ToList(),
                FailedKey = "failed_load_runes",
                MaximumColumnWidth = RuneColumnWidth
            }, rune => SettingsStore.select(pick.Runes, rune.name, rune.id));
        }

        /// <param name="otherSetting">The spell in the other slot, which is swapped if it's the same one.</param>
        /// <param name="needsSmite">Whether one of the two has to be Smite. It isn't offered otherwise.</param>
        public static PickerScreen<SummonerSpell> Spells(Choice setting, Choice otherSetting, bool needsSmite)
        {
            // Null unless League doesn't answer
            List<SummonerSpell> cached = null;
            return new(new PickerSource<SummonerSpell>
            {
                Name = spell => spell.name,
                IsLoaded = () => LeagueData.spellsSorted.Count > 0,
                Load = status =>
                {
                    if (LeagueData.loadSpellsList(status))
                    {
                        return true;
                    }
                    cached = LeagueCache.LoadSpells();
                    return cached.Count > 0;
                },
                Items = () => (cached ?? LeagueData.uniqueSpells()).Where(spell => needsSmite || spell.id != SummonerSpells.SmiteId).Prepend(new SummonerSpell { name = "Unselected", id = "0" }).ToList(),
                FailedKey = "failed_load_spells"
            }, spell => SettingsStore.selectSpell(setting, otherSetting, spell.name, spell.id, needsSmite));
        }

        private static LeagueItem Unselected => new() { name = "Unselected", id = "0" };

        private static PickerScreen<LeagueItem> Champions(bool isBan, Action<LeagueItem> choose)
        {
            // Null unless League doesn't answer
            List<LeagueItem> cached = null;
            return new(new PickerSource<LeagueItem>
            {
                Name = champion => champion.name,
                IsLoaded = () => LeagueData.champsSorted.Count > 0,
                Load = status =>
                {
                    if (LeagueData.loadChampionsList(status))
                    {
                        return true;
                    }
                    cached = LeagueCache.LoadChampions();
                    return cached.Count > 0;
                },
                Items = () => GetChampions(cached ?? LeagueData.champsSorted, isBan, isAvailabilityKnown: cached == null),
                FailedKey = "failed_load_champions"
            }, choose);
        }

        private static List<LeagueItem> GetChampions(List<LeagueItem> all, bool isBan, bool isAvailabilityKnown)
        {
            var champions = new List<LeagueItem> { Unselected };
            if (isBan)
            {
                champions.Add(new LeagueItem { name = "None", id = "-1" });
            }

            // Only available champions can be picked, but any normal one can be banned. While League is closed, every
            // normal one is offered, because the player may have got it or it may be free since the list was saved.
            champions.AddRange(all.Where(champion =>
                champion.free || ((isBan || isAvailabilityKnown == false) && int.Parse(champion.id) < FirstSpecialChampionId)));
            return champions;
        }
    }
}

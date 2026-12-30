using System;
using System.Collections.Generic;
using System.Linq;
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

        public static PickerScreen<itemList> Champions(Choice setting) => Champions(isBan: false, champion => SettingsStore.select(setting, champion.name, champion.id));

        /// <summary>The champion of a pick, instead of one without runes.</summary>
        public static PickerScreen<itemList> Champions(ChampionPick pick) => Champions(isBan: false, champion => SettingsStore.selectChampion(pick, champion.name, champion.id));

        public static PickerScreen<itemList> Bans(Choice setting) => Champions(isBan: true, champion => SettingsStore.select(setting, champion.name, champion.id));

        /// <summary>The pages that the user made, and then the ones that League recommends for the champion.</summary>
        public static PickerScreen<itemList> Runes(ChampionPick pick, Role role)
        {
            // Asked for each time, because they are only for this champion and change with patches
            bool hasChampion = pick.Champion.IsSelected;
            var recommended = new List<itemList>();
            return new(new PickerSource<itemList>
            {
                Name = rune => recommended.Contains(rune) ? Strings.Get("recommended") + ": " + rune.name : rune.name,
                IsLoaded = () => hasChampion == false && Data.runesList.Count > 0,
                Load = status =>
                {
                    if (Data.loadRunesList(status) == false)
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
                Items = () => Data.runesList.Prepend(Unselected).Concat(recommended).ToList(),
                FailedKey = "failed_load_runes",
                MaximumColumnWidth = RuneColumnWidth
            }, rune => SettingsStore.select(pick.Runes, rune.name, rune.id));
        }

        /// <param name="otherSetting">The spell in the other slot, which is swapped if it's the same one.</param>
        /// <param name="needsSmite">Whether one of the two has to be Smite. It isn't offered otherwise.</param>
        public static PickerScreen<spellList> Spells(Choice setting, Choice otherSetting, bool needsSmite) => new(new PickerSource<spellList>
        {
            Name = spell => spell.name,
            IsLoaded = () => Data.spellsSorted.Count > 0,
            Load = Data.loadSpellsList,
            Items = () => Data.uniqueSpells().Where(spell => needsSmite || spell.id != SummonerSpells.SmiteId).Prepend(new spellList { name = "Unselected", id = "0" }).ToList(),
            FailedKey = "failed_load_spells"
        }, spell => SettingsStore.selectSpell(setting, otherSetting, spell.name, spell.id, needsSmite));

        private static itemList Unselected => new() { name = "Unselected", id = "0" };

        private static PickerScreen<itemList> Champions(bool isBan, Action<itemList> choose) => new(new PickerSource<itemList>
        {
            Name = champion => champion.name,
            IsLoaded = () => Data.champsSorted.Count > 0,
            Load = Data.loadChampionsList,
            Items = () => GetChampions(isBan),
            FailedKey = "failed_load_champions"
        }, choose);

        private static List<itemList> GetChampions(bool isBan)
        {
            var champions = new List<itemList> { Unselected };
            if (isBan)
            {
                champions.Add(new itemList { name = "None", id = "-1" });
            }

            // Only available champions can be picked, but any normal one can be banned
            champions.AddRange(Data.champsSorted.Where(champion =>
                champion.free || (isBan && int.Parse(champion.id) < FirstSpecialChampionId)));
            return champions;
        }
    }
}

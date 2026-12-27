using System.Collections.Generic;
using System.Linq;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The pickers. Each saves its choice in the setting it is given.</summary>
    internal static class Pickers
    {
        // League's champions with higher ids only exist in special game modes
        private const int FirstSpecialChampionId = 10000;

        public static PickerScreen<itemList> Champions(string[] setting) => Champions(setting, isBan: false);

        public static PickerScreen<itemList> Bans(string[] setting) => Champions(setting, isBan: true);

        public static PickerScreen<itemList> Runes(string[] setting) => new(new PickerSource<itemList>
        {
            Name = rune => rune.name,
            IsLoaded = () => Data.runesList.Count > 0,
            Load = Data.loadRunesList,
            Items = () => Data.runesList.Prepend(Unselected).ToList(),
            FailedKey = "failed_load_runes"
        }, rune => Settings.select(setting, rune.name, rune.id));

        public static PickerScreen<spellList> Spells(string[] setting) => new(new PickerSource<spellList>
        {
            Name = spell => spell.name,
            IsLoaded = () => Data.spellsSorted.Count > 0,
            Load = Data.loadSpellsList,
            Items = () => Data.spellsSorted.Prepend(new spellList { name = "Unselected", id = "0" }).ToList(),
            FailedKey = "failed_load_spells"
        }, spell => Settings.select(setting, spell.name, spell.id));

        private static itemList Unselected => new() { name = "Unselected", id = "0" };

        private static PickerScreen<itemList> Champions(string[] setting, bool isBan) => new(new PickerSource<itemList>
        {
            Name = champion => champion.name,
            IsLoaded = () => Data.champsSorted.Count > 0,
            Load = Data.loadChampionsList,
            Items = () => GetChampions(isBan),
            FailedKey = "failed_load_champions"
        }, champion => Settings.select(setting, champion.name, champion.id));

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

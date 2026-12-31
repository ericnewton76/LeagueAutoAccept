using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.LCU
{
    /// <summary>
    /// A file with the champions and summoner spells that League listed last, to choose from while it is closed. Only has
    /// what is the same for every account, so not which champions the player owns.
    /// </summary>
    internal static class LeagueCache
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

        // A picker can load a list while the other one is loaded in the background
        private static readonly object Lock = new();

        internal static string FilePath => Path.Combine(SettingsJsonFile.folder, "LeagueAutoAccept.league-data.json");

        private static string TemporaryPath => FilePath + ".tmp";

        public static void SaveChampions(IEnumerable<LeagueItem> champions)
        {
            List<Entry> entries = champions.Select(champion => new Entry(champion.name, champion.id)).ToList();
            Save(content => content with { Champions = entries });
        }

        /// <param name="spells">With each name once.</param>
        public static void SaveSpells(IEnumerable<SummonerSpell> spells)
        {
            List<Entry> entries = spells.Select(spell => new Entry(spell.name, spell.id)).ToList();
            Save(content => content with { Spells = entries });
        }

        /// <returns>Empty if there are none. None is marked as available, because that isn't known.</returns>
        public static List<LeagueItem> LoadChampions()
        {
            return Valid(Load().Champions).Select(entry => new LeagueItem { name = entry.Name, id = entry.Id }).ToList();
        }

        /// <returns>Without their game modes, or empty if there are none.</returns>
        public static List<SummonerSpell> LoadSpells()
        {
            return Valid(Load().Spells).Select(entry => new SummonerSpell { name = entry.Name, id = entry.Id }).ToList();
        }

        private static IEnumerable<Entry> Valid(List<Entry> entries)
        {
            return (entries ?? new List<Entry>()).Where(entry => string.IsNullOrEmpty(entry?.Name) == false && int.TryParse(entry.Id, out _));
        }

        private static Content Load()
        {
            lock (Lock)
            {
                try
                {
                    if (File.Exists(FilePath))
                    {
                        return JsonSerializer.Deserialize<Content>(File.ReadAllText(FilePath), Options) ?? new Content();
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
                {
                    // The next time that League opens replaces it
                    Log.Warn(ex, "Failed to read {0}.", FilePath);
                }
                return new Content();
            }
        }

        private static void Save(Func<Content, Content> change)
        {
            lock (Lock)
            {
                try
                {
                    // Written next to the real file first, so that a crash halfway can't leave a partial one
                    File.WriteAllText(TemporaryPath, JsonSerializer.Serialize(change(Load()), Options));
                    File.Move(TemporaryPath, FilePath, overwrite: true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Log.Warn(ex, "Failed to write {0}.", FilePath);
                }
            }
        }

        private sealed record Entry(string Name, string Id);

        private sealed record Content(List<Entry> Champions = null, List<Entry> Spells = null);
    }
}

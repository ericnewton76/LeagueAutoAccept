using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace LeagueAutoAccept
{
    public class itemList
    {
        public string name { get; set; }
        public string id { get; set; }
        public bool free { get; set; }
    }

    public class spellList
    {
        public string name { get; set; }
        public string id { get; set; }
        public List<string> gameModes { get; set; } = new();
    }

    internal class Data
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        public static List<itemList> champsSorted = new List<itemList>();
        public static List<itemList> runesList = new List<itemList>();
        public static List<spellList> spellsSorted = new List<spellList>();

        public static long currentSummonerId = 0;
        public static string currentChatId = "";

        // Goes up when the data is forgotten, so that a load that started before that can tell
        private static readonly object generationLock = new();
        private static int generation;

        /// <summary>Forgets everything that came from League, because another account may log in next.</summary>
        public static void clear()
        {
            lock (generationLock)
            {
                generation++;
                // New lists, because the UI thread may be reading the old ones
                champsSorted = new List<itemList>();
                runesList = new List<itemList>();
                spellsSorted = new List<spellList>();
                currentSummonerId = 0;
            }
        }

        private static int currentGeneration()
        {
            lock (generationLock)
            {
                return generation;
            }
        }

        /// <summary>Stores what was loaded, unless the data was forgotten since the load started.</summary>
        /// <returns>Whether it was stored.</returns>
        private static bool store(int loadGeneration, Action change)
        {
            lock (generationLock)
            {
                if (generation != loadGeneration)
                {
                    Log.Info("League closed during a load, so the result is discarded.");
                    return false;
                }
                change();
                return true;
            }
        }

        public static bool loadSummonerId(IStatusDisplay status)
        {
            int loadGeneration = currentGeneration();
            Log.Debug("currentSummonerId={0}", currentSummonerId);
            if (currentSummonerId == 0)
            {
                Log.Info("Loading summonerId from service");
                ClientResult<LCUTypes.LolSummonerV1CurrentSummoner> currentSummoner;
                using (status.ShowWhile(Strings.Get("getting_summoner_id")))
                {
                    currentSummoner = LeagueClients.Current.GetCurrentSummoner();
                }
                if (currentSummoner.IsSuccess == false)
                {
                    Log.Warn("Failed to load summoner id. statusCode={0}", currentSummoner.Status);
                    return false;
                }
                return store(loadGeneration, () => currentSummonerId = currentSummoner.Value.SummonerId);
            }
            return true;
        }

        public static bool loadPlayerChatId()
        {
            int loadGeneration = currentGeneration();
            var chatProfileResp = LeagueClients.Current.GetChatProfile();
            if (chatProfileResp.IsSuccess == false)
            {
                Log.Warn("Failed to load player chat id. statusCode={0}", chatProfileResp.Status);
                return false;
            }
            return store(loadGeneration, () =>
            {
                currentChatId = chatProfileResp.Value.Id;
                currentSummonerId = chatProfileResp.Value.SummonerId;
            });
        }

        public static bool loadChampionsList(IStatusDisplay status)
        {
            int loadGeneration = currentGeneration();
            Log.Debug("champsSorted.Count={0}", champsSorted?.Count);
            if (!champsSorted.Any())
            {
                Log.Info("Loading available champions list from service");
                if (loadSummonerId(status) == false)
                {
                    return false;
                }

                List<itemList> champs = new List<itemList>();

                ClientResult<LCUTypes.LolChampionsInventoriesChampionsMinimalV1[]> ownedChampsResp;
                using (status.ShowWhile(Strings.Get("getting_champions_list")))
                {
                    ownedChampsResp = LeagueClients.Current.GetChampions(currentSummonerId);
                }
                if (ownedChampsResp.IsSuccess == false)
                {
                    Log.Warn("Failed to load champions list. statusCode={0}", ownedChampsResp.Status);
                    return false;
                }

                champs = ownedChampsResp.Value
                    .Where(x => x.Name != "None")
                    .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.OrderBy(x => x.Id).First())
                    .Select(x => {
                        bool isAvailable = x.Ownership.Owned || x.Ownership.XboxGPReward || x.FreeToPlay;
                        return new itemList() { name = x.Name, id = x.Id.ToString(), free = isAvailable };
                    })
                    .OrderBy(x => x.name)
                    .ToList();

                return store(loadGeneration, () => champsSorted = champs);
            }

            return true;
        }

        public static bool loadRunesList(IStatusDisplay status)
        {
            int loadGeneration = currentGeneration();
            Log.Debug("runesList.Count={0}", runesList?.Count);
            if (!runesList.Any())
            {
                if (loadSummonerId(status) == false)
                {
                    return false;
                }

                List<itemList> list = new List<itemList>();

                ClientResult<LCUTypes.LolPerksPagesV1[]> runesResp;
                using (status.ShowWhile(Strings.Get("getting_runes_list")))
                {
                    runesResp = LeagueClients.Current.GetRunePages();
                }
                if (runesResp.IsSuccess == false)
                {
                    Log.Warn("Failed to load runes list. statusCode={0}", runesResp.Status);
                    return false;
                }

                // Only the pages that the user made. League's own ones can't be edited, and temporary ones disappear.
                var userPages = runesResp.Value.Where(x => x.IsEditable && x.IsTemporary == false && RecommendedRunes.IsOwnPage(x) == false).ToList();
                Log.Info("Rune pages: {0}, made by the user: {1}", runesResp.Value.Length, userPages.Count);

                var pages = userPages
                    .Where(x => x.IsValid == true)
                    .Select(x => new itemList() { name = (string)x.Name, id = x.Id.ToStringInvariant(), free = true })
                    .ToList();
                return store(loadGeneration, () => runesList = pages);
            }

            return true;
        }

        public static bool loadSpellsList(IStatusDisplay status)
        {
            int loadGeneration = currentGeneration();
            Log.Debug("spellsSorted.Count={0}", spellsSorted?.Count);
            if (!spellsSorted.Any())
            {
                ClientResult<LCUTypes.LolGameDataSummonerSpellV1[]> spellsResp;
                using (status.ShowWhile(Strings.Get("getting_spells_list")))
                {
                    spellsResp = LeagueClients.Current.GetSummonerSpells();
                }
                if (spellsResp.IsSuccess == false)
                {
                    Log.Warn("Failed to load spells list. statusCode={0}", spellsResp.Status);
                    return false;
                }

                // Add to list with names and available gamemodes
                var spellsTmp = new List<spellList>(20);
                foreach (var spell in spellsResp.Value)
                {
                    if (spell == null)
                        continue;

                    var gameModes = spell.GameModes ?? new List<string>();

                    // Skip if array is spell has no available gamemodes
                    if (gameModes.Count == 0)
                        continue;

                    spellsTmp.Add(new spellList()
                    {
                        name = spell.Name,
                        id = spell.Id.ToString(),
                        gameModes = gameModes
                    });
                }

                // Remove spells from the list for gamemodes where the user has no choice
                foreach (var spell in spellsTmp.ToList())
                {
                    foreach (var mode in spell.gameModes.ToList())
                    {
                        int count = 0;

                        foreach (var otherSpell in spellsTmp)
                        {
                            if (otherSpell.gameModes.Contains(mode))
                                count++;
                        }
                        if (count <= 2)
                            spell.gameModes.Remove(mode);
                    }
                    if (spell.gameModes.Count == 0)
                        spellsTmp.Remove(spell);
                }
                return store(loadGeneration, () => spellsSorted = spellsTmp);
            }
            return true;
        }

        /// <summary>
        /// The spells to choose from, with each name once. League lists some twice, with another id for modes like
        /// League Classic. The one for normal games is used if there is one.
        /// </summary>
        public static List<spellList> uniqueSpells()
        {
            return spellsSorted.GroupBy(spell => spell.name, StringComparer.OrdinalIgnoreCase).Select(normalVersion).ToList();
        }

        /// <summary>The id of the same spell in normal games, or the given id if it isn't known.</summary>
        public static int normalSpellId(int id, string name = null)
        {
            var versions = versionsOfSpell(id, name);
            return versions.Count == 0 ? id : toId(normalVersion(versions));
        }

        /// <param name="name">Only used if the id isn't known, because names are in the language of the client.</param>
        /// <returns>The id of the same spell in a game mode, or 0 if the mode doesn't have it.</returns>
        public static int spellIdForMode(int id, string name, string gameMode)
        {
            return versionsOfSpell(id, name).Where(spell => spell.gameModes.Contains(gameMode)).Select(toId).DefaultIfEmpty(0).Min();
        }

        private static List<spellList> versionsOfSpell(int id, string name)
        {
            string knownName = spellsSorted.FirstOrDefault(spell => spell.id == id.ToString())?.name ?? name;
            return id == 0
                ? new List<spellList>()
                : spellsSorted.Where(spell => string.Equals(spell.name, knownName, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private static spellList normalVersion(IEnumerable<spellList> versions)
        {
            return versions.OrderByDescending(spell => spell.gameModes.Contains("CLASSIC")).ThenBy(toId).First();
        }

        private static int toId(spellList spell) => int.TryParse(spell.id, out int id) ? id : int.MaxValue;
    }
}

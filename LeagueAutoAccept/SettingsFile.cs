using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LeagueAutoAccept
{
    /// <summary>Reads and writes the settings file, and imports the text file of versions up to 3.7.</summary>
    internal static class SettingsFile
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private static readonly JsonSerializerOptions Options = new()
        {
            IncludeFields = true,
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // Keeps names such as Kai'Sa readable
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        // The League client watcher can save the language while the UI thread saves a setting
        private static readonly object Lock = new();

        private const string DefaultName = "LeagueAutoAccept.settings.json";

        // Tests point this at a temporary folder
        internal static string folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        // Only debug builds have one, see the project file
        internal static string branch = typeof(SettingsFile).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "GitBranch")?.Value;

        internal static string FilePath => Path.Combine(folder, FileName(branch));

        private static string DefaultPath => Path.Combine(folder, DefaultName);

        /// <summary>A copy of a settings file that couldn't be read, because the next save replaces it.</summary>
        internal static string BrokenPath => FilePath + ".broken";

        /// <summary>A copy of the settings file from before there were picks for each role.</summary>
        internal static string BeforeRolesPath => FilePath + ".before-roles";

        private static string TemporaryPath => FilePath + ".tmp";

        // The second one is how older versions misspelled it
        internal static string[] TextPaths => new[]
        {
            Path.Combine(folder, "League Auto Accept Config.txt"),
            Path.Combine(folder, "Leauge Auto Accept Config.txt")
        };

        /// <summary>Every branch except main has its own file, so that they don't overwrite each other's settings.</summary>
        internal static string FileName(string branch)
        {
            if (string.IsNullOrEmpty(branch) || branch == "main")
            {
                return DefaultName;
            }

            string name = string.Concat(branch.Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' ? c : '-'));
            return $"LeagueAutoAccept.{name}.settings.json";
        }

        /// <returns>Null if there are no saved settings.</returns>
        public static SettingsData Load()
        {
            lock (Lock)
            {
                Log.Info("The settings file is {0}.", FilePath);
                try
                {
                    if (File.Exists(FilePath) == false && File.Exists(DefaultPath))
                    {
                        Log.Info("This branch starts with a copy of {0}.", DefaultPath);
                        File.Copy(DefaultPath, FilePath);
                    }
                    return File.Exists(FilePath) ? Read() : Import();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Log.Error(ex, "Failed to read the settings, using the defaults.");
                    return null;
                }
            }
        }

        public static void Save(SettingsData data)
        {
            lock (Lock)
            {
                // Written next to the real file first, so that a crash halfway can't leave a partial one
                File.WriteAllText(TemporaryPath, JsonSerializer.Serialize(data, Options));
                File.Move(TemporaryPath, FilePath, overwrite: true);
            }
        }

        /// <summary>
        /// Also deletes the old text files, which would be imported again otherwise. A branch with its own file
        /// leaves them alone, because they belong to the default one.
        /// </summary>
        public static void Delete()
        {
            lock (Lock)
            {
                IEnumerable<string> textPaths = FilePath == DefaultPath ? TextPaths : Enumerable.Empty<string>();
                foreach (string path in textPaths.Append(FilePath).Append(BrokenPath).Append(BeforeRolesPath).Append(TemporaryPath))
                {
                    File.Delete(path);
                }
            }
        }

        private static SettingsData Read()
        {
            string json = File.ReadAllText(FilePath);
            SettingsData data = Parse(json, out bool isComplete, out bool hasOldPicks);
            if (hasOldPicks)
            {
                Log.Info("The picks are imported from before there were roles. The file is copied to {0}.", BeforeRolesPath);
                File.Copy(FilePath, BeforeRolesPath, overwrite: true);
            }
            if (isComplete == false)
            {
                Log.Warn("Some settings couldn't be read. The file is copied to {0}.", BrokenPath);
                File.Copy(FilePath, BrokenPath, overwrite: true);
            }
            return data;
        }

        /// <summary>Reads each setting on its own, so that a bad value only loses that setting.</summary>
        /// <param name="hasOldPicks">Whether the picks are from before there were picks for each role.</param>
        internal static SettingsData Parse(string json, out bool isComplete, out bool hasOldPicks)
        {
            var data = new SettingsData();
            isComplete = true;
            hasOldPicks = false;
            try
            {
                using var document = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw new JsonException("The settings aren't a JSON object.");
                }

                isComplete = ReadFields(document.RootElement, data);
                // The old picks and bans are copied into these, so they must be complete
                RemoveNulls(data);

                // Every version with roles writes the picks of all roles
                if (document.RootElement.TryGetProperty("primaryChampion", out _) && document.RootElement.TryGetProperty("junglePicks", out _) == false)
                {
                    hasOldPicks = true;
                    var oldPicks = new OldPicks();
                    isComplete &= ReadFields(document.RootElement, oldPicks);
                    oldPicks.CopyTo(data);
                }

                // Every version with bans for each role writes the ones of all roles
                if (document.RootElement.TryGetProperty("jungleBans", out _) == false)
                {
                    var oldBans = new OldBans();
                    isComplete &= ReadFields(document.RootElement, oldBans);
                    oldBans.CopyTo(data);
                }
            }
            catch (JsonException ex)
            {
                Log.Error(ex, "The settings file isn't valid JSON, using the defaults.");
                isComplete = false;
            }

            RemoveNulls(data);
            return data;
        }

        /// <returns>False if some of the values couldn't be read.</returns>
        private static bool ReadFields(JsonElement json, object data)
        {
            bool isComplete = true;
            foreach (FieldInfo field in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string name = JsonNamingPolicy.CamelCase.ConvertName(field.Name);
                if (json.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null)
                {
                    isComplete &= TrySet(data, field, value);
                }
            }
            return isComplete;
        }

        private static bool TrySet(object data, FieldInfo field, JsonElement value)
        {
            try
            {
                field.SetValue(data, value.Deserialize(field.FieldType, Options));
                return true;
            }
            catch (JsonException ex)
            {
                Log.Warn(ex, "Failed to read the setting {0}, using its default.", field.Name);
                return false;
            }
        }

        // The rest of the app counts on every choice having a name and an id, on five crowd favourites, on the
        // same number of picks and bans for every role, and on only junglers having Smite
        private static void RemoveNulls(SettingsData data)
        {
            data.ChatMessages.RemoveAll(string.IsNullOrEmpty);
            data.CrowdFavourites = data.CrowdFavourites
                .Concat(Enumerable.Repeat<Choice>(null, SettingsData.CrowdFavouriteCount))
                .Take(SettingsData.CrowdFavouriteCount)
                .Select(choice => choice ?? new Choice())
                .ToList();

            var allPicks = new List<ChampionPick>();
            var allBans = new List<Choice>();
            foreach (Role role in RolePicks.Roles)
            {
                List<ChampionPick> picks = data.PicksFor(role);
                picks.AddRange(Enumerable.Repeat<ChampionPick>(null, RolePicks.Count));
                picks.RemoveRange(RolePicks.Count, picks.Count - RolePicks.Count);
                for (int i = 0; i < picks.Count; i++)
                {
                    picks[i] ??= new ChampionPick();
                    picks[i].Champion ??= new Choice();
                    picks[i].Runes ??= new Choice();
                    picks[i].Spell1 ??= new Choice();
                    picks[i].Spell2 ??= new Choice();
                }
                allPicks.AddRange(picks);

                List<Choice> bans = data.BansFor(role);
                bans.AddRange(RolePicks.CreateBans());
                bans.RemoveRange(RolePicks.BanCount, bans.Count - RolePicks.BanCount);
                for (int i = 0; i < bans.Count; i++)
                {
                    bans[i] ??= new Choice();
                }
                allBans.AddRange(bans);
            }

            var choices = data.CrowdFavourites
                .Concat(allBans)
                .Concat(allPicks.SelectMany(pick => new[] { pick.Champion, pick.Runes, pick.Spell1, pick.Spell2 }));
            foreach (Choice choice in choices)
            {
                if (choice.Name == null || choice.Id == null)
                {
                    choice.Set(Choice.NoName, Choice.NoId);
                }
            }

            data.JunglePicks.ForEach(SummonerSpells.AddSmite);
            RemoveSmiteOutsideJungle(data);
        }

        // Only junglers can have it
        private static void RemoveSmiteOutsideJungle(SettingsData data)
        {
            foreach (Role role in RolePicks.Roles.Where(role => role != Role.Jungle))
            {
                data.PicksFor(role).ForEach(SummonerSpells.RemoveSmite);
            }
        }

        private static SettingsData Import()
        {
            string path = TextPaths.FirstOrDefault(File.Exists);
            if (path == null)
            {
                return null;
            }

            SettingsData data = TextSettings.Parse(File.ReadAllText(path));
            RemoveSmiteOutsideJungle(data);
            try
            {
                // The text file stays, so that an older version of the app still works
                Save(data);
                Log.Info("Imported the settings from {0}.", path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Warn(ex, "Failed to save the settings imported from {0}. The next start tries again.", path);
            }
            return data;
        }
    }
}

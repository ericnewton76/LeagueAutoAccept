using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeagueAutoAccept.Settings
{
    /// <summary>Reads and writes the settings file, and imports the text file of versions up to 3.7.</summary>
    internal static class SettingsJsonFile
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private static readonly JsonSerializerOptions Options = new()
        {
            IncludeFields = true,
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // Keeps names such as Kai'Sa readable
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new IntSettingWriter(), new BoolSettingWriter() }
        };

        // The League client watcher can save the language while the UI thread saves a setting
        private static readonly object Lock = new();

        private const string SecondsSuffix = "Seconds";

        // Not the nearest allowed value to it, unlike the 999999 from before that
        private const int OldNever = -1;

        private const string DefaultName = "LeagueAutoAccept.settings.json";

        // Tests point this at a temporary folder
        internal static string folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        // Only debug builds have one, see the project file
        internal static string branch = typeof(SettingsJsonFile).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "GitBranch")?.Value;

        internal static string FilePath => Path.Combine(folder, FileName(branch));

        private static string DefaultPath => Path.Combine(folder, DefaultName);

        /// <summary>A copy of a settings file that couldn't be read, because the next save replaces it.</summary>
        internal static string BrokenPath => FilePath + ".broken";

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

        /// <param name="isImported">Whether they come from the text file of an older version.</param>
        /// <returns>Null if there are no saved settings.</returns>
        public static AppSettings Load(out bool isImported)
        {
            isImported = false;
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
                    if (File.Exists(FilePath))
                    {
                        return Read();
                    }

                    AppSettings imported = Import();
                    isImported = imported != null;
                    return imported;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Log.Error(ex, "Failed to read the settings, using the defaults.");
                    return null;
                }
            }
        }

        public static void Save(AppSettings data)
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
                foreach (string path in textPaths.Append(FilePath).Append(BrokenPath).Append(TemporaryPath))
                {
                    File.Delete(path);
                }
            }
        }

        private static AppSettings Read()
        {
            string json = File.ReadAllText(FilePath);
            AppSettings data = Parse(json, out bool isComplete);
            if (isComplete == false)
            {
                Log.Warn("Some settings couldn't be read. The file is copied to {0}.", BrokenPath);
                File.Copy(FilePath, BrokenPath, overwrite: true);
            }
            return data;
        }

        /// <summary>Reads each setting on its own, so that a bad value only loses that setting.</summary>
        internal static AppSettings Parse(string json, out bool isComplete)
        {
            var data = new AppSettings();
            isComplete = true;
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
                isComplete &= ReadInstant(document.RootElement, "instaLock", data.PickLockDelayStartSeconds);
                isComplete &= ReadInstant(document.RootElement, "instaBan", data.BanLockDelayStartSeconds);
                isComplete &= ReadInstant(document.RootElement, "instantHover", data.PickHoverDelaySeconds);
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
                else if (name.EndsWith(SecondsSuffix) && json.TryGetProperty(name[..^SecondsSuffix.Length], out value) && value.ValueKind != JsonValueKind.Null)
                {
                    // Saved before the delays were in seconds
                    isComplete &= TrySet(data, field, value, isMilliseconds: true);
                }
            }
            return isComplete;
        }

        /// <summary>Reads a switch that is a delay now. It applied whatever the delay was.</summary>
        /// <returns>False if the value couldn't be read.</returns>
        private static bool ReadInstant(JsonElement json, string name, IntSetting delay)
        {
            if (json.TryGetProperty(name, out JsonElement value) == false || value.ValueKind == JsonValueKind.Null)
            {
                return true;
            }

            if (value.ValueKind == JsonValueKind.True)
            {
                delay.Choose("instant");
            }
            return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
        }

        private static bool TrySet(object data, FieldInfo field, JsonElement value, bool isMilliseconds = false)
        {
            try
            {
                // The settings objects stay, because they know their own rules
                object current = field.GetValue(data);
                if (current is IntSetting setting)
                {
                    int number = value.Deserialize<int>(Options);
                    setting.Value = isMilliseconds ? AppSettings.ToSeconds(number) : number;
                    if (number == OldNever && setting.SpecialValues.Any(special => special.NameKey == "never"))
                    {
                        setting.Choose("never");
                    }
                }
                else if (current is BoolSetting boolSetting)
                {
                    boolSetting.Value = value.Deserialize<bool>(Options);
                }
                else
                {
                    field.SetValue(data, value.Deserialize(field.FieldType, Options));
                }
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
        private static void RemoveNulls(AppSettings data)
        {
            data.ChatMessages.RemoveAll(string.IsNullOrEmpty);
            data.CrowdFavourites = data.CrowdFavourites
                .Concat(Enumerable.Repeat<Choice>(null, AppSettings.CrowdFavouriteCount))
                .Take(AppSettings.CrowdFavouriteCount)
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
        private static void RemoveSmiteOutsideJungle(AppSettings data)
        {
            foreach (Role role in RolePicks.Roles.Where(role => role != Role.Jungle))
            {
                data.PicksFor(role).ForEach(SummonerSpells.RemoveSmite);
            }
        }

        private static AppSettings Import()
        {
            string path = TextPaths.FirstOrDefault(File.Exists);
            if (path == null)
            {
                return null;
            }

            AppSettings data = SettingsTxtFile.Parse(File.ReadAllText(path));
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

        /// <summary>Saves only the number. Reading is up to <see cref="TrySet"/>.</summary>
        private sealed class IntSettingWriter : JsonConverter<IntSetting>
        {
            public override void Write(Utf8JsonWriter writer, IntSetting value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);

            public override IntSetting Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();
        }

        /// <summary>Saves only true or false. Reading is up to <see cref="TrySet"/>.</summary>
        private sealed class BoolSettingWriter : JsonConverter<BoolSetting>
        {
            public override void Write(Utf8JsonWriter writer, BoolSetting value, JsonSerializerOptions options) => writer.WriteBooleanValue(value.Value);

            public override BoolSetting Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();
        }
    }
}

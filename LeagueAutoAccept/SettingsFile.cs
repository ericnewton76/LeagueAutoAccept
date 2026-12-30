using System;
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

        // Tests point this at a temporary folder
        internal static string folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        internal static string FilePath => Path.Combine(folder, "LeagueAutoAccept.settings.json");

        /// <summary>A copy of a settings file that couldn't be read, because the next save replaces it.</summary>
        internal static string BrokenPath => FilePath + ".broken";

        private static string TemporaryPath => FilePath + ".tmp";

        // The second one is how older versions misspelled it
        internal static string[] TextPaths => new[]
        {
            Path.Combine(folder, "League Auto Accept Config.txt"),
            Path.Combine(folder, "Leauge Auto Accept Config.txt")
        };

        /// <returns>Null if there are no saved settings.</returns>
        public static SettingsData Load()
        {
            lock (Lock)
            {
                try
                {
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

        /// <summary>Also deletes the old text files, which would be imported again otherwise.</summary>
        public static void Delete()
        {
            lock (Lock)
            {
                foreach (string path in TextPaths.Append(FilePath).Append(BrokenPath).Append(TemporaryPath))
                {
                    File.Delete(path);
                }
            }
        }

        private static SettingsData Read()
        {
            string json = File.ReadAllText(FilePath);
            SettingsData data = Parse(json, out bool isComplete);
            if (isComplete == false)
            {
                Log.Warn("Some settings couldn't be read. The file is copied to {0}.", BrokenPath);
                File.Copy(FilePath, BrokenPath, overwrite: true);
            }
            return data;
        }

        /// <summary>Reads each setting on its own, so that a bad value only loses that setting.</summary>
        internal static SettingsData Parse(string json, out bool isComplete)
        {
            var data = new SettingsData();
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

                foreach (FieldInfo field in typeof(SettingsData).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    string name = JsonNamingPolicy.CamelCase.ConvertName(field.Name);
                    if (document.RootElement.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null)
                    {
                        isComplete &= TrySet(data, field, value);
                    }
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

        private static bool TrySet(SettingsData data, FieldInfo field, JsonElement value)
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

        // The rest of the app counts on every choice having a name and an id, and on five crowd favourites
        private static void RemoveNulls(SettingsData data)
        {
            data.ChatMessages.RemoveAll(string.IsNullOrEmpty);
            data.CrowdFavourites = data.CrowdFavourites
                .Concat(Enumerable.Repeat<Choice>(null, SettingsData.CrowdFavouriteCount))
                .Take(SettingsData.CrowdFavouriteCount)
                .Select(choice => choice ?? new Choice())
                .ToList();

            var choices = typeof(SettingsData).GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(field => field.FieldType == typeof(Choice))
                .Select(field => (Choice)field.GetValue(data))
                .Concat(data.CrowdFavourites);
            foreach (Choice choice in choices)
            {
                if (choice.Name == null || choice.Id == null)
                {
                    choice.Name = new Choice().Name;
                    choice.Id = new Choice().Id;
                }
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

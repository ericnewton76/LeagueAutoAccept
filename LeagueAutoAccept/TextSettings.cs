using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace LeagueAutoAccept
{
    /// <summary>Reads the "key:value,key:value" settings of versions up to 3.7.</summary>
    internal static class TextSettings
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private static readonly Dictionary<string, Action<SettingsData, string>> Setters = CreateSetters();

        public static SettingsData Parse(string text)
        {
            var data = new SettingsData();
            foreach (var (key, value) in Split(text))
            {
                try
                {
                    Setters[key](data, value);
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException)
                {
                    Log.Warn(ex, "Failed to import the setting {0}, using its default.", key);
                }
            }
            return data;
        }

        // Rune page names can contain , and : so only a known key starts a new setting
        private static List<(string Key, string Value)> Split(string text)
        {
            var settings = new List<(string Key, string Value)>();
            foreach (string part in text.Split(','))
            {
                int colon = part.IndexOf(':');
                if (colon >= 0 && Setters.ContainsKey(part.Substring(0, colon)))
                {
                    settings.Add((part.Substring(0, colon), part.Substring(colon + 1)));
                }
                else if (settings.Count > 0)
                {
                    settings[^1] = (settings[^1].Key, settings[^1].Value + "," + part);
                }
            }
            return settings;
        }

        private static Dictionary<string, Action<SettingsData, string>> CreateSetters()
        {
            var setters = new Dictionary<string, Action<SettingsData, string>>
            {
                ["arenaBravery"] = (data, value) => data.Bravery = bool.Parse(value),
                ["banCrowdFavourite"] = (data, value) => data.BanCrowdFavourite = bool.Parse(value),
                ["autoAcceptOn"] = (data, value) => data.AutoAcceptOn = bool.Parse(value),
                ["preloadData"] = (data, value) => data.PreloadData = bool.Parse(value),
                ["instaLock"] = (data, value) => data.InstaLock = bool.Parse(value),
                ["instaBan"] = (data, value) => data.InstaBan = bool.Parse(value),
                ["disableUpdateCheck"] = (data, value) => data.DisableUpdateCheck = bool.Parse(value),
                ["autoPickOrderTrade"] = (data, value) => data.AutoPickOrderTrade = bool.Parse(value),
                ["instantHover"] = (data, value) => data.InstantHover = bool.Parse(value),
                ["autoRestartQueue"] = (data, value) => data.AutoRestartQueue = bool.Parse(value),
                ["cancelQueueAfterDodge"] = (data, value) => data.CancelQueueAfterDodge = bool.Parse(value),
                ["pickStartHoverDelay"] = (data, value) => data.PickHoverDelay = int.Parse(value),
                ["pickStartlockDelay"] = (data, value) => data.PickLockDelayStart = int.Parse(value),
                ["pickEndlockDelay"] = (data, value) => data.PickLockDelayEnd = int.Parse(value),
                ["banStartHoverDelay"] = (data, value) => data.BanHoverDelay = int.Parse(value),
                ["banStartlockDelay"] = (data, value) => data.BanLockDelayStart = int.Parse(value),
                ["banEndlockDelay"] = (data, value) => data.BanLockDelayEnd = int.Parse(value),
                ["queueMaxTime"] = (data, value) => data.MaxQueueTime = int.Parse(value),
                ["chatMessagesDelay"] = (data, value) => data.ChatMessagesDelay = int.Parse(value),
                ["chatMessages"] = (data, value) => data.ChatMessages = Encoding.UTF8.GetString(Convert.FromBase64String(value))
                    .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(),
                ["language"] = (data, value) => data.Language = value
            };

            AddChoice("champ", data => data.PrimaryChampion);
            AddChoice("champRune", data => data.PrimaryRunes);
            AddChoice("champBackup", data => data.PrimaryBackupChampion);
            AddChoice("champBackupRune", data => data.PrimaryBackupRunes);
            AddChoice("secondaryChamp", data => data.SecondaryChampion);
            AddChoice("secondaryChampRune", data => data.SecondaryRunes);
            AddChoice("secondaryBackupChamp", data => data.SecondaryBackupChampion);
            AddChoice("secondaryBackupChampRune", data => data.SecondaryBackupRunes);
            AddChoice("ban", data => data.Ban);
            AddChoice("backupBan", data => data.BackupBan);
            AddChoice("spell1", data => data.Spell1);
            AddChoice("spell2", data => data.Spell2);
            for (int i = 0; i < SettingsData.CrowdFavouriteCount; i++)
            {
                int index = i;
                AddChoice($"arenaCrowdFavourite{i + 1}", data => data.CrowdFavourites[index], idKey: $"arenaCrowdFavourite{i + 1}ChampId");
            }
            return setters;

            void AddChoice(string prefix, Func<SettingsData, Choice> choice, string idKey = null)
            {
                setters[prefix + "Name"] = (data, value) => choice(data).Name = value;
                setters[idKey ?? prefix + "Id"] = (data, value) => choice(data).Id = value;
            }
        }
    }
}

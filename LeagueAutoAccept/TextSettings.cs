using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace LeagueAutoAccept
{
    /// <summary>
    /// Reads the "key:value,key:value" settings of versions up to 3.7, except the champions, bans, runes and spells.
    /// Those don't say which role they are for, so they have no place in the settings of today.
    /// </summary>
    internal static class TextSettings
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        // Not imported, but without their keys they would become part of the value before them
        private static readonly string[] IgnoredKeys = new[] { "autoAcceptOn" }
            .Concat(new[]
            {
                "champ", "champRune", "champBackup", "champBackupRune", "secondaryChamp", "secondaryChampRune",
                "secondaryBackupChamp", "secondaryBackupChampRune", "spell1", "spell2", "ban", "backupBan"
            }.SelectMany(prefix => new[] { prefix + "Name", prefix + "Id" }))
            .ToArray();

        // These switches are delays now. They are read last, because they applied whatever the delay was.
        private static readonly string[] InstantKeys = { "instaLock", "instaBan", "instantHover" };

        private static readonly Dictionary<string, Action<SettingsData, string>> Setters = CreateSetters();

        public static SettingsData Parse(string text)
        {
            var data = new SettingsData();
            foreach (var (key, value) in Split(text).OrderBy(setting => InstantKeys.Contains(setting.Key)))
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

        private static void ChooseInstant(IntSetting delay, string isOn)
        {
            if (bool.Parse(isOn))
            {
                delay.Choose("instant");
            }
        }

        private static Dictionary<string, Action<SettingsData, string>> CreateSetters()
        {
            var setters = new Dictionary<string, Action<SettingsData, string>>
            {
                ["arenaBravery"] = (data, value) => data.Bravery.Value = bool.Parse(value),
                ["banCrowdFavourite"] = (data, value) => data.BanCrowdFavourite.Value = bool.Parse(value),
                ["preloadData"] = (data, value) => data.PreloadData.Value = bool.Parse(value),
                ["instaLock"] = (data, value) => ChooseInstant(data.PickLockDelayStartSeconds, value),
                ["instaBan"] = (data, value) => ChooseInstant(data.BanLockDelayStartSeconds, value),
                ["disableUpdateCheck"] = (data, value) => data.DisableUpdateCheck.Value = bool.Parse(value),
                ["autoPickOrderTrade"] = (data, value) => data.AutoPickOrderTrade.Value = bool.Parse(value),
                ["instantHover"] = (data, value) => ChooseInstant(data.PickHoverDelaySeconds, value),
                ["autoRestartQueue"] = (data, value) => data.AutoRestartQueue.Value = bool.Parse(value),
                ["cancelQueueAfterDodge"] = (data, value) => data.CancelQueueAfterDodge.Value = bool.Parse(value),
                ["pickStartHoverDelay"] = (data, value) => data.PickHoverDelaySeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["pickStartlockDelay"] = (data, value) => data.PickLockDelayStartSeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["pickEndlockDelay"] = (data, value) => data.PickLockDelayEndSeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["banStartHoverDelay"] = (data, value) => data.BanHoverDelaySeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["banStartlockDelay"] = (data, value) => data.BanLockDelayStartSeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["banEndlockDelay"] = (data, value) => data.BanLockDelayEndSeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["queueMaxTime"] = (data, value) => data.MaxQueueTimeSeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["chatMessagesDelay"] = (data, value) => data.ChatMessagesDelaySeconds.Value = SettingsData.ToSeconds(int.Parse(value)),
                ["chatMessages"] = (data, value) => data.ChatMessages = Encoding.UTF8.GetString(Convert.FromBase64String(value))
                    .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(),
                ["language"] = (data, value) => data.Language = value
            };

            for (int i = 0; i < SettingsData.CrowdFavouriteCount; i++)
            {
                int index = i;
                setters[$"arenaCrowdFavourite{i + 1}Name"] = (data, value) => data.CrowdFavourites[index].Name = value;
                setters[$"arenaCrowdFavourite{i + 1}ChampId"] = (data, value) => data.CrowdFavourites[index].Id = value;
            }
            foreach (string key in IgnoredKeys)
            {
                setters[key] = (_, _) => { };
            }
            return setters;
        }
    }
}

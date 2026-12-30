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

        private static readonly Dictionary<string, Action<OldPicks, string>> PickSetters = CreatePickSetters();
        private static readonly Dictionary<string, Action<OldBans, string>> BanSetters = CreateBanSetters();

        public static SettingsData Parse(string text)
        {
            var data = new SettingsData();
            var oldPicks = new OldPicks();
            var oldBans = new OldBans();
            foreach (var (key, value) in Split(text))
            {
                try
                {
                    if (PickSetters.TryGetValue(key, out var setPick))
                    {
                        setPick(oldPicks, value);
                    }
                    else if (BanSetters.TryGetValue(key, out var setBan))
                    {
                        setBan(oldBans, value);
                    }
                    else
                    {
                        Setters[key](data, value);
                    }
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException)
                {
                    Log.Warn(ex, "Failed to import the setting {0}, using its default.", key);
                }
            }
            oldPicks.CopyTo(data);
            oldBans.CopyTo(data);
            return data;
        }

        // Rune page names can contain , and : so only a known key starts a new setting
        private static List<(string Key, string Value)> Split(string text)
        {
            var settings = new List<(string Key, string Value)>();
            foreach (string part in text.Split(','))
            {
                int colon = part.IndexOf(':');
                if (colon >= 0 && IsKey(part.Substring(0, colon)))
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

        private static bool IsKey(string text) => Setters.ContainsKey(text) || PickSetters.ContainsKey(text) || BanSetters.ContainsKey(text);

        private static Dictionary<string, Action<SettingsData, string>> CreateSetters()
        {
            var setters = new Dictionary<string, Action<SettingsData, string>>
            {
                ["arenaBravery"] = (data, value) => data.Bravery = bool.Parse(value),
                ["banCrowdFavourite"] = (data, value) => data.BanCrowdFavourite = bool.Parse(value),
                // No longer a setting, but without its key it would become part of the value before it
                ["autoAcceptOn"] = (_, _) => { },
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

            for (int i = 0; i < SettingsData.CrowdFavouriteCount; i++)
            {
                int index = i;
                AddChoice(setters, $"arenaCrowdFavourite{i + 1}", data => data.CrowdFavourites[index], idKey: $"arenaCrowdFavourite{i + 1}ChampId");
            }
            return setters;
        }

        private static Dictionary<string, Action<OldBans, string>> CreateBanSetters()
        {
            var setters = new Dictionary<string, Action<OldBans, string>>();
            AddChoice(setters, "ban", bans => bans.Ban);
            AddChoice(setters, "backupBan", bans => bans.BackupBan);
            return setters;
        }

        private static Dictionary<string, Action<OldPicks, string>> CreatePickSetters()
        {
            var setters = new Dictionary<string, Action<OldPicks, string>>();
            AddChoice(setters, "champ", picks => picks.PrimaryChampion);
            AddChoice(setters, "champRune", picks => picks.PrimaryRunes);
            AddChoice(setters, "champBackup", picks => picks.PrimaryBackupChampion);
            AddChoice(setters, "champBackupRune", picks => picks.PrimaryBackupRunes);
            AddChoice(setters, "secondaryChamp", picks => picks.SecondaryChampion);
            AddChoice(setters, "secondaryChampRune", picks => picks.SecondaryRunes);
            AddChoice(setters, "secondaryBackupChamp", picks => picks.SecondaryBackupChampion);
            AddChoice(setters, "secondaryBackupChampRune", picks => picks.SecondaryBackupRunes);
            AddChoice(setters, "spell1", picks => picks.Spell1);
            AddChoice(setters, "spell2", picks => picks.Spell2);
            return setters;
        }

        private static void AddChoice<T>(Dictionary<string, Action<T, string>> setters, string prefix, Func<T, Choice> choice, string idKey = null)
        {
            setters[prefix + "Name"] = (data, value) => choice(data).Name = value;
            setters[idKey ?? prefix + "Id"] = (data, value) => choice(data).Id = value;
        }
    }
}

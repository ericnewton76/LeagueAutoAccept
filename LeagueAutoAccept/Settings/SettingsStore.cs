﻿using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using LeagueAutoAccept.LCU;

namespace LeagueAutoAccept.Settings
{
    internal class SettingsStore
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        // Each change restarts the wait, so that a series of changes is written once. Tests set it to 0 to save right away.
        internal static int saveDelayMilliseconds = 5000;

        // Also held while writing, so that turning saving off can't be followed by a write that was already on its way
        private static readonly object SaveLock = new();
        private static readonly Timer SaveTimer = new(_ => savePending());
        private static bool isSavePending;

        /// <summary>What is kept in the settings file. Replaced as a whole when the file is loaded.</summary>
        public static AppSettings Current { get; internal set; } = new();

        public static bool saveSettings = false;

        /// <summary>Raised on the thread that noticed it, which is never the UI thread.</summary>
        public static event Action RolesChanged;

        public static bool chatMessagesEnabled => Current.ChatMessages.Count > 0;

        public static void toggleSaveSettings()
        {
            saveSettings = saveSettings == false;
            if (saveSettings)
            {
                saveIfEnabled();
            }
            else
            {
                // Useless without a saved file
                Current.PreloadData.Value = false;
                Current.DisableUpdateCheck.Value = false;
                lock (SaveLock)
                {
                    isSavePending = false;
                    SaveTimer.Change(Timeout.Infinite, Timeout.Infinite);
                    SettingsJsonFile.Delete();
                }
            }
        }

        public static void toggle(BoolSetting setting)
        {
            setting.Toggle();
            if (setting.Value && setting.NeedsSaving)
            {
                saveSettings = true;
            }
            saveIfEnabled();
        }

        public static void selectLanguage(string code)
        {
            Current.Language = code;
            Strings.CurrentLanguage = code;
            saveIfEnabled();
        }

        /// <summary>Remembers the roles that the player queues for.</summary>
        public static void selectRoles(Role primary, Role secondary)
        {
            if (Current.PrimaryRole != primary || Current.SecondaryRole != secondary)
            {
                Current.PrimaryRole = primary;
                Current.SecondaryRole = secondary;
                RolesChanged?.Invoke();
                saveIfEnabled();
            }
        }

        /// <param name="setting">One of the choices in <see cref="Current"/>.</param>
        public static void select(Choice setting, string name, string id)
        {
            setting.Set(name, id);
            saveIfEnabled();
        }

        /// <summary>Also clears recommended runes, because they are for the champion that was chosen before.</summary>
        public static void selectChampion(ChampionPick pick, string name, string id)
        {
            if (pick.Champion.Id != id && RecommendedRunes.IsRecommended(pick.Runes))
            {
                pick.Runes.Set(Choice.NoName, Choice.NoId);
            }
            select(pick.Champion, name, id);
        }

        /// <param name="slot">Spell1 or Spell2 of a pick.</param>
        /// <param name="otherSlot">The other one of the same pick.</param>
        public static void selectSpell(Choice slot, Choice otherSlot, string name, string id, bool needsSmite)
        {
            SummonerSpells.Select(slot, otherSlot, name, id, needsSmite);
            saveIfEnabled();
        }

        /// <summary>To be called after changing a setting. The file is written once the changes stop for a while.</summary>
        public static void saveIfEnabled()
        {
            if (saveSettings == false)
            {
                return;
            }

            lock (SaveLock)
            {
                isSavePending = true;
                if (saveDelayMilliseconds > 0)
                {
                    SaveTimer.Change(saveDelayMilliseconds, Timeout.Infinite);
                }
                else
                {
                    savePending();
                }
            }
        }

        /// <summary>Writes the changes that are still waiting, if any. To be called before the app exits.</summary>
        public static void savePending()
        {
            lock (SaveLock)
            {
                if (isSavePending == false)
                {
                    return;
                }

                try
                {
                    SettingsJsonFile.Save(Current);
                    isSavePending = false;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Would end the app if it left the timer. The next change or the exit tries again.
                    Log.Error(ex, "Failed to save the settings.");
                }
            }
        }

        /// <summary>Replaces the message at the index, or adds a new one if there is none.</summary>
        public static void saveChatMessage(int index, string message)
        {
            var messages = new List<string>(Current.ChatMessages);
            if (index < messages.Count)
            {
                messages[index] = message;
            }
            else
            {
                messages.Add(message);
            }
            setChatMessages(messages);
        }

        public static void deleteChatMessage(int index)
        {
            if (index < Current.ChatMessages.Count)
            {
                var messages = new List<string>(Current.ChatMessages);
                messages.RemoveAt(index);
                setChatMessages(messages);
            }
        }

        // Replaces the list instead of changing it, because MainLogic may be sending the messages right now
        private static void setChatMessages(List<string> messages)
        {
            Current.ChatMessages = messages;
            saveIfEnabled();
        }

        /// <returns>Whether they were imported from the text file of an older version.</returns>
        public static bool loadSettings()
        {
            AppSettings saved = SettingsJsonFile.Load(out bool isImported);
            if (saved == null)
            {
                return false;
            }

            // Its file can be gone or renamed. Without a language, the app uses the one of League again.
            if (Strings.AvailableLanguages.Any(language => language.Code == saved.Language) == false)
            {
                saved.Language = null;
            }

            Current = saved;
            saveSettings = true;
            if (saved.Language != null)
            {
                Strings.CurrentLanguage = saved.Language;
            }
            return isImported;
        }
    }
}

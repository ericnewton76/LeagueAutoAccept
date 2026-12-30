﻿using System;
using System.Collections.Generic;
using System.Linq;

namespace LeagueAutoAccept
{
    internal class Settings
    {
        /// <summary>What is kept in the settings file. Replaced as a whole when the file is loaded.</summary>
        public static SettingsData Current { get; internal set; } = new();

        public static bool saveSettings = false;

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
                // These two only matter on the next launch, so they are useless without a saved file
                Current.PreloadData = false;
                Current.DisableUpdateCheck = false;
                SettingsFile.Delete();
            }
        }

        public static void toggle(ref bool setting)
        {
            setting = setting == false;
            saveIfEnabled();
        }

        /// <summary>For settings that only matter on the next launch: turning one on also turns on saving.</summary>
        public static void toggleAndKeep(ref bool setting)
        {
            setting = setting == false;
            if (setting)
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
                AppStatus.Current.Refresh();
                saveIfEnabled();
            }
        }

        /// <param name="digit">The digit to add at the end, or -1 to remove the last one.</param>
        public static void editDelay(ref int delay, int digit, int max)
        {
            delay = Math.Min(delayCalculateNewValue(delay, digit), max);
            saveIfEnabled();
        }

        /// <summary>Adds the step, which can be negative, and stays between 0 and the maximum.</summary>
        public static void stepDelay(ref int delay, int step, int max)
        {
            delay = (int)Math.Clamp((long)delay + step, 0, max);
            saveIfEnabled();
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

        private static void saveIfEnabled()
        {
            if (saveSettings)
            {
                SettingsFile.Save(Current);
            }
        }

        public static int delayCalculateNewValue(int oldValue, int modifier)
        {
            string newNumString = oldValue.ToString();

            if (modifier >= 0)
            {
                newNumString = newNumString + modifier.ToString();
                if (newNumString.Length > SettingsData.MaxDelaySeconds.ToString().Length)
                {
                    newNumString = SettingsData.MaxDelaySeconds.ToString();
                }
            }
            else
            {
                newNumString = newNumString.Substring(0, newNumString.Length - 1);
                if (newNumString.Length == 0)
                {
                    newNumString = "0";
                }
            }

            int newNum = Int32.Parse(newNumString);

            return newNum;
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

        public static void loadSettings()
        {
            SettingsData saved = SettingsFile.Load();
            if (saved == null)
            {
                return;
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
        }
    }
}

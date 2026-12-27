﻿using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LeagueAutoAccept
{
    internal class Settings
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string appDataDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        // Tests point this at a temporary file
        internal static string configPath = Path.Combine(appDataDir, "League Auto Accept Config.txt");
        // Versions up to 3.7 misspelled the file name; only used to migrate existing settings
        private static readonly string legacyConfigPath = Path.Combine(appDataDir, "Leauge Auto Accept Config.txt");

        public static string[] currentChamp = { "Unselected", "0" };
        public static string[] currentChampRunes = { "Unselected", "0" };
        public static string[] currentBackupChamp = { "Unselected", "0" };
        public static string[] currentBackupChampRunes = { "Unselected", "0" };
        public static string[] secondaryChamp = { "Unselected", "0" };
        public static string[] secondaryChampRunes = { "Unselected", "0" };
        public static string[] secondaryBackupChamp = { "Unselected", "0" };
        public static string[] secondaryBackupChampRunes = { "Unselected", "0" };
        public static string[] currentBan = { "Unselected", "0" };
        public static string[] currentBackupBan = { "Unselected", "0" };
        public static string[] currentSpell1 = { "Unselected", "0" };
        public static string[] currentSpell2 = { "Unselected", "0" };
        public static bool bravery = false;
        public static bool banCrowdFavourite = false;
        public static string[] crowdFavouraiteChamp1 = { "Unselected", "0" };
        public static string[] crowdFavouraiteChamp2 = { "Unselected", "0" };
        public static string[] crowdFavouraiteChamp3 = { "Unselected", "0" };
        public static string[] crowdFavouraiteChamp4 = { "Unselected", "0" };
        public static string[] crowdFavouraiteChamp5 = { "Unselected", "0" };
        public static bool chatMessagesEnabled = false;
        public static List<string> chatMessages = new List<string>();
        /// <summary>Separates the messages in the settings file, so a message can't contain it.</summary>
        public const char ChatMessageSeparator = '|';
        public static bool saveSettings = false;
        public static bool preloadData = false;
        public static bool instaLock = false;
        public static bool instaBan = false;
        public static bool disableUpdateCheck = false;
        public static bool autoPickOrderTrade = false;
        public static bool instantHover = false;
        public static bool shouldAutoAcceptbeOn = false;
        public static bool autoRestartQueue = false;
        public static bool cancelQueueAfterDodge = false;
        public static string currentLanguage = "en";
        public static bool languageAutoDetectPending = true;

        public static int pickStartHoverDelay = 10000;
        public static int pickStartlockDelay = 999999999;
        public static int pickEndlockDelay = 1000;
        public static int banStartHoverDelay = 1500;
        public static int banStartlockDelay = 999999999;
        public static int banEndlockDelay = 1000;
        public static int queueMaxTime = 300000;
        public static int chatMessagesDelay = 100;

        public static void toggleSaveSettings()
        {
            saveSettings = saveSettings == false;
            if (saveSettings)
            {
                settingsSave();
            }
            else
            {
                // These two only matter on the next launch, so they are useless without a saved file
                preloadData = false;
                disableUpdateCheck = false;
                deleteSettings();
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
            currentLanguage = code;
            Strings.CurrentLanguage = code;
            languageAutoDetectPending = false;
            saveIfEnabled();
        }

        /// <param name="digit">The digit to add at the end, or -1 to remove the last one.</param>
        public static void editDelay(ref int delay, int digit)
        {
            delay = delayCalculateNewValue(delay, digit);
            saveIfEnabled();
        }

        /// <param name="setting">One of the name and id pairs above.</param>
        public static void select(string[] setting, string name, string id)
        {
            setting[0] = name;
            setting[1] = id;
            saveIfEnabled();
        }

        private static void saveIfEnabled()
        {
            if (saveSettings)
            {
                settingsSave();
            }
        }

        public static int delayCalculateNewValue(int oldValue, int modifier)
        {
            string newNumString = oldValue.ToString();

            if (modifier >= 0)
            {
                newNumString = newNumString + modifier.ToString();
                if (newNumString.Length > 9)
                {
                    newNumString = "999999999";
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
            var messages = new List<string>(chatMessages);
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
            if (index < chatMessages.Count)
            {
                var messages = new List<string>(chatMessages);
                messages.RemoveAt(index);
                setChatMessages(messages);
            }
        }

        // Replaces the list instead of changing it, because MainLogic may be sending the messages right now
        private static void setChatMessages(List<string> messages)
        {
            chatMessages = messages;
            chatMessagesEnabled = messages.Count > 0;
            saveIfEnabled();
        }

        private static string encodeMessagesIntoBase64()
        {
            byte[] byteArray = Encoding.UTF8.GetBytes(string.Join(ChatMessageSeparator, chatMessages));
            string base64String = Convert.ToBase64String(byteArray);

            return base64String;
        }

        private static void decodeMessagesFromBase64(string messages)
        {
            if (messages == "") { return; }
            byte[] byteArray = Convert.FromBase64String(messages);
            string joinedString = Encoding.UTF8.GetString(byteArray);
            chatMessages = new List<string>(joinedString.Split(ChatMessageSeparator));
        }

        public static void settingsSave()
        {
            string config =
                "champName:" + currentChamp[0] +
                ",champId:" + currentChamp[1] +
                ",champRuneName:" + currentChampRunes[0] +
                ",champRuneId:" + currentChampRunes[1] +
                ",champBackupName:" + currentBackupChamp[0] +
                ",champBackupId:" + currentBackupChamp[1] +
                ",champBackupRuneName:" + currentBackupChampRunes[0] +
                ",champBackupRuneId:" + currentBackupChampRunes[1] +
                ",secondaryChampName:" + secondaryChamp[0] + 
                ",secondaryChampId:" + secondaryChamp[1] +
                ",secondaryChampRuneName:" + secondaryChampRunes[0] +
                ",secondaryChampRuneId:" + secondaryChampRunes[1] +
                ",secondaryBackupChampName:" + secondaryBackupChamp[0] +
                ",secondaryBackupChampId:" + secondaryBackupChamp[1] +
                ",secondaryBackupChampRuneName:" + secondaryBackupChampRunes[0] +
                ",secondaryBackupChampRuneId:" + secondaryBackupChampRunes[1] +
                ",arenaBravery:" + bravery +
                ",banCrowdFavourite:" + banCrowdFavourite +
                ",arenaCrowdFavourite1Name:" + crowdFavouraiteChamp1[0] +
                ",arenaCrowdFavourite1ChampId:" + crowdFavouraiteChamp1[1] +
                ",arenaCrowdFavourite2Name:" + crowdFavouraiteChamp2[0] +
                ",arenaCrowdFavourite2ChampId:" + crowdFavouraiteChamp2[1] +
                ",arenaCrowdFavourite3Name:" + crowdFavouraiteChamp3[0] +
                ",arenaCrowdFavourite3ChampId:" + crowdFavouraiteChamp3[1] +
                ",arenaCrowdFavourite4Name:" + crowdFavouraiteChamp4[0] +
                ",arenaCrowdFavourite4ChampId:" + crowdFavouraiteChamp4[1] +
                ",arenaCrowdFavourite5Name:" + crowdFavouraiteChamp5[0] +
                ",arenaCrowdFavourite5ChampId:" + crowdFavouraiteChamp5[1] +
                ",banName:" + currentBan[0] +
                ",banId:" + currentBan[1] +
                ",backupBanName:" + currentBackupBan[0] +
                ",backupBanId:" + currentBackupBan[1] +
                ",spell1Name:" + currentSpell1[0] +
                ",spell1Id:" + currentSpell1[1] +
                ",spell2Name:" + currentSpell2[0] +
                ",spell2Id:" + currentSpell2[1] +
                ",autoAcceptOn:" + shouldAutoAcceptbeOn +
                ",preloadData:" + preloadData +
                ",instaLock:" + instaLock +
                ",instaBan:" + instaBan +
                ",pickStartHoverDelay:" + pickStartHoverDelay +
                ",pickStartlockDelay:" + pickStartlockDelay +
                ",pickEndlockDelay:" + pickEndlockDelay +
                ",banStartHoverDelay:" + banStartHoverDelay +
                ",banStartlockDelay:" + banStartlockDelay +
                ",banEndlockDelay:" + banEndlockDelay +
                ",queueMaxTime:" + queueMaxTime +
                ",chatMessagesDelay:" + chatMessagesDelay +
                ",autoPickOrderTrade:" + autoPickOrderTrade +
                ",instantHover:" + instantHover +
                ",autoRestartQueue:" + autoRestartQueue +
                ",cancelQueueAfterDodge:" + cancelQueueAfterDodge +
                ",disableUpdateCheck:" + disableUpdateCheck +
                ",chatMessages:" + encodeMessagesIntoBase64() +
                ",language:" + currentLanguage;

            using (StreamWriter m_WriterParameter = new StreamWriter(configPath, false))
            {
                m_WriterParameter.Write(config);
            }
        }

        public static void toggleAutoAcceptSetting()
        {
            if (MainLogic.isAutoAcceptOn)
            {
                MainLogic.isAutoAcceptOn = false;
                shouldAutoAcceptbeOn = false;
            }
            else
            {
                MainLogic.isAutoAcceptOn = true;
                shouldAutoAcceptbeOn = true;
            }
            if (saveSettings)
            {
                settingsSave();
            }
        }

        public static void deleteSettings()
        {
            File.Delete(configPath);
        }

        private static void migrateLegacyConfig()
        {
            if (File.Exists(configPath) || File.Exists(legacyConfigPath) == false)
            {
                return;
            }

            try
            {
                File.Move(legacyConfigPath, configPath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Warn(ex, "Failed to migrate the settings file to its new name.");
            }
        }

        public static void loadSettings()
        {
            migrateLegacyConfig();

            if (File.Exists(configPath))
            {
                bool languageLoaded = false;
                string text = File.ReadAllText(configPath);
                string[] commas = text.Split(',');
                foreach (var comma in commas)
                {
                    string[] columns = comma.Split(':');
                    switch (columns[0])
                    {
                        case "champName":
                            currentChamp[0] = columns[1];
                            break;
                        case "champId":
                            currentChamp[1] = columns[1];
                            break;
                        case "champRuneName":
                            currentChampRunes[0] = columns[1];
                            break;
                        case "champRuneId":
                            currentChampRunes[1] = columns[1];
                            break;
                        case "champBackupName":
                            currentBackupChamp[0] = columns[1];
                            break;
                        case "champBackupId":
                            currentBackupChamp[1] = columns[1];
                            break;
                        case "champBackupRuneName":
                            currentBackupChampRunes[0] = columns[1];
                            break;
                        case "champBackupRuneId":
                            currentBackupChampRunes[1] = columns[1];
                            break;
                        case "secondaryChampName":
                            secondaryChamp[0] = columns[1];
                            break;   
                        case "secondaryChampId":
                            secondaryChamp[1] = columns[1];
                            break;
                        case "secondaryChampRuneName":
                            secondaryChampRunes[0] = columns[1];
                            break;
                        case "secondaryChampRuneId":
                            secondaryChampRunes[1] = columns[1];
                            break;
                        case "secondaryBackupChampName":
                            secondaryBackupChamp[0] = columns[1];
                            break;
                        case "secondaryBackupChampId":
                            secondaryBackupChamp[1] = columns[1];
                            break;
                        case "secondaryBackupChampRuneName":
                            secondaryBackupChampRunes[0] = columns[1];
                            break;
                        case "secondaryBackupChampRuneId":
                            secondaryBackupChampRunes[1] = columns[1];
                            break;
                        case "arenaBravery":
                            bravery = Boolean.Parse(columns[1]);
                            break;
                        case "banCrowdFavourite":
                            banCrowdFavourite = Boolean.Parse(columns[1]);
                            break;
                        case "arenaCrowdFavourite1Name":
                            crowdFavouraiteChamp1[0] = columns[1];
                            break;
                        case "arenaCrowdFavourite1ChampId":
                            crowdFavouraiteChamp1[1] = columns[1];
                            break;
                        case "arenaCrowdFavourite2Name":
                            crowdFavouraiteChamp2[0] = columns[1];
                            break;
                        case "arenaCrowdFavourite2ChampId":
                            crowdFavouraiteChamp2[1] = columns[1];
                            break;
                        case "arenaCrowdFavourite3Name":
                            crowdFavouraiteChamp3[0] = columns[1];
                            break;
                        case "arenaCrowdFavourite3ChampId":
                            crowdFavouraiteChamp3[1] = columns[1];
                            break;
                        case "arenaCrowdFavourite4Name":
                            crowdFavouraiteChamp4[0] = columns[1];
                            break;
                        case "arenaCrowdFavourite4ChampId":
                            crowdFavouraiteChamp4[1] = columns[1];
                            break;
                        case "arenaCrowdFavourite5Name":
                            crowdFavouraiteChamp5[0] = columns[1];
                            break;
                        case "arenaCrowdFavourite5ChampId":
                            crowdFavouraiteChamp5[1] = columns[1];
                            break;
                        case "banName":
                            currentBan[0] = columns[1];
                            break;
                        case "banId":
                            currentBan[1] = columns[1];
                            break;
                        case "backupBanName":
                            currentBackupBan[0] = columns[1];
                            break;
                        case "backupBanId":
                            currentBackupBan[1] = columns[1];
                            break;
                        case "spell1Name":
                            currentSpell1[0] = columns[1];
                            break;
                        case "spell1Id":
                            currentSpell1[1] = columns[1];
                            break;
                        case "spell2Name":
                            currentSpell2[0] = columns[1];
                            break;
                        case "spell2Id":
                            currentSpell2[1] = columns[1];
                            break;
                        case "pickStartHoverDelay":
                            pickStartHoverDelay = Int32.Parse(columns[1]);
                            break;
                        case "pickStartlockDelay":
                            pickStartlockDelay = Int32.Parse(columns[1]);
                            break;
                        case "pickEndlockDelay":
                            pickEndlockDelay = Int32.Parse(columns[1]);
                            break;
                        case "banStartHoverDelay":
                            banStartHoverDelay = Int32.Parse(columns[1]);
                            break;
                        case "banStartlockDelay":
                            banStartlockDelay = Int32.Parse(columns[1]);
                            break;
                        case "banEndlockDelay":
                            banEndlockDelay = Int32.Parse(columns[1]);
                            break;
                        case "queueMaxTime":
                            queueMaxTime = Int32.Parse(columns[1]);
                            break;
                        case "chatMessagesDelay":
                            chatMessagesDelay = Int32.Parse(columns[1]);
                            break;
                        case "autoAcceptOn":
                            shouldAutoAcceptbeOn = Boolean.Parse(columns[1]);
                            break;
                        case "preloadData":
                            preloadData = Boolean.Parse(columns[1]);
                            break;
                        case "instaLock":
                            instaLock = Boolean.Parse(columns[1]);
                            break;
                        case "instaBan":
                            instaBan = Boolean.Parse(columns[1]);
                            break;
                        case "disableUpdateCheck":
                            disableUpdateCheck = Boolean.Parse(columns[1]);
                            break;
                        case "autoPickOrderTrade":
                            autoPickOrderTrade = Boolean.Parse(columns[1]);
                            break;
                        case "instantHover":
                            instantHover = Boolean.Parse(columns[1]);
                            break;
                        case "autoRestartQueue":
                            autoRestartQueue = Boolean.Parse(columns[1]);
                            break;
                        case "cancelQueueAfterDodge":
                            cancelQueueAfterDodge = Boolean.Parse(columns[1]);
                            break;
                        case "chatMessages":
                            decodeMessagesFromBase64(columns[1]);
                            chatMessagesEnabled = chatMessages.Count > 0;
                            break;
                        case "language":
                            currentLanguage = columns[1];
                            Strings.CurrentLanguage = currentLanguage;
                            languageLoaded = true;
                            break;
                    }
                    saveSettings = true;
                }

                languageAutoDetectPending = !languageLoaded;
            }
        }
    }
}

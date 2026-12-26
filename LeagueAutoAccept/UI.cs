﻿using System;
using System.Collections.Generic;

namespace League_Auto_Accept
{
    internal class UI
    {
        public const string ClosedWindow = "";
        public static string currentWindow = ClosedWindow;
        public static int currentChampPicker = 0;
        public static int currentSpellSlot = 0;

        public static int totalChamps = 0;
        public static int totalRunes = 0;
        public static int totalSpells = 0;

        // grid/pages/messageEdit
        public static string windowType = "";
        public static int messageIndex = 0; //index for the message currently being edit

        public static int totalRows = SizeHandler.WindowHeight - 2;
        public static int columnSize = 20;
        public static int topPad = 0;
        public static int leftPad = 0;
        public static int maxPos = 0;
        public static int currentPage = 0;
        public static int totalPages = 0;

        public static int[] cursorPosition = { 0, 0 };
        public static bool showCursor = false;

        /// <summary>Tells LegacyScreen to go back to the screen that opened it.</summary>
        public static void close()
        {
            showCursor = false;
            currentWindow = ClosedWindow;
        }

        /// <summary>Draws the current window again for a new size, keeping the pointer and typed text.</summary>
        public static void reloadWindow()
        {
            int position = Navigation.currentPos;
            string input = Navigation.currentInput;

            switch (currentWindow)
            {
                case "champSelector":
                    champSelector();
                    break;
                case "runeSelector":
                    runeSelector();
                    break;
                case "spellSelector":
                    spellSelector();
                    break;
                case "chatMessagesWindow":
                    chatMessagesWindow();
                    break;
                case "chatMessagesEdit":
                    chatMessagesEdit();
                    Navigation.currentInput = input;
                    updateMessageEdit();
                    break;
            }

            // A list that failed to load has nothing to filter
            if (windowType == "grid" && maxPos > 0 && input != "")
            {
                Navigation.currentInput = input;
                updateCurrentFilter();
            }

            if (windowType == "pages")
            {
                currentPage = 0;
            }
            else if (position < maxPos)
            {
                Navigation.currentPos = position;
                Navigation.updatePointer();
            }
        }

        public static void champSelector()
        {

            totalRows = SizeHandler.WindowHeight - 2;

            currentWindow = "champSelector";
            maxPos = 0;
            windowType = "grid";
            showCursor = false;

            Navigation.currentInput = "";

            Print.Canvas.Clear();

            if (!Data.loadChampionsList())
            {
                Print.printCentered(Strings.Get("failed_load_champions"), SizeHandler.HeightCenter - 1);
                Print.printCentered(Strings.Get("press_escape_to_return"));
                return;
            }

            displayChamps();
            updateCurrentFilter();
        }

        private static void displayChamps()
        {
            Navigation.currentPos = 0;
            Navigation.consolePosLast = 0;

            topPad = 0;
            leftPad = 0;


            List<itemList> champsFiltered = new List<itemList>();
            if ("unselected".Contains(Navigation.currentInput.ToLower()))
            {
                champsFiltered.Add(new itemList() { name = "Unselected", id = "0" });
            }
            if (currentChampPicker == 4 || currentChampPicker == 10)
            {
                if ("none".Contains(Navigation.currentInput.ToLower()))
                {
                    champsFiltered.Add(new itemList() { name = "None", id = "-1" });
                }
            }
            foreach (var champ in Data.champsSorted)
            {
                if (champ.name.ToLower().Contains(Navigation.currentInput.ToLower()))
                {
                    // Make sure the champ is free or if it's for a ban before adding it to the list
                     if (champ.free || (currentChampPicker == 4 || currentChampPicker == 10) && int.Parse(champ.id) < 10000)
                    {
                        champsFiltered.Add(new itemList() { name = champ.name, id = champ.id });
                    }
                }
            }

            totalChamps = champsFiltered.Count;
            maxPos = totalChamps;

            int currentRow = 0;
            string[] champsOutput = new string[totalRows];

            foreach (var champ in champsFiltered)
            {
                string line = "   " + champ.name;
                line = line.PadRight(columnSize, ' ');

                champsOutput[currentRow] += line;

                currentRow++;
                if (currentRow >= totalRows)
                {
                    currentRow = 0;
                }
            }

            int row = 0;
            foreach (var line in champsOutput)
            {
                string lineNew;
                if (line != null)
                {
                    lineNew = line.Remove(line.Length - 1);
                    lineNew = lineNew.PadRight(119, ' ');
                }
                else
                {
                    lineNew = "".PadRight(119, ' ');
                }
                Print.printWhenPossible(lineNew, row++);
            }
            Navigation.handlePointerMovementPrint();
        }

        public static void runeSelector()
        {

            totalRows = SizeHandler.WindowHeight - 2;

            currentWindow = "runeSelector";
            maxPos = 0;
            windowType = "grid";
            showCursor = false;

            Navigation.currentInput = "";

            Print.Canvas.Clear();

            if (!Data.loadRunesList())
            {
                Print.printCentered(Strings.Get("failed_load_runes"), SizeHandler.HeightCenter - 1);
                Print.printCentered(Strings.Get("press_escape_to_return"));
                return;
            }

            displayRunes();
            updateCurrentFilter();
        }

        private static void displayRunes()
        {
            Navigation.currentPos = 0;
            Navigation.consolePosLast = 0;

            topPad = 0;
            leftPad = 0;


            List<itemList> runesFiltered = new List<itemList>();
            if ("unselected".Contains(Navigation.currentInput.ToLower()))
            {
                runesFiltered.Add(new itemList() { name = "Unselected", id = "0" });
            }
            foreach (var rune in Data.runesList)
            {
                if (rune.name.ToLower().Contains(Navigation.currentInput.ToLower()))
                {
                    runesFiltered.Add(new itemList() { name = rune.name, id = rune.id });
                }
            }

            totalRunes = runesFiltered.Count;
            maxPos = totalRunes;

            int currentRow = 0;
            string[] runeoutput = new string[totalRows];

            foreach (var rune in runesFiltered)
            {
                string line = "   " + rune.name;
                line = line.PadRight(columnSize, ' ');

                runeoutput[currentRow] += line;

                currentRow++;
                if (currentRow >= totalRows)
                {
                    currentRow = 0;
                }
            }

            int row = 0;
            foreach (var line in runeoutput)
            {
                string lineNew;
                if (line != null)
                {
                    lineNew = line.Remove(line.Length - 1);
                    lineNew = lineNew.PadRight(119, ' ');
                }
                else
                {
                    lineNew = "".PadRight(119, ' ');
                }
                Print.printWhenPossible(lineNew, row++);
            }
            Navigation.handlePointerMovementPrint();
        }

        public static void spellSelector()
        {

            totalRows = SizeHandler.WindowHeight - 2;

            currentWindow = "spellSelector";
            maxPos = 0;
            windowType = "grid";
            showCursor = false;

            Navigation.currentInput = "";

            Print.Canvas.Clear();

            if (!Data.loadSpellsList())
            {
                Print.printCentered(Strings.Get("failed_load_spells"), SizeHandler.HeightCenter - 1);
                Print.printCentered(Strings.Get("press_escape_to_return"));
                return;
            }

            displaySpells();
            updateCurrentFilter();
        }

        private static void displaySpells()
        {
            Navigation.currentPos = 0;
            Navigation.consolePosLast = 0;

            topPad = 0;
            leftPad = 0;


            List<itemList> spellsFiltered = new List<itemList>();
            if ("unselected".Contains(Navigation.currentInput.ToLower()))
            {
                spellsFiltered.Add(new itemList() { name = "Unselected", id = "0" });
            }
            foreach (var spell in Data.spellsSorted)
            {
                if (spell.name.ToLower().Contains(Navigation.currentInput.ToLower()))
                {
                    spellsFiltered.Add(new itemList() { name = spell.name, id = spell.id });
                }
            }

            totalSpells = spellsFiltered.Count;
            maxPos = totalSpells;

            int currentRow = 0;
            string[] spelloutput = new string[totalRows];

            foreach (var spell in spellsFiltered)
            {
                string line = "   " + spell.name;
                line = line.PadRight(columnSize, ' ');

                spelloutput[currentRow] += line;

                currentRow++;
                if (currentRow >= totalRows)
                {
                    currentRow = 0;
                }
            }

            int row = 0;
            foreach (var line in spelloutput)
            {
                string lineNew;
                if (line != null)
                {
                    lineNew = line.Remove(line.Length - 1);
                    lineNew = lineNew.PadRight(119, ' ');
                }
                else
                {
                    lineNew = "".PadRight(119, ' ');
                }
                Print.printWhenPossible(lineNew, row++);
            }
            Navigation.handlePointerMovementPrint();
        }

        public static void updateCurrentFilter()
        {
            showCursor = true;
            if (currentWindow == "champSelector")
            {
                displayChamps();
            }
            else if (currentWindow == "spellSelector")
            {
                displaySpells();
            }
             else if (currentWindow == "runeSelector")
            {
                displayRunes();
            }

            Navigation.currentPos = 0;
            string consoleLine = Strings.Get("search_label") + Navigation.currentInput;
            Print.printCentered(consoleLine, SizeHandler.WindowHeight - 1, false, true);

        }

        public static void printHeart()
        {
            int[] position = { 54, 10 };

            string[] lines = {
                "  oooo   oooo",
                " o    o o    o ",
                "o      o      o",
                " o           o",
                "  o         o",
                "   o       o",
                "    o     o",
                "     o   o",
                "      o o",
                "       o"
            };

            foreach (string line in lines)
            {
                Print.Canvas.Write(position[0], position[1]++, line);
            }

        }

        public static void chatMessagesWindow(int pageToLoad = 0)
        {
            Print.Canvas.Clear();
            Navigation.currentPos = 0;
            Navigation.consolePosLast = 0;

            currentWindow = "chatMessagesWindow";
            windowType = "pages";
            showCursor = false;
            topPad = 1;
            leftPad = 2;
            maxPos = Settings.chatMessages.Count + 1; // +1 for "new message" row
            int messageWidth = SizeHandler.WindowWidth - (leftPad * 2) - 6; // calclate the amount of characters to display of each messages before cropping it
            totalRows = SizeHandler.WindowHeight - 4; // calculate rows per page
            if (maxPos > totalRows)
            {
                maxPos = totalRows;
            }

            {
                double totalPagesTmp = ((double)Settings.chatMessages.Count + 1) / (double)totalRows;
                int totalPagesTmp2 = (int)Math.Ceiling(totalPagesTmp);
                totalPages = totalPagesTmp2;
            }

            int currentConsoleRow = topPad;
            int currentMessagePrint = 0;
            int startingIndex = pageToLoad * totalRows;

            // Print all messages
            foreach (var message in Settings.chatMessages)
            {
                if (startingIndex > 0)
                {
                    startingIndex--;
                    continue;
                }

                if (currentMessagePrint + 1 > totalRows)
                {
                    break;
                }

                // Limit messages to console width, crop and add an ellipsis at the end if the message is too long
                string messageOutput = message.Length > messageWidth ? message.Substring(0, messageWidth - 3) + "..." : message;
                Print.printWhenPossible(messageOutput, currentConsoleRow++, leftPad + 3, false);
                currentMessagePrint++;
            }

            // Add a button to create a new message
            if (!(currentMessagePrint + 1 > totalRows)) // +1 for "new message" row
            {
                Print.printWhenPossible(Strings.Get("new_message"), currentConsoleRow++, leftPad + 3, false);
            }

            // Print pages count, if needed
            if (totalPages > 1)
            {
                string pagesPrint = Print.centerString(Strings.Get("current_page") + (pageToLoad + 1) + " / " + totalPages)[0];
                pagesPrint = Print.replaceAt(pagesPrint, Strings.Get("previous_page"), leftPad + 3);
                pagesPrint = Print.replaceAt(pagesPrint, Strings.Get("next_page"), SizeHandler.WindowWidth - 17);
                Print.printWhenPossible(pagesPrint, SizeHandler.WindowHeight - 2, 0, false);
            }

            Navigation.handlePointerMovementPrint();
        }

        public static void chatMessagesEdit()
        {
            Print.Canvas.Clear();
            Navigation.currentPos = 0;
            Navigation.consolePosLast = 0;

            currentWindow = "chatMessagesEdit";
            windowType = "messageEdit";
            showCursor = true;
            topPad = SizeHandler.HeightCenter - 2;
            leftPad = SizeHandler.WidthCenter;
            maxPos = 3;

            if (Settings.chatMessages.Count > messageIndex)
            {
                Navigation.currentInput = Settings.chatMessages[messageIndex];
            }
            else
            {
                Navigation.currentInput = "";
            }

            updateMessageEdit();

            Print.printCentered(Strings.Get("save_button").PadRight(14) + Strings.Get("delete_button").PadRight(15) + Strings.Get("cancel_button"), topPad + 3, false);


            Navigation.handlePointerMovementPrint();
        }

        public static void updateMessageEdit()
        {
            string message = Navigation.currentInput;
            int chunkLength = 100; // Length of each chunk

            List<string> chunks = new List<string>();

            // Extract chunks from the input message
            for (int i = 0; i < message.Length; i += chunkLength)
            {
                int length = Math.Min(chunkLength, message.Length - i);
                chunks.Add(message.Substring(i, length));
            }

            string chunk1 = chunks.Count > 0 ? chunks[0] : "";
            string chunk2 = chunks.Count > 1 ? chunks[1] : "";


            // make sure the second line is wiped if it has something
            if (chunk2.Length == 0)
            {
                Print.printCentered(chunk2, topPad + 1, false, true);
            }

            // print first line
            Print.printCentered(chunk1, topPad, false, true);

            // only print second line if needed
            if (chunk2.Length > 0)
            {
                Print.printCentered(chunk2, topPad + 1, false, true);
            }
        }
    }
}

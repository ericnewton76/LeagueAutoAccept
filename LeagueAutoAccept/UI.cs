﻿using System;
using System.Collections.Generic;

namespace LeagueAutoAccept
{
    internal class UI
    {
        public const string ClosedWindow = "";
        public static string currentWindow = ClosedWindow;
        // pages/messageEdit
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
                case "chatMessagesWindow":
                    chatMessagesWindow();
                    break;
                case "chatMessagesEdit":
                    chatMessagesEdit();
                    Navigation.currentInput = input;
                    updateMessageEdit();
                    break;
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

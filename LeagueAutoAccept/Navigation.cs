﻿using System;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace League_Auto_Accept
{
    internal class Navigation
    {
        public static int currentPos = 0;
        public static int consolePosLast = 0;
        public static int searchPos = 0;

        public static string currentInput = "";

        public static void HandleKey(ConsoleKeyInfo key)
        {
            bool movePointer = false;

            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                case ConsoleKey.DownArrow:
                case ConsoleKey.RightArrow:
                case ConsoleKey.LeftArrow:
                    movePointer = handlePointerMovement(key.Key);
                    break;

                case ConsoleKey.Escape:
                    handleNavEscape();
                    break;

                case ConsoleKey.Enter:
                    handleNavEnter();
                    break;

                case ConsoleKey.Backspace:
                    handleInputBackspace();
                    break;

                default:
                    handleInput(key.KeyChar);
                    break;
            }

            if (currentInput == "Lochel" && UI.windowType == "grid")
            {
                UI.printHeart();
            }
            else if (movePointer)
            {
                updatePointer();
            }
        }

        public static void updatePointer()
        {
            handlePointerMovementPrint();
            consolePosLast = currentPos;
        }

        private static bool handlePointerMovement(ConsoleKey key)
        {
            switch (UI.windowType)
            {
                case "messageEdit":
                    return handlePointerMovementSideways(key);

                case "grid":
                    return handlePointerMovementGrid(key);

                case "pages":
                    return handlePointerMovementPages(key);
            }
            return false;
        }

        private static bool handlePointerMovementSideways(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.LeftArrow:
                    if (currentPos == 0)
                    {
                        return false;
                    }
                    currentPos--;
                    return true;

                case ConsoleKey.UpArrow:
                    if (currentPos == 0)
                    {
                        return false;
                    }
                    currentPos--;
                    return true;

                case ConsoleKey.RightArrow:
                    if (currentPos + 1 == UI.maxPos)
                    {
                        return false;
                    }
                    currentPos++;
                    return true;

                case ConsoleKey.DownArrow:
                    if (currentPos + 1 == UI.maxPos)
                    {
                        return false;
                    }
                    currentPos++;
                    return true;
            }
            return false;
        }

        private static bool handlePointerMovementGrid(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.UpArrow:
                    if (currentPos == 0)
                    {
                        return false;
                    }
                    currentPos--;
                    return true;

                case ConsoleKey.DownArrow:
                    if (currentPos + 1 == UI.maxPos)
                    {
                        return false;
                    }
                    currentPos++;
                    return true;

                case ConsoleKey.RightArrow:
                    if (currentPos + UI.totalRows >= UI.maxPos)
                    {
                        return false;
                    }
                    currentPos += UI.totalRows;
                    return true;

                case ConsoleKey.LeftArrow:
                    if (currentPos <= 0)
                    {
                        currentPos = 0;
                        return false;
                    }
                    currentPos -= UI.totalRows;
                    return true;
            }
            return false;
        }

        private static bool handlePointerMovementPages(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.UpArrow:
                    if (currentPos == 0)
                    {
                        return false;
                    }
                    currentPos--;
                    return true;

                case ConsoleKey.DownArrow:
                    if (currentPos + 1 == UI.maxPos)
                    {
                        return false;
                    }
                    currentPos++;
                    return true;

                case ConsoleKey.RightArrow:
                    if (UI.currentPage + 1 == UI.totalPages)
                    {
                        return false;
                    }
                    // TODO: improve this somehow
                    UI.currentPage++;
                    currentPos = 0;
                    UI.chatMessagesWindow(UI.currentPage);
                    return true;

                case ConsoleKey.LeftArrow:
                    if (UI.currentPage == 0)
                    {
                        return false;
                    }
                    // TODO: improve this somehow
                    UI.currentPage--;
                    currentPos = 0;
                    UI.chatMessagesWindow(UI.currentPage);
                    return true;
            }
            return false;
        }

        private static void handleNavEscape()
        {
            switch (UI.currentWindow)
            {
                case "chatMessagesEdit":
                    UI.chatMessagesWindow();
                    break;
                default:
                    if (currentInput == "Lochel" && UI.windowType == "grid")
                    {
                        currentInput = "";
                    }
                    UI.close();
                    break;
            }
        }

        private static void handleNavEnter()
        {
            switch (UI.currentWindow)
            {
                case "champSelector":
                case "spellSelector":
                case "runeSelector":
                    if (currentInput != "Lochel")
                    {
                        if (UI.currentWindow == "champSelector")
                        {
                            Settings.saveSelectedChamp();
                        }
                        else if (UI.currentWindow == "spellSelector")
                        {
                            Settings.saveSelectedSpell();
                        }
                        else if (UI.currentWindow == "runeSelector")
                        {
                            Settings.saveSelectedRune();
                        }
                        UI.close();
                    }
                    break;
                case "chatMessagesWindow":
                    UI.messageIndex = currentPos;
                    UI.chatMessagesEdit();
                    break;
                case "chatMessagesEdit":
                    chatMessagesEditNav();
                    break;
            }
        }

        private static void handleInputBackspace()
        {
            if (UI.currentWindow == "champSelector" || UI.currentWindow == "spellSelector" || UI.currentWindow == "runeSelector")
            {
                if (currentInput.Length > 0)
                {
                    currentInput = currentInput.Remove(currentInput.Length - 1);
                    UI.updateCurrentFilter();
                }
            }
            else if (UI.currentWindow == "chatMessagesEdit")
            {
                if (currentInput.Length > 0)
                {
                    currentInput = currentInput.Remove(currentInput.Length - 1);
                    UI.updateMessageEdit();
                }
            }
        }

        private static void handleInput(char key)
        {
            // Keys such as F1, Home or Tab don't type anything visible
            if (char.IsControl(key))
            {
                return;
            }

            if (UI.currentWindow == "champSelector" || UI.currentWindow == "spellSelector"|| UI.currentWindow == "runeSelector")
            {
                if (currentInput.Length < 100)
                {
                    currentInput += key;
                    UI.updateCurrentFilter();
                }
            }
            if (UI.currentWindow == "chatMessagesEdit")
            {
                if (currentInput.Length < 200)
                {
                    currentInput += key;
                    UI.updateMessageEdit();
                }
            }
        }

        public static void handlePointerMovementPrint()
        {
            {
                int positionLeft = 0;
                int positionTop = 0;
                // Handle consolePosLast (previous position)
                if (UI.currentWindow == "chatMessagesEdit")
                {
                    positionTop = UI.topPad + 3;
                    switch (consolePosLast)
                    {
                        case 0:
                            positionLeft = UI.leftPad - 21;
                            break;
                        case 1:
                            positionLeft = UI.leftPad - 7;
                            break;
                        case 2:
                            positionLeft = UI.leftPad + 8;
                            break;
                    }
                }
                else
                {
                    int[] consolePos = getPositionOnConsole(consolePosLast);
                    positionLeft = consolePos[1];
                    positionTop = consolePos[0];
                }
                Print.printWhenPossible("  ", positionTop, positionLeft, false);
            }


            {
                int positionLeft = 0;
                int positionTop = 0;
                if (UI.currentWindow == "chatMessagesEdit")
                {
                    positionTop = UI.topPad + 3;
                    switch (currentPos)
                    {
                        case 0:
                            positionLeft = UI.leftPad - 21;
                            break;
                        case 1:
                            positionLeft = UI.leftPad - 7;
                            break;
                        case 2:
                            positionLeft = UI.leftPad + 8;
                            break;
                    }
                }
                else
                {
                    int[] consolePos = getPositionOnConsole(currentPos);
                    positionLeft = consolePos[1];
                    positionTop = consolePos[0];
                }
                Print.printWhenPossible("->", positionTop, positionLeft, false);
            }
        }

        private static int[] getPositionOnConsole(int pos)
        {
            // Calculate the current row
            double row1 = pos / UI.totalRows;       //  1.111111111111111
            double row2 = Math.Floor(row1);         //  1

            // Calculate the current column
            double column1 = row2 * UI.totalRows;   //  27
            double column2 = pos - column1;         //  3

            // Convert to integer, caclulate column width
            int column = Convert.ToInt32(column2);
            int row = Convert.ToInt32(row2) * UI.columnSize;

            if (column < 0)
                column = 0;
            if (row < 0)
                row = 0;

            return new int[] { column + UI.topPad, row + UI.leftPad };
        }

        private static void chatMessagesEditNav()
        {
            if (currentPos == 0)
            {
                //save
                if (currentInput.Length == 0)
                {
                    Settings.deleteChatMessage();
                }
                else
                {
                    Settings.updateChatMessage();
                }
                UI.chatMessagesWindow();
            }
            else if (currentPos == 1)
            {
                //delete
                Settings.deleteChatMessage();
                UI.chatMessagesWindow();
            }
            else if (currentPos == 2)
            {
                //cancel
                UI.chatMessagesWindow();
            }
        }
    }
}


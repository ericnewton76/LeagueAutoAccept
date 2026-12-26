using System;
using League_Auto_Accept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept
{
    /// <summary>
    /// Bridge that runs the pickers and the chat screens (UI, Navigation, Print) as one screen on the
    /// back stack. To be removed once they are ported.
    /// </summary>
    internal sealed class LegacyScreen : IScreen
    {
        private LegacyScreen()
        {
        }

        public ScreenPosition? Caret => UI.showCursor
            ? new ScreenPosition(UI.cursorPosition[0], UI.cursorPosition[1])
            : null;

        public static void OpenChampions(ScreenHost host, int picker) => Open(host, () =>
        {
            UI.currentChampPicker = picker;
            UI.champSelector();
        });

        public static void OpenRunes(ScreenHost host, int picker) => Open(host, () =>
        {
            UI.currentChampPicker = picker;
            UI.runeSelector();
        });

        public static void OpenSpells(ScreenHost host, int slot) => Open(host, () =>
        {
            UI.currentSpellSlot = slot;
            UI.spellSelector();
        });

        public static void OpenChatMessages(ScreenHost host) => Open(host, () => UI.chatMessagesWindow());

        public IRenderable Render(Size size)
        {
            if (Print.Canvas.Size.Equals(size) == false)
            {
                SetSize(size);
                UI.reloadWindow();
            }
            return Print.Canvas;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            Navigation.HandleKey(key);
            if (UI.currentWindow == UI.ClosedWindow)
            {
                host.Back();
            }
        }

        private static void Open(ScreenHost host, Action open)
        {
            SetSize(host.Size);
            open();
            host.Push(new LegacyScreen());
        }

        private static void SetSize(Size size)
        {
            Print.Canvas = new TextGrid(size);
            SizeHandler.setWindowSize(size.Width, size.Height);
        }
    }
}

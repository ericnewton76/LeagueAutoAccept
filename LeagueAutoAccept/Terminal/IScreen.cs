using System;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Terminal
{
    /// <summary>A full-window screen. Only the UI thread calls its members.</summary>
    internal interface IScreen
    {
        /// <summary>Where to show the text cursor after drawing, or null to hide it.</summary>
        ScreenPosition? Caret => null;

        /// <summary>Whether it shows a time that runs, so that it has to be drawn again without any other change.</summary>
        bool IsCountingDown => false;

        IRenderable Render(Size size);

        void HandleKey(ConsoleKeyInfo key, ScreenHost host);
    }
}

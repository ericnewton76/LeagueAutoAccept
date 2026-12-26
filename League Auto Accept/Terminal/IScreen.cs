using System;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace League_Auto_Accept.Terminal
{
    /// <summary>A full-window screen. Only the UI thread calls its members.</summary>
    internal interface IScreen
    {
        /// <summary>Where to show the text cursor after drawing, or null to hide it.</summary>
        ScreenPosition? Caret => null;

        IRenderable Render(Size size);

        void HandleKey(ConsoleKeyInfo key, ScreenHost host);
    }
}

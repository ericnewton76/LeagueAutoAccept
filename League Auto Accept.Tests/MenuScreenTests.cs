using System;
using System.Collections.Generic;
using System.Linq;
using League_Auto_Accept.Screens;
using League_Auto_Accept.Terminal;
using Xunit;

namespace League_Auto_Accept.Tests
{
    public sealed class MenuScreenTests
    {
        private readonly TestMenu handler = new();
        private readonly MenuScreen screen;

        public MenuScreenTests()
        {
            screen = new MenuScreen(handler);
        }

        private void Press(ConsoleKey key, char character = '\0')
        {
            screen.HandleKey(new ConsoleKeyInfo(character, key, false, false, false), null);
        }

        [Fact]
        public void Keys_reach_the_handler_with_the_selected_item()
        {
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.D7, '7');
            Press(ConsoleKey.Backspace, '\b');
            Press(ConsoleKey.Escape);

            Assert.Equal(new[] { "enter item0", "enter item1", "digit item1 7", "digit item1 -1", "escape" }, handler.Calls);
        }

        private sealed class TestMenu : MenuHandler
        {
            public List<string> Calls { get; } = new();

            public override Menu CreateMenu() => new()
            {
                Items = Enumerable.Range(0, 2).Select(i => new MenuItem { Id = "item" + i, Label = "Item " + i }).ToArray()
            };

            public override void OnEnter(MenuItem item, ScreenHost host) => Calls.Add("enter " + item.Id);

            public override void OnDigit(MenuItem item, int digit) => Calls.Add($"digit {item.Id} {digit}");

            public override void OnEscape(ScreenHost host) => Calls.Add("escape");
        }
    }
}

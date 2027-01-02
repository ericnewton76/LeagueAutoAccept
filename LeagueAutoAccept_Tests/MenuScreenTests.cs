using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class MenuScreenTests
    {
        private readonly TestScreen screen = new();

        private void Press(ConsoleKey key, char character = '\0')
        {
            screen.HandleKey(new ConsoleKeyInfo(character, key, false, false, false), null);
        }

        [Fact]
        public void WhenAKeyIsPressed_ThenTheScreenActsOnTheSelectedItem()
        {
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.D7, '7');
            Press(ConsoleKey.N, 'n');
            Press(ConsoleKey.Backspace, '\b');
            Press(ConsoleKey.LeftArrow);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Escape);

            Assert.Equal(new[] { "enter item0", "enter item1", "digit item1 7", "character item1 n", "backspace item1", "decrease item1", "increase item1", "escape" }, screen.Calls);
        }

        [Fact]
        public void WhenAnItemChanges_ThenTheNextDrawShowsItsNewValueAndColor()
        {
            Assert.Equal(("low", Color.Red), DrawnValue());

            screen.Value = "high";
            screen.ValueStyle = new Style(Color.Green);

            Assert.Equal(("high", Color.Green), DrawnValue());
        }

        /// <summary>The value of the last item, which is the last text on the screen.</summary>
        private (string Text, Color Color) DrawnValue()
        {
            var size = new Size(80, 20);
            Segment value = screen.Render(size)
                .Render(RenderOptions.Create(new TestConsole()), size.Width)
                .Last(segment => string.IsNullOrWhiteSpace(segment.Text) == false);
            return (value.Text, value.Style.Foreground);
        }

        private sealed class TestScreen : MenuScreen
        {
            public TestScreen()
            {
                Menu.Add(new MenuItem("item0"));
                Menu.Add(new MenuItem("item1"));
            }

            public List<string> Calls { get; } = new();

            public string Value { get; set; } = "low";

            public Style ValueStyle { get; set; } = new(Color.Red);

            protected override void UpdateItems()
            {
                Menu["item1"].Value = Value;
                Menu["item1"].ValueStyle = ValueStyle;
            }

            public override void OnEnter(MenuItem item, ScreenHost host) => Calls.Add("enter " + item.Id);

            public override void OnDigit(MenuItem item, int digit) => Calls.Add($"digit {item.Id} {digit}");

            public override void OnCharacter(MenuItem item, char character) => Calls.Add($"character {item.Id} {character}");

            public override void OnBackspace(MenuItem item) => Calls.Add("backspace " + item.Id);

            public override void OnDecrease(MenuItem item) => Calls.Add("decrease " + item.Id);

            public override void OnIncrease(MenuItem item) => Calls.Add("increase " + item.Id);

            public override void OnEscape(ScreenHost host) => Calls.Add("escape");
        }
    }
}

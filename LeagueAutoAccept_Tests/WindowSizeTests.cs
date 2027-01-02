using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;
using Xunit.Abstractions;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class WindowSizeTests : IDisposable
    {
        private static readonly Size Minimum = AppWindow.MinimumSize;

        private readonly ITestOutputHelper output;

        public WindowSizeTests(ITestOutputHelper output)
        {
            this.output = output;
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
        }

        public void Dispose()
        {
            Strings.CurrentLanguage = "en";
            SettingsStore.Current.ChatMessages = new List<string>();
        }

        private static MainScreen CreateMainScreen() => new(new FakeLeagueClient().CreateLogic());

        private string[] Draw(IScreen screen, int width, int height)
        {
            var grid = new GridConsole(width, height);
            var host = new ScreenHost(screen, () => Minimum);
            new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { }).ProcessQueue(0);
            output.WriteLine($"{width}x{height}\n" + string.Join('\n', grid.Lines));
            return grid.Lines;
        }

        [Theory]
        [InlineData(120, 30, 8)]
        [InlineData(97, 27, 8)]
        [InlineData(97, 26, 5)]
        [InlineData(120, 24, 5)]
        [InlineData(90, 40, 5)]
        [InlineData(80, 24, 5)]
        [InlineData(80, 22, 3)]
        [InlineData(70, 40, 3)]
        public void WhenTheWindowGetsSmaller_ThenTheBannerDoesToo(int width, int height, int bannerHeight)
        {
            string[] lines = Draw(CreateMainScreen(), width, height);

            int first = Array.FindIndex(lines, line => line.Length > 0);
            Assert.Equal(bannerHeight, lines.Skip(first).TakeWhile(line => line.Length > 0).Count());
        }

        [Fact]
        public void WhenTheWindowHasTheMinimumSize_ThenTheWholeMainMenuFits()
        {
            string[] lines = Draw(CreateMainScreen(), Minimum.Width, Minimum.Height);

            Assert.Contains(lines, line => line.StartsWith(Strings.Get("first_pick")) || line.Contains(" " + Strings.Get("first_pick")));
            Assert.Contains(lines, line => line.Contains(Strings.Get("automation")));
            Assert.Contains(lines, line => line.Contains(Strings.Get("phase") + " .."));
            Assert.EndsWith(" Info", lines[^1]);
            Assert.DoesNotContain(lines, line => line.Contains('~'));
        }

        [Fact]
        public void WhenThereIsANextAction_ThenTheMainMenuStillFitsTheMinimumSize()
        {
            var league = new FakeLeagueClient { Phase = "ReadyCheck" };
            MainLogic mainLogic = league.CreateLogic();
            mainLogic.ClientOpened();
            mainLogic.poll();
            Assert.NotNull(mainLogic.nextAction);

            string[] withoutAction = Draw(CreateMainScreen(), Minimum.Width, Minimum.Height);
            string[] lines = Draw(new MainScreen(mainLogic), Minimum.Width, Minimum.Height);
            // Only one line is different
            Assert.Single(lines.Zip(withoutAction), pair => pair.First != pair.Second);
        }

        [Fact]
        public void WhenTheWindowIsLargerThanTheMinimum_ThenThereIsAnEmptyLineAboveTheButtons()
        {
            for (int height = Minimum.Height; height <= 40; height++)
            {
                string[] lines = Draw(CreateMainScreen(), 120, height);

                int phase = Array.FindIndex(lines, line => line.Contains("Phase .."));
                int buttons = Array.FindIndex(lines, line => line.EndsWith(" Info"));
                Assert.Contains("Automation (Space)", lines[phase - 1]);
                Assert.Equal(height == Minimum.Height ? 1 : 2, buttons - phase);
            }
        }

        [Fact]
        public void WhenTheWindowHasTheStartSize_ThenEveryRoleIsShown()
        {
            string header = Draw(CreateMainScreen(), AppWindow.StartSize.Width, AppWindow.StartSize.Height).Single(line => line.Contains(Strings.Get("role_jungle")));

            Assert.All(new[] { "role_top", "role_middle", "role_bottom", "role_support" }, key => Assert.Contains(Strings.Get(key), header));
            Assert.DoesNotContain(">>", header);
        }

        [Fact]
        public void WhenNotEveryRoleFits_ThenTheRolesScrollWithTheSelection()
        {
            var grid = new GridConsole(Minimum.Width, Minimum.Height);
            var host = new ScreenHost(CreateMainScreen(), () => Minimum);
            var ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
            ui.ProcessQueue(0);
            Assert.Contains(grid.Lines, line => line.Contains(">>") && line.Contains(Strings.Get("role_top")));

            for (int i = 0; i < 5; i++)
            {
                ui.Post(() => host.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.RightArrow, false, false, false)));
            }
            ui.ProcessQueue(0);
            output.WriteLine(string.Join('\n', grid.Lines));
            Assert.Contains(grid.Lines, line => line.Contains("<<") && line.Contains(Strings.Get("role_support")) && line.Contains(">>") == false);
        }

        [Fact]
        public void WhenTheWindowHasTheMinimumSize_ThenEveryDescriptionFits()
        {
            foreach (MenuScreen menu in new MenuScreen[] { new SpellsScreen(new ChampionPick(), Role.Jungle), new SettingsScreen(SettingsStore.Current), new DelaysScreen(SettingsStore.Current), new ArenaScreen(SettingsStore.Current), new LanguagesScreen() })
            {
                var grid = new GridConsole(Minimum.Width, Minimum.Height);
                var host = new ScreenHost(menu, () => Minimum);
                var ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
                ui.ProcessQueue(0);
                int firstRow = Array.FindIndex(grid.Lines, line => line.Length > 0);
                for (int i = 0; i < 12; i++)
                {
                    output.WriteLine(string.Join('\n', grid.Lines) + "\n----");
                    Assert.Equal(firstRow, Array.FindIndex(grid.Lines, line => line.Length > 0));
                    Assert.DoesNotContain(grid.Lines, line => line.Contains('~'));

                    // Compared as words, because the lines are wrapped
                    string shown = Words(string.Join(' ', grid.Lines));
                    MenuItem item = menu.Menu.Items[Math.Min(i, menu.Menu.Items.Count - 1)];
                    Assert.Contains(Words(string.Join(' ', item.DescriptionKeys.Select(Strings.Get))), shown);

                    ui.Post(() => host.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false)));
                    ui.ProcessQueue(0);
                }
            }
        }

        [Fact]
        public void WhenAMenuExplainsItsKeys_ThenThatStaysBelowEveryDescriptionInTheSmallestWindow()
        {
            // As many items as fit
            int itemCount = Minimum.Height - 4;
            var menu = new TestScreen(itemCount);
            for (int i = 0; i < itemCount; i++)
            {
                string[] lines = Draw(menu, Minimum.Width, Minimum.Height);
                Assert.Equal("Description" + i, lines[^2].Trim());
                Assert.Equal("Test key 1 · Test key 2", lines[^1].Trim());
                menu.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false), null);
            }
        }

        private sealed class TestScreen : MenuScreen
        {
            public TestScreen(int itemCount)
            {
                Menu.RowsAboveCenter = 3;
                Menu.KeysExplanationPanel = ["Test key 1", "Test key 2"];
                for (int i = 0; i < itemCount; i++)
                {
                    Menu.Add(new MenuItem("Item" + i, "Description" + i));
                }
            }
        }

        private static string Words(string text) => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        [Fact]
        public void WhenALongMessageIsEditedInTheSmallestWindow_ThenAllOfItAndTheButtonsAreShown()
        {
            string message = string.Concat(Enumerable.Range(0, 200).Select(i => (char)('a' + i % 26)));
            SettingsStore.Current.ChatMessages = new List<string> { message };

            string[] lines = Draw(new ChatEditScreen(0), Minimum.Width, Minimum.Height);

            Assert.Contains(message, string.Concat(lines.Select(line => line.Trim())));
            Assert.Contains(lines, line => line.Contains("-> Save") && line.Contains("Cancel"));
        }

        [Fact]
        public void WhenThereAreManyMessagesInTheSmallestWindow_ThenThePageLineDoesNotOverlap()
        {
            SettingsStore.Current.ChatMessages = Enumerable.Range(0, 300).Select(i => "Message" + i).ToList();

            string[] lines = Draw(new ChatListScreen(), Minimum.Width, Minimum.Height);

            Assert.Matches(@"<- previous page +Current page: 1 / \d+ +next page ->", lines[^2]);
        }

        [Fact]
        public void WhenTheInfoIsShownInTheSmallestWindow_ThenTheLastContributorFits()
        {
            string version = Updater.appVersion;
            Updater.appVersion = "3.7";
            string[] lines = Draw(new InfoScreen(), Minimum.Width, Minimum.Height);
            Updater.appVersion = version;

            Assert.Contains(lines, line => line.Contains("ericnewton76"));
        }

        [Theory]
        [InlineData("a bc def", 4, new[] { "a bc", "def" })]
        [InlineData("abcdef", 4, new[] { "abcd", "ef" })]
        [InlineData("", 4, new[] { "" })]
        public void WhenTextIsWrapped_ThenItBreaksBetweenWordsWherePossible(string text, int width, string[] expected)
        {
            Assert.Equal(expected, TextGrid.Wrap(text, width));
        }
    }
}

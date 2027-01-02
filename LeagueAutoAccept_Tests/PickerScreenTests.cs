using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class PickerScreenTests : IDisposable
    {
        private readonly GridConsole grid = new(120, 30);
        private readonly ScreenHost host;
        private readonly UiThread ui;
        private readonly List<string> picked = new();
        private readonly ILeagueClient originalClient = LeagueClients.Current;

        public PickerScreenTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            Assert.False(SettingsStore.saveSettings);
            host = new ScreenHost(new FakeScreen("root"), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
            ui.ProcessQueue(0);
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            LeagueData.clear();
            File.Delete(LeagueCache.FilePath);
            SettingsStore.saveSettings = false;
            File.Delete(TestSettingsFile.Path);
        }

        private string Shown => string.Join('\n', grid.Lines);

        private static IEnumerable<string> Names(int count) => Enumerable.Range(1, count).Select(i => "Item" + i);

        private void Open(IEnumerable<string> names) => Open(new PickerSource<string>
        {
            Name = name => name,
            IsLoaded = () => true,
            Load = _ => throw new InvalidOperationException("Already loaded."),
            Items = names.ToList,
            FailedKey = "failed_load_runes"
        });

        private void Open(PickerSource<string> source)
        {
            ui.Post(() => new PickerScreen<string>(source, picked.Add).Open(host));
            ui.ProcessQueue(0);
        }

        private void Press(ConsoleKey key, int times = 1, char character = '\0')
        {
            for (int i = 0; i < times; i++)
            {
                ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, false, false)));
            }
            ui.ProcessQueue(0);
        }

        private void Type(string text)
        {
            foreach (char character in text)
            {
                Press(ConsoleKey.NoName, character: character);
            }
        }

        private void Resize(int width, int height)
        {
            grid.Resize(width, height);
            ui.ProcessQueue(0);
        }

        private void WaitUntilShown(string text)
        {
            var timer = Stopwatch.StartNew();
            while (Shown.Contains(text) == false)
            {
                Assert.True(timer.Elapsed < TimeSpan.FromSeconds(10), "Never shown: " + text + "\n" + Shown);
                ui.ProcessQueue(20);
            }
        }

        [Fact]
        public void WhenTypingAFilterInAnyCase_ThenMatchingItemsShowAndTheChosenOneIsReturned()
        {
            Open(new[] { "Ahri", "Jinx", "Shen", "Ashe" });
            Type("SHE");
            Assert.StartsWith("-> Shen", grid.Lines[0]);
            Assert.StartsWith("   Ashe", grid.Lines[1]);
            Assert.DoesNotContain("Ahri", Shown);

            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal(new[] { "Ashe" }, picked);
            Assert.Contains("root", Shown);
        }

        [Fact]
        public void WhenTheFilterChanges_ThenThePointerMovesToTheFirstItem()
        {
            Open(Names(5));
            Press(ConsoleKey.DownArrow, 3);
            Type("i");
            Assert.StartsWith("-> Item1", grid.Lines[0]);

            Press(ConsoleKey.DownArrow, 3);
            Press(ConsoleKey.Backspace, character: '\b');
            Assert.StartsWith("-> Item1", grid.Lines[0]);
        }

        [Fact]
        public void WhenEnterIsPressedWithoutMatches_ThenNothingIsPicked()
        {
            Open(Names(5));
            Type("zzz");
            Assert.DoesNotContain("->", Shown);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Empty(picked);
            Assert.Contains("root", Shown);
        }

        // 28 rows a column in this window, so 60 items take three columns
        [Theory]
        [InlineData("L", "Item1")]
        [InlineData("DDL", "Item3")]
        [InlineData("U", "Item1")]
        [InlineData("DR", "Item30")]
        [InlineData("RR", "Item57")]
        [InlineData("RRR", "Item57")]
        [InlineData("RL", "Item1")]
        [InlineData("DDDDDRR", "Item34")]
        [InlineData("RRDDDDD", "Item60")]
        public void WhenArrowKeysArePressed_ThenThePointerStaysOnTheItems(string arrows, string expected)
        {
            Open(Names(60));
            foreach (char arrow in arrows)
            {
                Press(arrow switch
                {
                    'L' => ConsoleKey.LeftArrow,
                    'R' => ConsoleKey.RightArrow,
                    'U' => ConsoleKey.UpArrow,
                    _ => ConsoleKey.DownArrow
                });
            }
            Press(ConsoleKey.Enter);

            Assert.Equal(new[] { expected }, picked);
        }

        [Fact]
        public void WhenTheColumnsDoNotAllFit_ThenTheyScroll()
        {
            // Eight columns, of which six fit
            Open(Names(28 * 7 + 1));
            Assert.Contains(">>", grid.Lines[29]);
            Assert.DoesNotContain("<<", grid.Lines[29]);

            Press(ConsoleKey.RightArrow, 5);
            Assert.StartsWith("   Item1 ", grid.Lines[0]);

            Press(ConsoleKey.RightArrow, 2);
            Assert.StartsWith("   Item57 ", grid.Lines[0]);
            Assert.Contains("-> Item197", grid.Lines[0]);
            Assert.Contains("<<", grid.Lines[29]);
            Assert.DoesNotContain(">>", grid.Lines[29]);

            Press(ConsoleKey.LeftArrow, 7);
            Assert.StartsWith("-> Item1 ", grid.Lines[0]);
        }

        [Fact]
        public void WhenTheWindowGetsWider_ThenMoreColumnsFit()
        {
            Open(Names(28 * 7));
            Assert.DoesNotContain("Item196", Shown);

            Resize(140, 30);
            Assert.Contains("Item196", Shown);
            Assert.DoesNotContain(">>", Shown);
        }

        [Fact]
        public void WhenTheWindowIsResized_ThenTheFilterAndTheSelectedItemAreKept()
        {
            Open(Names(60));
            Type("item");
            Press(ConsoleKey.RightArrow, 2);

            Resize(140, 40);

            Assert.Contains("-> Item57", Shown);
            Assert.Contains("Search: item", grid.Lines[39]);
            Assert.True(grid.CursorVisible);
        }

        [Fact]
        public void WhenNamesAreLong_ThenTheColumnsWidenAndVeryLongNamesAreCut()
        {
            Open(Names(28).Append(new string('x', 30)).Append(new string('y', 80)));
            Assert.EndsWith("   " + new string('x', 30), grid.Lines[0].TrimEnd());
            Assert.Contains("   " + new string('y', 35) + "~", grid.Lines[1]);
            Assert.DoesNotContain(new string('y', 36), Shown);
        }

        [Fact]
        public void WhenANameLooksLikeMarkup_ThenItIsShownAsText()
        {
            Open(new[] { "[red]page[/]", "[" });
            Assert.StartsWith("-> [red]page[/]", grid.Lines[0]);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        public void WhenAKeyWithoutAPrintableCharacterIsPressed_ThenNothingIsTyped(ConsoleKey key, char character)
        {
            Open(Names(5));
            Type("it");
            Press(key, character: character);
            Assert.EndsWith("Search: it", grid.Lines[29].TrimEnd());
        }

        [Fact]
        public void WhenLochelIsTyped_ThenTheHeartShowsAndNothingIsPicked()
        {
            Open(Names(5));
            Type("Lochel");
            Assert.Contains("oooo   oooo", Shown);

            Press(ConsoleKey.Enter);
            Assert.Contains("oooo   oooo", Shown);

            Press(ConsoleKey.Escape);
            Assert.Contains("root", Shown);
            Assert.Empty(picked);
        }

        [Fact]
        public void WhenTypingWhileLoading_ThenProgressShowsAndTheTextIsKept()
        {
            using var finish = new ManualResetEventSlim();
            Open(Slow(finish, loaded: true));
            WaitUntilShown("Asking League");
            Type("item2");
            Press(ConsoleKey.Enter);
            Assert.Empty(picked);

            finish.Set();
            WaitUntilShown("-> Item2");
            Assert.DoesNotContain("Asking League", Shown);
            Assert.DoesNotContain("Item1", Shown);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenEscapeIsPressedWhileLoading_ThenThePickerClosesAndTheLateResultChangesNothing(bool loaded)
        {
            using var finish = new ManualResetEventSlim();
            using var finished = new ManualResetEventSlim();
            Open(Slow(finish, loaded, finished));
            WaitUntilShown("Asking League");

            Press(ConsoleKey.Escape);
            Assert.Contains("root", Shown);
            Assert.DoesNotContain("Asking League", Shown);

            finish.Set();
            Assert.True(finished.Wait(TimeSpan.FromSeconds(10)));
            ui.ProcessQueue(200);
            Assert.Contains("root", Shown);
            Assert.Null(host.Status);
        }

        [Theory]
        [InlineData(ConsoleKey.Enter)]
        [InlineData(ConsoleKey.Escape)]
        public void WhenLoadingFails_ThenAMessageReplacesThePicker(ConsoleKey key)
        {
            using var finish = new ManualResetEventSlim(true);
            Open(Slow(finish, loaded: false));
            WaitUntilShown("Failed to load rune pages");
            Assert.Contains("-> OK", Shown);
            Assert.DoesNotContain("Search", Shown);
            Assert.False(grid.CursorVisible);

            Press(key);
            Assert.Contains("root", Shown);
            Assert.Empty(picked);
        }

        [Fact]
        public void WhenLoadingThrows_ThenItCountsAsAFailure()
        {
            Open(new PickerSource<string>
            {
                Name = name => name,
                IsLoaded = () => false,
                Load = _ => throw new InvalidOperationException(),
                Items = Array.Empty<string>,
                FailedKey = "failed_load_runes"
            });
            WaitUntilShown("Failed to load rune pages");
        }

        [Fact]
        public void WhenABanIsPicked_ThenTheChampionShownIsSaved()
        {
            LeagueData.champsSorted = new List<LeagueItem>
            {
                new() { name = "Ahri", id = "103" },
                new() { name = "Special Jinx", id = "10222" },
                new() { name = "Jinx", id = "222" }
            };
            var ban = new Choice();

            ui.Post(() => Pickers.Bans(ban).Open(host));
            Type("jinx");
            Assert.DoesNotContain("Special", Shown);
            Press(ConsoleKey.Enter);
            Assert.Equal(("Jinx", "222"), (ban.Name, ban.Id));

            ui.Post(() => Pickers.Bans(ban).Open(host));
            Type("none");
            Press(ConsoleKey.Enter);
            Assert.Equal(("None", "-1"), (ban.Name, ban.Id));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenTheSpellPickerOpens_ThenOnlyJunglersAreOfferedSmite(bool isJungle)
        {
            LeagueData.spellsSorted = new List<SummonerSpell> { new() { name = "Flash", id = "4" }, new() { name = "Smite", id = "11" } };

            ui.Post(() => Pickers.Spells(new Choice(), new Choice(), isJungle).Open(host));
            ui.ProcessQueue(0);

            Assert.Contains("Flash", Shown);
            Assert.Equal(isJungle, Shown.Contains("Smite"));
        }

        [Fact]
        public void WhenTheChampionPickerOpens_ThenOnlyAvailableChampionsAreOffered()
        {
            LeagueData.champsSorted = new List<LeagueItem>
            {
                new() { name = "Ahri", id = "103" },
                new() { name = "Jinx", id = "222", free = true }
            };

            ui.Post(() => Pickers.Champions(new Choice()).Open(host));
            ui.ProcessQueue(0);

            Assert.StartsWith("-> Unselected", grid.Lines[0]);
            Assert.StartsWith("   Jinx", grid.Lines[1]);
            Assert.DoesNotContain("Ahri", Shown);
            Assert.DoesNotContain("None", Shown);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenLeagueIsClosed_ThenEveryNormalChampionOfTheCacheIsOffered(bool isBan)
        {
            CloseLeague();
            LeagueCache.SaveChampions(new List<LeagueItem>
            {
                new() { name = "Ahri", id = "103", free = true },
                new() { name = "Jinx", id = "222" },
                new() { name = "Special Jinx", id = "10222" }
            });
            var choice = new Choice();

            ui.Post(() => (isBan ? Pickers.Bans(choice) : Pickers.Champions(choice)).Open(host));
            WaitUntilShown("Ahri");
            Assert.DoesNotContain("Special", Shown);
            Type("jinx");
            Press(ConsoleKey.Enter);

            Assert.Equal(("Jinx", "222"), (choice.Name, choice.Id));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenLeagueIsClosed_ThenTheSpellsOfTheCacheAreOffered(bool isJungle)
        {
            CloseLeague();
            LeagueCache.SaveSpells(new List<SummonerSpell> { new() { name = "Flash", id = "4" }, new() { name = "Smite", id = "11" } });
            var spell = new Choice();

            ui.Post(() => Pickers.Spells(spell, new Choice(), isJungle).Open(host));
            WaitUntilShown("Flash");
            Assert.Equal(isJungle, Shown.Contains("Smite"));
            Type("flash");
            Press(ConsoleKey.Enter);

            Assert.Equal(("Flash", "4"), (spell.Name, spell.Id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("not json")]
        [InlineData("null")]
        [InlineData("""{ "champions": null }""")]
        [InlineData("""{ "champions": [null, { "name": "Ahri" }, { "name": "Jinx", "id": "x" }] }""")]
        public void WhenLeagueIsClosedWithoutAUsableCache_ThenAMessageReplacesThePicker(string cache)
        {
            CloseLeague();
            if (cache != null)
            {
                File.WriteAllText(LeagueCache.FilePath, cache);
            }

            ui.Post(() => Pickers.Champions(new Choice()).Open(host));
            WaitUntilShown(Strings.Get("open_league_and_retry"));
            Press(ConsoleKey.Enter);

            Assert.Contains("root", Shown);
        }

        private static void CloseLeague()
        {
            LeagueClients.Current = new FakeLeagueClient { IsClosed = true };
            LeagueData.clear();
        }

        [Fact]
        public void WhenAChoiceIsMade_ThenItIsWrittenToTheFileOnlyWhileSavingIsOn()
        {
            Choice original = SettingsStore.Current.TopBans[0];
            SettingsStore.Current.TopBans[0] = new Choice();
            SettingsStore.select(SettingsStore.Current.TopBans[0], "Jinx", "222");
            Assert.False(File.Exists(TestSettingsFile.Path));

            SettingsStore.saveSettings = true;
            SettingsStore.select(SettingsStore.Current.TopBans[0], "Ahri", "103");
            string saved = File.ReadAllText(TestSettingsFile.Path);
            SettingsStore.Current.TopBans[0] = original;

            Assert.Contains("Ahri", saved);
            Assert.Contains("103", saved);
        }

        private static PickerSource<string> Slow(ManualResetEventSlim finish, bool loaded, ManualResetEventSlim finished = null) => new()
        {
            Name = name => name,
            IsLoaded = () => false,
            Load = status =>
            {
                using (status.ShowWhile("Asking League"))
                {
                    finish.Wait(TimeSpan.FromSeconds(10));
                }
                finished?.Set();
                return loaded;
            },
            Items = () => new[] { "Item1", "Item2" },
            FailedKey = "failed_load_runes"
        };
    }
}

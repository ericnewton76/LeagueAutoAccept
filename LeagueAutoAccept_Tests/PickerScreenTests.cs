using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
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

        public PickerScreenTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            Assert.False(Settings.saveSettings);
            host = new ScreenHost(new FakeScreen("root"), () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });
            ui.ProcessQueue(0);
        }

        public void Dispose()
        {
            Data.champsSorted = new List<itemList>();
            Settings.saveSettings = false;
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
        public void When_typing_a_filter_in_any_case_Then_matching_items_show_and_the_chosen_one_is_returned()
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
        public void When_the_filter_changes_Then_the_pointer_moves_to_the_first_item()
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
        public void When_enter_is_pressed_without_matches_Then_nothing_is_picked()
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
        public void When_arrow_keys_are_pressed_Then_the_pointer_stays_on_the_items(string arrows, string expected)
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
        public void When_the_columns_do_not_all_fit_Then_they_scroll()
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
        public void When_the_window_gets_wider_Then_more_columns_fit()
        {
            Open(Names(28 * 7));
            Assert.DoesNotContain("Item196", Shown);

            Resize(140, 30);
            Assert.Contains("Item196", Shown);
            Assert.DoesNotContain(">>", Shown);
        }

        [Fact]
        public void When_the_window_is_resized_Then_the_filter_and_the_selected_item_are_kept()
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
        public void When_names_are_long_Then_the_columns_widen_and_very_long_names_are_cut()
        {
            Open(Names(28).Append(new string('x', 30)).Append(new string('y', 80)));
            Assert.EndsWith("   " + new string('x', 30), grid.Lines[0].TrimEnd());
            Assert.Contains("   " + new string('y', 35) + "~", grid.Lines[1]);
            Assert.DoesNotContain(new string('y', 36), Shown);
        }

        [Fact]
        public void When_a_name_looks_like_markup_Then_it_is_shown_as_text()
        {
            Open(new[] { "[red]page[/]", "[" });
            Assert.StartsWith("-> [red]page[/]", grid.Lines[0]);
        }

        [Theory]
        [InlineData(ConsoleKey.F1, '\0')]
        [InlineData(ConsoleKey.Home, '\0')]
        [InlineData(ConsoleKey.Tab, '\t')]
        public void When_a_key_without_a_printable_character_is_pressed_Then_nothing_is_typed(ConsoleKey key, char character)
        {
            Open(Names(5));
            Type("it");
            Press(key, character: character);
            Assert.EndsWith("Search: it", grid.Lines[29].TrimEnd());
        }

        [Fact]
        public void When_Lochel_is_typed_Then_the_heart_shows_and_nothing_is_picked()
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
        public void When_typing_while_loading_Then_progress_shows_and_the_text_is_kept()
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

        [Fact]
        public void When_escape_is_pressed_while_loading_Then_the_picker_closes_and_the_late_result_changes_nothing()
        {
            using var finish = new ManualResetEventSlim();
            using var finished = new ManualResetEventSlim();
            Open(Slow(finish, loaded: true, finished));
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

        [Fact]
        public void When_loading_fails_Then_the_picker_can_only_be_left()
        {
            using var finish = new ManualResetEventSlim(true);
            Open(Slow(finish, loaded: false));
            WaitUntilShown("Failed to load rune pages");
            Press(ConsoleKey.Enter);
            Assert.Contains("Press Escape to return.", Shown);
            Assert.False(grid.CursorVisible);

            Press(ConsoleKey.Escape);
            Assert.Contains("root", Shown);
            Assert.Empty(picked);
        }

        [Fact]
        public void When_loading_throws_Then_it_counts_as_a_failure()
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
        public void When_a_ban_is_picked_Then_the_champion_shown_is_saved()
        {
            Data.champsSorted = new List<itemList>
            {
                new() { name = "Ahri", id = "103" },
                new() { name = "Special Jinx", id = "10222" },
                new() { name = "Jinx", id = "222" }
            };
            string[] ban = { "Unselected", "0" };

            ui.Post(() => Pickers.Bans(ban).Open(host));
            Type("jinx");
            Assert.DoesNotContain("Special", Shown);
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "Jinx", "222" }, ban);

            ui.Post(() => Pickers.Bans(ban).Open(host));
            Type("none");
            Press(ConsoleKey.Enter);
            Assert.Equal(new[] { "None", "-1" }, ban);
        }

        [Fact]
        public void When_the_champion_picker_opens_Then_only_available_champions_are_offered()
        {
            Data.champsSorted = new List<itemList>
            {
                new() { name = "Ahri", id = "103" },
                new() { name = "Jinx", id = "222", free = true }
            };

            ui.Post(() => Pickers.Champions(new string[2]).Open(host));
            ui.ProcessQueue(0);

            Assert.StartsWith("-> Unselected", grid.Lines[0]);
            Assert.StartsWith("   Jinx", grid.Lines[1]);
            Assert.DoesNotContain("Ahri", Shown);
            Assert.DoesNotContain("None", Shown);
        }

        [Fact]
        public void When_a_choice_is_made_Then_it_is_written_to_the_file_only_while_saving_is_on()
        {
            string[] original = (string[])Settings.currentBan.Clone();
            Settings.select(Settings.currentBan, "Jinx", "222");
            Assert.False(File.Exists(TestSettingsFile.Path));

            Settings.saveSettings = true;
            Settings.select(Settings.currentBan, "Ahri", "103");
            string saved = File.ReadAllText(TestSettingsFile.Path);
            Settings.currentBan = original;

            Assert.Contains("Ahri", saved);
            Assert.Contains("103", saved);
        }

        private static PickerSource<string> Slow(ManualResetEventSlim finish, bool loaded, ManualResetEventSlim finished = null) => new()
        {
            Name = name => name,
            IsLoaded = () => false,
            Load = status =>
            {
                using (status.Show("Asking League"))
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class ScreensTests : IDisposable
    {
        private readonly GridConsole grid = new(120, 30);
        private readonly RootScreens screens = new();
        private readonly ScreenHost host;
        private readonly UiThread ui;

        public ScreensTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            ResetSettings();
            host = new ScreenHost(screens.Initializing, () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, isOpen => screens.ClientChanged(host, isOpen));
            ui.ProcessQueue(0);
        }

        public void Dispose() => ResetSettings();

        private static void ResetSettings()
        {
            Assert.Equal(TestSettingsFile.Path, Settings.configPath);
            File.Delete(TestSettingsFile.Path);
            Settings.saveSettings = false;
            Settings.preloadData = false;
            Settings.disableUpdateCheck = false;
            Settings.banCrowdFavourite = false;
            Settings.pickStartHoverDelay = 10000;
            Settings.banStartlockDelay = 999999999;
            Settings.currentLanguage = "en";
            Settings.crowdFavouraiteChamp1 = new[] { "Unselected", "0" };
            Settings.currentChampRunes = new[] { "Unselected", "0" };
            Data.champsSorted = Enumerable.Range(1, 30)
                .Select(i => new itemList { name = "Champion" + i, id = i.ToString(), free = true })
                .ToList();
        }

        private string Shown => string.Join('\n', grid.Lines);

        private string SelectedRow => grid.Lines.Single(line => line.Contains("->")).Trim();

        private void Press(ConsoleKey key, int times = 1, char character = '\0')
        {
            for (int i = 0; i < times; i++)
            {
                ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, false, false)));
            }
            ui.ProcessQueue(0);
        }

        private void Open(IScreen screen)
        {
            ui.Post(() => host.Push(screen));
            ui.ProcessQueue(0);
        }

        private void ClientChanges(bool isOpen)
        {
            ui.Post(() => screens.ClientChanged(host, isOpen));
            ui.ProcessQueue(0);
        }

        [Theory]
        [InlineData("en")]
        [InlineData("pt-BR")]
        public void When_a_menu_item_is_selected_Then_its_description_is_translated_and_fits(string language)
        {
            Strings.CurrentLanguage = language;
            foreach (MenuScreen menu in new[] { Menus.Settings(), Menus.Delays(), Menus.Arena(), Menus.Languages() })
            {
                Open(menu);
                for (int i = 0; i < 11; i++)
                {
                    Assert.DoesNotContain("desc_", Shown);
                    Assert.DoesNotContain("~", Shown);
                    Press(ConsoleKey.DownArrow);
                }
            }
        }

        [Fact]
        public void When_the_ban_lock_delay_is_selected_Then_the_description_is_about_the_ban()
        {
            Open(Menus.Delays());
            Press(ConsoleKey.DownArrow, 4);

            Assert.StartsWith("-> Ban lock delay upon phase start", SelectedRow);
            Assert.Contains("lock in your ban, after you are able to", Shown);
            Assert.DoesNotContain("lock in your pick, after", Shown);
        }

        [Fact]
        public void When_a_setting_is_toggled_Then_the_whole_row_is_redrawn()
        {
            Open(Menus.Arena());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.EndsWith(". Yes", SelectedRow);

            Press(ConsoleKey.Enter);
            Assert.EndsWith(". No", SelectedRow);
        }

        [Fact]
        public void When_preloading_is_turned_on_Then_saving_turns_on_and_turning_saving_off_deletes_the_file()
        {
            Open(Menus.Settings());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.True(Settings.saveSettings);
            Assert.Contains("preloadData:True", File.ReadAllText(TestSettingsFile.Path));
            Assert.Equal(2, grid.Lines.Count(line => line.EndsWith(" Yes")));

            Press(ConsoleKey.UpArrow);
            Press(ConsoleKey.Enter);
            Assert.False(Settings.preloadData);
            Assert.False(File.Exists(TestSettingsFile.Path));
            Assert.DoesNotContain(" Yes", Shown);
        }

        [Fact]
        public void When_another_setting_changes_Then_it_is_only_saved_while_saving_is_on()
        {
            Open(Menus.Arena());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.False(File.Exists(TestSettingsFile.Path));

            Settings.saveSettings = true;
            Press(ConsoleKey.Enter);
            Assert.Contains("banCrowdFavourite:False", File.ReadAllText(TestSettingsFile.Path));
        }

        [Fact]
        public void When_typing_in_a_delay_Then_only_digits_and_backspace_are_accepted()
        {
            Open(Menus.Delays());
            Press(ConsoleKey.D5, character: '5');
            Press(ConsoleKey.A, character: 'a');
            Assert.Equal(100005, Settings.pickStartHoverDelay);
            Assert.EndsWith(". 100005", SelectedRow);

            Press(ConsoleKey.Backspace, 7, '\b');
            Assert.Equal(0, Settings.pickStartHoverDelay);
        }

        [Fact]
        public void When_a_language_is_chosen_Then_the_translated_settings_are_shown()
        {
            Open(Menus.Settings());
            Press(ConsoleKey.DownArrow, 10);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal("pt-BR", Settings.currentLanguage);
            Assert.StartsWith("-> Idioma", SelectedRow);
            Assert.EndsWith("Português (Brasil)", SelectedRow);
        }

        [Fact]
        public void When_moving_past_either_end_of_the_menu_Then_the_selection_stops_there()
        {
            ClientChanges(true);
            Press(ConsoleKey.UpArrow);
            Assert.StartsWith("-> Select primary champion", SelectedRow);

            Press(ConsoleKey.DownArrow, 50);
            Assert.EndsWith("-> Info", SelectedRow);
        }

        [Fact]
        public void When_a_crowd_favourite_is_picked_Then_the_same_arena_item_is_selected()
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 15);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow, 2);
            Press(ConsoleKey.Enter);
            Assert.Contains("Search:", Shown);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.StartsWith("-> Crowd favourite 1st", SelectedRow);
            Assert.EndsWith("Champion1", SelectedRow);
            Assert.False(grid.CursorVisible);

            Press(ConsoleKey.Escape);
            Assert.EndsWith("Info", SelectedRow);
        }

        [Fact]
        public void When_keys_are_typed_before_a_picker_is_drawn_Then_they_reach_it()
        {
            ClientChanges(true);
            foreach (var (key, character) in new[] { (ConsoleKey.Enter, '\r'), (ConsoleKey.D3, '3'), (ConsoleKey.D0, '0') })
            {
                ui.Post(() => host.HandleKey(new ConsoleKeyInfo(character, key, false, false, false)));
            }
            ui.ProcessQueue(0);

            Assert.Contains("Search: 30", Shown);
        }

        [Fact]
        public void When_the_client_closes_during_the_exit_prompt_Then_the_prompt_stays_and_the_screen_behind_it_changes()
        {
            Press(ConsoleKey.Escape);
            Assert.Contains("Initializing", Shown);

            ClientChanges(true);
            Press(ConsoleKey.Escape);
            Press(ConsoleKey.RightArrow);
            ClientChanges(false);
            Assert.Contains("Are you sure", Shown);

            Press(ConsoleKey.Enter);
            Assert.Contains("League client cannot be found", Shown);
        }

        [Fact]
        public void When_the_client_closes_and_reopens_Then_the_main_menu_keeps_the_selected_item()
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 4);
            string row = SelectedRow;

            ClientChanges(false);
            ClientChanges(true);

            Assert.Equal(row, SelectedRow);
        }

        [Fact]
        public void When_answering_the_exit_prompt_Then_only_yes_exits()
        {
            int exits = 0;
            Open(new ExitScreen(() => exits++));
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.UpArrow);
            Press(ConsoleKey.Enter);
            Assert.Equal(1, exits);

            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Enter);
            Assert.Equal(1, exits);
            Assert.Contains("Initializing", Shown);
        }

        [Fact]
        public void When_a_value_is_too_long_Then_it_is_cut_to_fit_the_row()
        {
            Settings.currentChampRunes[0] = new string('x', 80);
            ClientChanges(true);

            string row = grid.Lines.Single(line => line.Contains("xxx")).Trim();
            Assert.StartsWith("Rune page .. xxx", row);
            Assert.EndsWith("x~", row);
        }

        [Theory]
        [InlineData("Label", "")]
        [InlineData("Label", "value")]
        [InlineData("Label", "a value that is far too long to fit in the row")]
        public void When_a_row_is_formatted_Then_it_is_exactly_as_wide_as_asked(string label, string value)
        {
            Assert.Equal(44, DottedRow.Format(label, value).Length);
        }
    }
}

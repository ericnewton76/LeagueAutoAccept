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
            Assert.Equal(TestSettingsFile.Path, SettingsFile.FilePath);
            File.Delete(TestSettingsFile.Path);
            Settings.saveSettings = false;
            Settings.Current.PreloadData = false;
            Settings.Current.DisableUpdateCheck = false;
            Settings.Current.BanCrowdFavourite = false;
            Settings.Current.PickHoverDelay = 10000;
            Settings.Current.BanLockDelayStart = 999999999;
            Settings.Current.Language = "en";
            Settings.Current.CrowdFavourites[0] = new Choice();
            Settings.Current.TopPicks = RolePicks.CreateDefault(Role.Top);
            Settings.Current.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            Data.spellsSorted = new List<spellList>();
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
        public void WhenAMenuItemIsSelected_ThenItsDescriptionIsTranslatedAndFits(string language)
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
        public void WhenTheBanLockDelayIsSelected_ThenTheDescriptionIsAboutTheBan()
        {
            Open(Menus.Delays());
            Press(ConsoleKey.DownArrow, 4);

            Assert.StartsWith("-> Ban lock delay upon phase start", SelectedRow);
            Assert.Contains("lock in your ban, after you are able to", Shown);
            Assert.DoesNotContain("lock in your pick, after", Shown);
        }

        [Fact]
        public void WhenASettingIsToggled_ThenTheWholeRowIsRedrawn()
        {
            Open(Menus.Arena());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.EndsWith(". Yes", SelectedRow);

            Press(ConsoleKey.Enter);
            Assert.EndsWith(". No", SelectedRow);
        }

        [Fact]
        public void WhenPreloadingIsTurnedOn_ThenSavingTurnsOnAndTurningSavingOffDeletesTheFile()
        {
            Open(Menus.Settings());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.True(Settings.saveSettings);
            Assert.Contains("\"preloadData\": true", File.ReadAllText(TestSettingsFile.Path));
            Assert.Equal(2, grid.Lines.Count(line => line.EndsWith(" Yes")));

            Press(ConsoleKey.UpArrow);
            Press(ConsoleKey.Enter);
            Assert.False(Settings.Current.PreloadData);
            Assert.False(File.Exists(TestSettingsFile.Path));
            Assert.DoesNotContain(" Yes", Shown);
        }

        [Fact]
        public void WhenAnotherSettingChanges_ThenItIsOnlySavedWhileSavingIsOn()
        {
            Open(Menus.Arena());
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.False(File.Exists(TestSettingsFile.Path));

            Settings.saveSettings = true;
            Press(ConsoleKey.Enter);
            Assert.Contains("\"banCrowdFavourite\": false", File.ReadAllText(TestSettingsFile.Path));
        }

        [Fact]
        public void WhenTypingInADelay_ThenOnlyDigitsAndBackspaceAreAccepted()
        {
            Open(Menus.Delays());
            Press(ConsoleKey.D5, character: '5');
            Press(ConsoleKey.A, character: 'a');
            Assert.Equal(100005, Settings.Current.PickHoverDelay);
            Assert.EndsWith(". 100005", SelectedRow);

            Press(ConsoleKey.Backspace, 7, '\b');
            Assert.Equal(0, Settings.Current.PickHoverDelay);
        }

        [Fact]
        public void WhenALanguageIsChosen_ThenTheTranslatedSettingsAreShown()
        {
            Open(Menus.Settings());
            Press(ConsoleKey.DownArrow, 10);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal("pt-BR", Settings.Current.Language);
            Assert.StartsWith("-> Idioma", SelectedRow);
            Assert.EndsWith("Português (Brasil)", SelectedRow);
        }

        [Fact]
        public void WhenMovingPastEitherEndOfTheMenu_ThenTheSelectionStopsThere()
        {
            ClientChanges(true);
            Press(ConsoleKey.UpArrow);
            Assert.StartsWith("First pick", SelectedRow);

            Press(ConsoleKey.DownArrow, 50);
            Assert.EndsWith("-> Info", SelectedRow);
        }

        [Fact]
        public void WhenAChampionIsPicked_ThenItIsForTheSelectedRoleAndPick()
        {
            ClientChanges(true);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.DownArrow, 3);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal("Champion1", Settings.Current.JunglePicks[1].Champion.Name);
            Assert.False(Settings.Current.JunglePicks[0].Champion.IsSelected);
            Assert.Matches("^Second pick .*-> Champion1", SelectedRow);
        }

        [Fact]
        public void WhenAJunglerChoosesFlashInsteadOfSmite_ThenBothAreShown()
        {
            Data.spellsSorted = new List<spellList> { new() { name = "Flash", id = "4" }, new() { name = "Smite", id = "11" } };
            ClientChanges(true);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.DownArrow, 2);
            Press(ConsoleKey.Enter);
            Assert.Contains("Junglers always have Smite", Shown);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.Escape);

            Assert.Matches("^Summoners .*-> Flash/Smite", SelectedRow);
        }

        [Fact]
        public void WhenMovingSidewaysOnTheButtons_ThenTheSelectionStaysOnThem()
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 50);
            Press(ConsoleKey.LeftArrow, 5);
            Assert.Contains("-> Settings", SelectedRow);

            Press(ConsoleKey.RightArrow, 5);
            Assert.EndsWith("-> Info", SelectedRow);
        }

        [Fact]
        public void WhenACrowdFavouriteIsPicked_ThenTheSameArenaItemIsSelected()
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 14);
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
        public void WhenKeysAreTypedBeforeAPickerIsDrawn_ThenTheyReachIt()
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
        public void WhenTheClientClosesDuringTheExitPrompt_ThenThePromptStaysAndTheScreenBehindItChanges()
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
        public void WhenTheClientClosesAndReopens_ThenTheMainMenuKeepsTheSelectedItem()
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 4);
            string row = SelectedRow;

            ClientChanges(false);
            ClientChanges(true);

            Assert.Equal(row, SelectedRow);
        }

        [Fact]
        public void WhenAnsweringTheExitPrompt_ThenOnlyYesExits()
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
        public void WhenAValueIsTooLong_ThenItIsCutToFitTheRow()
        {
            Settings.Current.TopPicks[0].Runes.Set(new string('x', 80), "1");
            ClientChanges(true);

            string row = grid.Lines.Single(line => line.Contains("xxx")).Trim();
            Assert.Matches(@"^Runes +x+~ ", row);
        }

        [Theory]
        [InlineData("Label", "")]
        [InlineData("Label", "value")]
        [InlineData("Label", "a value that is far too long to fit in the row")]
        public void WhenARowIsFormatted_ThenItIsExactlyAsWideAsAsked(string label, string value)
        {
            Assert.Equal(44, DottedRow.Format(label, value).Length);
        }
    }
}

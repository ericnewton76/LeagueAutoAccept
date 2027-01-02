using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;
using LeagueAutoAccept.GameModes;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class ScreensTests : IDisposable
    {
        private readonly GridConsole grid = new(120, 30);
        private readonly MainLogic mainLogic = new FakeLeagueClient().CreateLogic();
        private readonly RootScreens screens;
        private readonly ScreenHost host;
        private readonly UiThread ui;

        public ScreensTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            ResetSettings();
            mainLogic.ClientOpened();
            screens = new RootScreens(mainLogic);
            host = new ScreenHost(screens.Initializing, () => new Size(120, 30));
            ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => screens.ClientChanged(host));
            ui.ProcessQueue(0);
        }

        public void Dispose()
        {
            SettingsStore.RolesChanged -= ui.Redraw;
            ResetSettings();
        }

        [Theory]
        [InlineData("ChampSelect", "Champ select")]
        [InlineData("SomethingNew", "SomethingNew")]
        public void WhenThePhaseChanges_ThenItIsRedrawnBelowTheAutomation(string phase, string expected)
        {
            ClientChanges(true);
            mainLogic.PhaseChanged += ui.Redraw;
            mainLogic.setPhase(phase);
            ui.ProcessQueue(0);

            int row = Array.FindIndex(grid.Lines, line => line.Contains("Automation (Space)"));
            Assert.Matches(@"^\s+Phase \.+ " + expected + "$", grid.Lines[row + 1]);
        }

        [Fact]
        public void WhenTheNextActionHasATime_ThenItCountsDownBelowTheAutomation()
        {
            string Row() => grid.Lines[Array.FindIndex(grid.Lines, line => line.Contains(Strings.Get("automation"))) + 1];

            var league = new FakeLeagueClient { Phase = "ReadyCheck" };
            MainLogic logic = league.CreateLogic();
            logic.ClientOpened();
            Open(new MainScreen(logic));
            string phaseRow = Row();

            SettingsStore.Current.AcceptDelaySeconds.Value = 10;
            logic.NextActionChanged += ui.Redraw;
            logic.poll();
            ui.ProcessQueue(0);
            string before = Row();
            Assert.NotEqual(phaseRow, before);

            // Without another poll or key
            Thread.Sleep(1100);
            ui.ProcessQueue(0);
            Assert.NotEqual(before, Row());
        }

        [Fact]
        public void WhenTheNextActionIsTooLong_ThenTheChampionIsCutAndNotTheTime()
        {
            var action = new NextAction(NextActionKind.LockBan, 1, new string('x', 30), Environment.TickCount64 + 20500);
            string full = NextActionText.For(action, 200);
            string cut = NextActionText.For(action, full.Length - 10);

            Assert.Equal(full.Length - 10, cut.Length);
            Assert.Equal(full.Replace(new string('x', 30), new string('x', 19) + "~"), cut);
        }

        [Theory]
        [InlineData("", false, "League Auto Accept")]
        [InlineData("None", false, "League Auto Accept: Not in a lobby")]
        [InlineData("ChampSelect", false, "League Auto Accept: Champ select")]
        [InlineData("Matchmaking", true, "League Auto Accept: In queue (Paused)")]
        [InlineData("", true, "League Auto Accept (Paused)")]
        public void WhenThePhaseChangesOrSpaceIsPressed_ThenTheWindowTitleShowsIt(string phase, bool pressesSpace, string expected)
        {
            string title = null;
            var titled = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { }, () => title = MainScreen.WindowTitle(mainLogic.currentPhase, mainLogic.isPaused));
            titled.ProcessQueue(0);
            mainLogic.PhaseChanged += titled.Redraw;
            mainLogic.setPhase(phase);
            titled.ProcessQueue(0);
            if (pressesSpace)
            {
                titled.Post(() => new MainScreen(mainLogic).HandleKey(new ConsoleKeyInfo(' ', ConsoleKey.Spacebar, false, false, false), host));
                titled.ProcessQueue(0);
            }
            Assert.Equal(expected, title);
        }

        [Theory]
        [InlineData(0)] // the bans and picks
        [InlineData(11)] // a row
        [InlineData(50)] // the buttons
        public void WhenSpaceIsPressedInTheMainMenu_ThenTheAppPausesOrResumesAndTheSelectionStays(int moves)
        {
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, moves);
            string selected = SelectedRow;

            Press(ConsoleKey.Spacebar, character: ' ');
            Assert.True(mainLogic.isPaused);
            Assert.Contains(grid.Lines, line => line.Contains("Automation (Space) .") && line.EndsWith(" Paused"));
            Assert.Equal(selected, SelectedRow);

            Press(ConsoleKey.Spacebar, character: ' ');
            Assert.False(mainLogic.isPaused);
            Assert.Contains(grid.Lines, line => line.Contains("Automation (Space) .") && line.EndsWith(" Enabled"));
        }

        [Fact]
        public void WhenPaused_ThenItIsNotSaved()
        {
            SettingsStore.saveSettings = true;
            ClientChanges(true);
            Press(ConsoleKey.Spacebar, character: ' ');
            Assert.True(mainLogic.isPaused);
            Assert.False(File.Exists(TestSettingsFile.Path));
        }

        private static void ResetSettings()
        {
            Assert.Equal(TestSettingsFile.Path, SettingsJsonFile.FilePath);
            File.Delete(TestSettingsFile.Path);
            SettingsStore.saveSettings = false;
            SettingsStore.Current.PreloadData.Value = false;
            SettingsStore.Current.DisableUpdateCheck.Value = false;
            SettingsStore.Current.BanCrowdFavourite.Value = false;
            SettingsStore.Current.AcceptDelaySeconds.Value = 3;
            SettingsStore.Current.PickHoverDelaySeconds.Value = 10;
            SettingsStore.Current.BanHoverDelaySeconds.Value = 10;
            SettingsStore.Current.BanLockDelayStartSeconds.Choose("never");
            SettingsStore.Current.Language = "en";
            SettingsStore.Current.ShowEveryRole.Value = false;
            SettingsStore.Current.PrimaryRole = null;
            SettingsStore.Current.SecondaryRole = null;
            SettingsStore.Current.MiddlePicks = RolePicks.CreateDefault(Role.Middle);
            SettingsStore.Current.JungleBans = RolePicks.CreateBans();
            SettingsStore.Current.TopBans = RolePicks.CreateBans();
            SettingsStore.Current.CrowdFavourites[0] = new Choice();
            SettingsStore.Current.TopPicks = RolePicks.CreateDefault(Role.Top);
            SettingsStore.Current.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            LeagueData.spellsSorted = new List<SummonerSpell>();
            LeagueData.champsSorted = Enumerable.Range(1, 30)
                .Select(i => new LeagueItem { name = "Champion" + i, id = i.ToString(), free = true })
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
            if (isOpen)
            {
                mainLogic.ClientOpened();
                ui.ClientOpened();
            }
            else
            {
                mainLogic.ClientClosed();
                ui.ClientClosed();
            }
            ui.ProcessQueue(0);
        }

        [Fact]
        public void WhenAMenuItemIsSelected_ThenItsDescriptionIsTranslatedAndFits()
        {
            foreach (MenuScreen menu in new MenuScreen[] { new SettingsScreen(SettingsStore.Current), new DelaysScreen(SettingsStore.Current), new ArenaScreen(SettingsStore.Current), new LanguagesScreen() })
            {
                Open(menu);
                for (int i = 0; i < 12; i++)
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
            Open(new DelaysScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow, 5);

            Assert.StartsWith("-> Ban lock delay upon phase start", SelectedRow);
            Assert.Contains("lock in your ban, after you are able to", Shown);
            Assert.DoesNotContain("lock in your pick, after", Shown);
        }

        [Fact]
        public void WhenASettingIsToggled_ThenTheWholeRowIsRedrawn()
        {
            Open(new ArenaScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.EndsWith(". Yes", SelectedRow);

            Press(ConsoleKey.Enter);
            Assert.EndsWith(". No", SelectedRow);
        }

        [Fact]
        public void WhenPreloadingIsTurnedOn_ThenSavingTurnsOnAndTurningSavingOffDeletesTheFile()
        {
            Open(new SettingsScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.True(SettingsStore.saveSettings);
            Assert.Contains("\"preloadData\": true", File.ReadAllText(TestSettingsFile.Path));
            Assert.Equal(2, grid.Lines.Count(line => line.EndsWith(" Yes")));

            Press(ConsoleKey.UpArrow);
            Press(ConsoleKey.Enter);
            Assert.False(SettingsStore.Current.PreloadData.Value);
            Assert.False(File.Exists(TestSettingsFile.Path));
            Assert.DoesNotContain(" Yes", Shown);
        }

        [Fact]
        public void WhenAnotherSettingChanges_ThenItIsOnlySavedWhileSavingIsOn()
        {
            Open(new ArenaScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.False(File.Exists(TestSettingsFile.Path));

            SettingsStore.saveSettings = true;
            Press(ConsoleKey.Enter);
            Assert.Contains("\"banCrowdFavourite\": false", File.ReadAllText(TestSettingsFile.Path));
        }

        [Fact]
        public void WhenTypingInADelay_ThenOnlyDigitsAndBackspaceAreAccepted()
        {
            Open(new DelaysScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow, 4);
            Press(ConsoleKey.D5, character: '5');
            Press(ConsoleKey.A, character: 'a');
            Assert.Equal(105, SettingsStore.Current.BanHoverDelaySeconds.Value);
            Assert.EndsWith(". 105 s", SelectedRow);

            Press(ConsoleKey.Backspace, 7, '\b');
            Assert.Equal(0, SettingsStore.Current.BanHoverDelaySeconds.Value);
        }

        [Fact]
        public void WhenADelayHasSpecialValues_ThenTheirKeysAreShownAndChooseThem()
        {
            Open(new DelaysScreen(SettingsStore.Current));
            string never = Strings.Get("never");
            Assert.DoesNotContain("N " + never, Shown);

            Press(ConsoleKey.DownArrow);
            Assert.Contains("N " + never, Shown);
            Press(ConsoleKey.N, character: 'n');
            Assert.True(SettingsStore.Current.PickHoverDelaySeconds.Is("never"));
            Assert.EndsWith($". ({never})", SelectedRow);

            Press(ConsoleKey.I, character: 'I');
            Assert.True(SettingsStore.Current.PickHoverDelaySeconds.Is("instant"));
        }

        [Fact]
        public void WhenTheAcceptDelayIsTooLong_ThenItIsCappedAtTenSeconds()
        {
            Open(new DelaysScreen(SettingsStore.Current));
            Press(ConsoleKey.D5, character: '5');
            Assert.Equal(10, SettingsStore.Current.AcceptDelaySeconds.Value);
            Assert.EndsWith(". 10 s", SelectedRow);
        }

        [Fact]
        public void WhenAnArrowIsPressedOnADelay_ThenItChangesByOneWithinItsLimits()
        {
            Open(new DelaysScreen(SettingsStore.Current));
            Press(ConsoleKey.RightArrow, 2);
            Assert.Equal(5, SettingsStore.Current.AcceptDelaySeconds.Value);
            Assert.EndsWith(". 5 s", SelectedRow);

            Press(ConsoleKey.LeftArrow);
            Assert.Equal(4, SettingsStore.Current.AcceptDelaySeconds.Value);

            SettingsStore.Current.AcceptDelaySeconds.Value = AppSettings.MaxAcceptDelaySeconds - 1;
            Press(ConsoleKey.RightArrow, 3);
            Assert.Equal(AppSettings.MaxAcceptDelaySeconds, SettingsStore.Current.AcceptDelaySeconds.Value);

            SettingsStore.Current.AcceptDelaySeconds.Value = 1;
            Press(ConsoleKey.LeftArrow, 3);
            Assert.Equal(0, SettingsStore.Current.AcceptDelaySeconds.Value);
        }

        [Fact]
        public void WhenALanguageIsChosen_ThenItIsUsed()
        {
            Strings.AvailableLanguages.Clear();
            Strings.AvailableLanguages.AddRange(new[] { ("en", "English"), ("xx", "Test language") });
            Open(new SettingsScreen(SettingsStore.Current));
            Press(ConsoleKey.DownArrow, 7);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal("xx", SettingsStore.Current.Language);
            Assert.Equal("xx", Strings.CurrentLanguage);
            Assert.EndsWith("Test language", SelectedRow);
        }

        [Fact]
        public void WhenMovingPastEitherEndOfTheMenu_ThenTheSelectionStopsThere()
        {
            ClientChanges(true);
            Press(ConsoleKey.UpArrow);
            Assert.StartsWith("First ban", SelectedRow);

            Press(ConsoleKey.DownArrow, 50);
            Assert.EndsWith("-> Info", SelectedRow);
        }

        [Fact]
        public void WhenAChampionIsPicked_ThenItIsForTheSelectedRoleAndPick()
        {
            ClientChanges(true);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.DownArrow, 5);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);

            Assert.Equal("Champion1", SettingsStore.Current.JunglePicks[1].Champion.Name);
            Assert.False(SettingsStore.Current.JunglePicks[0].Champion.IsSelected);
            Assert.Matches("^Second pick .*-> Champion1", SelectedRow);
        }

        [Fact]
        public void WhenBansArePicked_ThenTheyAreForTheSelectedRoleInOrder()
        {
            ClientChanges(true);
            Press(ConsoleKey.RightArrow);
            for (int i = 1; i <= 2; i++)
            {
                // Past "Unselected" and "None"
                Press(ConsoleKey.Enter);
                Press(ConsoleKey.DownArrow, 1 + i);
                Press(ConsoleKey.Enter);
                Press(ConsoleKey.DownArrow);
            }

            Assert.All(SettingsStore.Current.JungleBans, ban => Assert.True(ban.IsSelected));
            Assert.NotEqual(SettingsStore.Current.JungleBans[0].Id, SettingsStore.Current.JungleBans[1].Id);
            Assert.All(SettingsStore.Current.TopBans, ban => Assert.False(ban.IsSelected));
            int row = Array.FindIndex(grid.Lines, line => line.Contains("First ban"));
            Assert.Contains(SettingsStore.Current.JungleBans[0].Name, grid.Lines[row]);
            Assert.Contains(SettingsStore.Current.JungleBans[1].Name, grid.Lines[row + 1]);
        }

        private string[] ShownRoles => grid.Lines
            .Select(line => line.Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries).Select(part => part.Trim()).ToArray())
            .First(parts => parts.Any(part => part is "Mid"));

        [Fact]
        public void WhenTheRolesAreKnown_ThenOnlyThoseAreShownUnlessFillOrTheSettingIsChosen()
        {
            string[] all = { "Top", "Jungle", "Mid", "Bot", "Support" };
            SettingsStore.RolesChanged += ui.Redraw;
            ClientChanges(true);
            Assert.Equal(all, ShownRoles);

            SettingsStore.selectRoles(Role.Middle, Role.Jungle);
            ui.ProcessQueue(0);
            Assert.Equal(new[] { "Mid", "Jungle" }, ShownRoles);

            SettingsStore.selectRoles(Role.Any, Role.Any);
            ui.ProcessQueue(0);
            Assert.Equal(all, ShownRoles);

            SettingsStore.selectRoles(Role.Middle, Role.Jungle);
            SettingsStore.Current.TopPicks[0].Champion.Set("Champion1", "1");
            ClientChanges(true);
            Assert.Equal(new[] { "Mid", "Jungle" }, ShownRoles);

            // The first row below the bans and picks
            Press(ConsoleKey.DownArrow, 11);
            Assert.Matches(@"^-> Show every role \.+ No$", SelectedRow);
            Press(ConsoleKey.Enter);
            Assert.EndsWith(" Yes", SelectedRow);
            Assert.Equal(all, ShownRoles);
        }

        [Fact]
        public void WhenAChampionIsPickedWithTwoRolesShown_ThenItIsForTheSelectedOne()
        {
            SettingsStore.selectRoles(Role.Middle, Role.Top);
            ClientChanges(true);
            Press(ConsoleKey.DownArrow, 2);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.Enter);
            Assert.Equal("Champion1", SettingsStore.Current.MiddlePicks[0].Champion.Name);

            Press(ConsoleKey.RightArrow, 5);
            Press(ConsoleKey.Enter);
            Press(ConsoleKey.DownArrow, 2);
            Press(ConsoleKey.Enter);
            Assert.True(SettingsStore.Current.TopPicks[0].Champion.IsSelected);
        }

        [Fact]
        public void WhenAJunglerChoosesFlashInsteadOfSmite_ThenBothAreShown()
        {
            LeagueData.spellsSorted = new List<SummonerSpell> { new() { name = "Flash", id = "4" }, new() { name = "Smite", id = "11" } };
            ClientChanges(true);
            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.DownArrow, 4);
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
        public void WhenTheClientClosesDuringTheExitPrompt_ThenThePromptStays()
        {
            Press(ConsoleKey.Escape);
            Assert.Contains("Initializing", Shown);

            ClientChanges(true);
            Press(ConsoleKey.Escape);
            Press(ConsoleKey.RightArrow);
            ClientChanges(false);
            Assert.Contains("Are you sure", Shown);

            Press(ConsoleKey.Enter);
            Assert.IsType<MainScreen>(host.Current);
        }

        [Fact]
        public void WhenTheAppStartsWithoutLeague_ThenTheMainMenuShowsThatItIsClosed()
        {
            ClientChanges(false);
            Assert.IsType<MainScreen>(host.Current);
            Assert.Contains(Strings.Get("phase_league_closed"), Shown);

            ClientChanges(true);
            Assert.DoesNotContain(Strings.Get("phase_league_closed"), Shown);
        }

        [Fact]
        public void WhenTheClientOpensOrCloses_ThenTheOpenScreenStays()
        {
            ClientChanges(false);
            var settings = new SettingsScreen(SettingsStore.Current);
            Open(settings);

            ClientChanges(true);
            Assert.Same(settings, host.Current);
            ClientChanges(false);
            Assert.Same(settings, host.Current);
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
            Open(RootScreens.ExitPrompt(() => exits++));
            Press(ConsoleKey.DownArrow);
            Press(ConsoleKey.UpArrow);
            Press(ConsoleKey.Enter);
            Assert.Equal(1, exits);

            Press(ConsoleKey.RightArrow);
            Press(ConsoleKey.Enter);
            Assert.Equal(1, exits);
            Assert.Contains("Initializing", Shown);
        }

        [Theory]
        [InlineData("en", ConsoleKey.Y, 'y', 1, false)]
        [InlineData("en", ConsoleKey.Y, 'Y', 1, false)]
        [InlineData("en", ConsoleKey.N, 'n', 0, true)]
        [InlineData("en", ConsoleKey.S, 's', 0, false)]
        [InlineData("en", ConsoleKey.F1, '\0', 0, false)]
        [InlineData("pt_BR", ConsoleKey.S, 's', 1, false)]
        [InlineData("pt_BR", ConsoleKey.Y, 'y', 1, false)]
        [InlineData("pt_BR", ConsoleKey.N, 'N', 0, true)]
        public void WhenALetterIsTypedAtTheExitPrompt_ThenItAnswersAtOnce(string language, ConsoleKey key, char character, int expectedExits, bool goesBack)
        {
            Strings.CurrentLanguage = language;
            int exits = 0;
            var prompt = RootScreens.ExitPrompt(() => exits++);
            Open(prompt);
            Assert.Contains(language == "en" ? "-> Yes (Y)" : "-> Sim (S)", SelectedRow);

            Press(key, character: character);
            Assert.Equal((expectedExits, goesBack), (exits, host.Current != prompt));
        }

        [Fact]
        public void WhenAValueIsTooLong_ThenItIsCutToFitTheRow()
        {
            SettingsStore.Current.TopPicks[0].Runes.Set(new string('x', 80), "1");
            ClientChanges(true);

            string row = grid.Lines.Single(line => line.Contains("xxx")).Trim();
            Assert.Matches(@"^Runes +x+~ ", row);
        }

        [Theory]
        [InlineData("", "|Label ............. |")]
        [InlineData("value", "|Label ........ value|")]
        [InlineData("a value that is too long", "|Label .. a value th~|")]
        public void WhenADottedRowIsWritten_ThenItIsExactlyAsWideAsAsked(string value, string expected)
        {
            var row = new TextGrid(new Size(22, 1));
            row.Write(0, 0, "|");
            row.Write(21, 0, "|");
            row.WriteDotted(1, 0, 20, "Label", value, Style.Plain, Style.Plain);

            Assert.Equal(expected, string.Concat(row.Render(null, 22).Select(segment => segment.Text)).TrimEnd('\n'));
        }
    }
}

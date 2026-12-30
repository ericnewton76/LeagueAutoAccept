using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LeagueAutoAccept;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Choosing the rune pages that League recommends, and using them in champ select.</summary>
    [Collection("Static state")]
    public sealed class RecommendedRunesTests : IDisposable
    {
        private const string Mordekaiser = "82";

        private readonly ILeagueClient originalClient = LeagueClients.Current;
        private readonly AppSettings settings = SettingsStore.Current;
        private readonly ChampionPick pick;
        private readonly MainLogic mainLogic;
        private readonly FakeLeagueClient league = new()
        {
            Position = "jungle",
            Spell1 = 4,
            Spell2 = 11,
            RunePages = new[] { FakeLeagueClient.Page(1, new RunePageContent("Mine", 8100, 8300, new[] { 9923 })) }
        };

        public RecommendedRunesTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
            Reset();
            LeagueClients.Current = league;
            mainLogic = league.CreateLogic();
            settings.PickHoverDelaySeconds.Choose("instant");
            pick = settings.JunglePicks[0];
            pick.Champion.Set("Mordekaiser", Mordekaiser);
            league.PickedChampion = int.Parse(Mordekaiser);
            league.IsPickLocked = true;
            league.RecommendedPages["JUNGLE"] = new[]
            {
                Page("a.1", 8400, "kHealing", 8473),
                Page("a.2", 8200, "kDamagePerSecond", 8236),
                Page("a.3", 8200, "kDamagePerSecond", 8210)
            };
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            Reset();
        }

        private void Reset()
        {
            LeagueData.clear();
            settings.PickHoverDelaySeconds.Value = 10;
            settings.PrimaryRole = null;
            settings.SecondaryRole = null;
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
        }

        private static LolPerksRecommendedPagesV1 Page(string id, int secondTree, string attribute, int rune)
        {
            var keystone = new RecommendedPerk(8010, "Conqueror", "Bonus Damage, Sustain");
            return new(id, 8000, secondTree, keystone, new[] { keystone, new RecommendedPerk(rune, "Rune", "") }, attribute);
        }

        private void Choose(int index)
        {
            LeagueItem runes = RecommendedRunes.Load(Mordekaiser, Role.Jungle)[index];
            pick.Runes.Set(runes.name, runes.id);
        }

        private void Poll(int times = 2)
        {
            for (int i = 0; i < times; i++)
            {
                mainLogic.handleChampSelect("CLASSIC");
            }
        }

        private IEnumerable<string> RuneActions => league.Actions.Where(action => action.Split(' ')[0] is "create" or "update" or "runes");

        private void AssertUserPageIsUnchanged()
        {
            Assert.Equal(("Mine", 9923), (league.RunePages[0].Name, league.RunePages[0].SelectedPerkIds.Single()));
        }

        [Fact]
        public void WhenLoaded_ThenTheNamesHaveTheTitleOfLeagueAndAreDifferent()
        {
            Assert.Equal(new[]
            {
                "Conqueror/Resolve: Bonus Damage, Sustain & Healing",
                "Conqueror/Sorcery: Bonus Damage, Sustain & DPS",
                "Conqueror/Sorcery: Bonus Damage, Sustain & DPS (2)"
            }, RecommendedRunes.Load(Mordekaiser, Role.Jungle).Select(page => page.name));
        }

        [Fact]
        public void WhenUsedTwice_ThenOnePageIsCreatedAndThenChanged()
        {
            Choose(1);
            Poll(4);
            Assert.Equal(new[] { "create Auto Accept", "runes 901" }, RuneActions);
            Assert.Equal((8000, 8200), (league.RunePages[1].PrimaryStyleId, league.RunePages[1].SubStyleId));
            Assert.Equal(new[] { 8010, 8236 }, league.RunePages[1].SelectedPerkIds);

            league.Actions.Clear();
            league.ChatRoom = "next";
            Choose(0);
            Poll();
            Assert.Equal(new[] { "update 901", "runes 901" }, RuneActions);
            Assert.Equal(new[] { 8010, 8473 }, league.RunePages[1].SelectedPerkIds);
            AssertUserPageIsUnchanged();
        }

        [Fact]
        public void WhenThereIsNoFreePage_ThenItIsTriedAFewTimesAndTheRunesStay()
        {
            league.Refused.Add("create");
            Choose(0);
            Poll(8);
            Assert.Equal(3, RuneActions.Count());
            Assert.Equal(0, league.RunePage);
            AssertUserPageIsUnchanged();
        }

        [Theory]
        [InlineData("Conqueror/Sorcery: Bonus Damage, Sustain & DPS", 8236)]
        [InlineData("Something else", 8473)]
        public void WhenTheChosenOneIsGone_ThenTheMostSimilarOneIsUsed(string name, int rune)
        {
            pick.Runes.Set(name, "recommended:JUNGLE:old.1");
            Poll();
            Assert.Equal(rune, league.RunePages[1].SelectedPerkIds[1]);
        }

        [Fact]
        public void WhenTheChampionChanges_ThenOnlyRecommendedRunesAreCleared()
        {
            Choose(0);
            SettingsStore.selectChampion(pick, "Mordekaiser", Mordekaiser);
            Assert.True(RecommendedRunes.IsRecommended(pick.Runes));
            SettingsStore.selectChampion(pick, "Briar", "233");
            Assert.False(pick.Runes.IsSelected);

            pick.Runes.Set("Mine", "1");
            SettingsStore.selectChampion(pick, "Mordekaiser", Mordekaiser);
            Assert.Equal("Mine", pick.Runes.Name);
        }

        [Theory]
        [InlineData(70, 20)]
        [InlineData(120, 31)]
        public void WhenThePickerOpens_ThenTheUsersPagesComeFirstAndTheAppsOwnIsHidden(int width, int height)
        {
            league.RunePages = league.RunePages.Append(FakeLeagueClient.Page(2, new RunePageContent("Auto Accept", 8000, 8200, new[] { 8010 }))).ToArray();
            var grid = new GridConsole(width, height);
            var host = new ScreenHost(new FakeScreen("root"), () => new Size(width, height));
            var ui = new UiThread(new SynchronizedAnsiConsole(grid), host, _ => { });

            ui.Post(() => Pickers.Runes(pick, Role.Jungle).Open(host));
            Assert.True(SpinWait.SpinUntil(() =>
            {
                ui.ProcessQueue(0);
                return grid.Lines[0].Contains("Unselected");
            }, 5000));

            Assert.Equal(new[]
            {
                "-> Unselected",
                "   Mine",
                "   Recommended: Conqueror/Resolve: Bonus Damage, Sustain & Healing",
                "   Recommended: Conqueror/Sorcery: Bonus Damage, Sustain & DPS"
            }, grid.Lines.Take(4).Select(line => line.TrimEnd()));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Which champion, runes and spells are used for a role.</summary>
    [Collection("Static state")]
    public sealed class ChampSelectTests : IDisposable
    {
        private const int Briar = 233;
        private const int Viego = 234;
        private const int Ahri = 103;
        private const int Lux = 99;
        private const int Wukong = 62;

        private readonly ILeagueClient originalClient = LeagueClients.Current;
        private readonly FakeLeagueClient league = new() { Spell1 = 4, Spell2 = 14 };
        private readonly AppSettings settings = SettingsStore.Current;
        private readonly MainLogic mainLogic;

        public ChampSelectTests()
        {
            Reset();
            settings.PickHoverDelaySeconds.Choose("instant");
            LeagueData.clear();
            LeagueClients.Current = league;
            mainLogic = league.CreateLogic();

            Choose(settings.JunglePicks[0], Briar, runes: 1, spell1: 11, spell2: 4);
            Choose(settings.JunglePicks[1], Viego, runes: 2, spell1: 14, spell2: 11);
            Choose(settings.MiddlePicks[0], Ahri, runes: 3, spell1: 4, spell2: 14);
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            LeagueData.clear();
            Reset();
        }

        private void Reset()
        {
            settings.PickHoverDelaySeconds.Value = 10;
            settings.PickLockDelayStartSeconds.Choose("never");
            settings.BanHoverDelaySeconds.Value = 2;
            settings.BanLockDelayStartSeconds.Choose("never");
            settings.TopBans = RolePicks.CreateBans();
            settings.JungleBans = RolePicks.CreateBans();
            settings.MiddleBans = RolePicks.CreateBans();
            settings.ShowEveryRole.Value = false;
            settings.PrimaryRole = null;
            settings.SecondaryRole = null;
            settings.TopPicks = RolePicks.CreateDefault(Role.Top);
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            settings.MiddlePicks = RolePicks.CreateDefault(Role.Middle);
        }

        private static void Choose(ChampionPick pick, int champion, int runes, int spell1, int spell2)
        {
            pick.Champion.Set("Champion", champion.ToString());
            pick.Runes.Set("Runes", runes.ToString());
            pick.Spell1.Set("Spell", spell1.ToString());
            pick.Spell2.Set("Spell", spell2.ToString());
        }

        private void Poll(int times = 1, string gameMode = "CLASSIC")
        {
            for (int i = 0; i < times; i++)
            {
                mainLogic.handleChampSelect(gameMode);
            }
        }

        /// <summary>Locks in the champion that is hovered, and lets the app react to that.</summary>
        private void Lock(string gameMode = "CLASSIC")
        {
            league.IsPickLocked = true;
            Poll(2, gameMode);
        }

        private void Ban(int champion)
        {
            league.OtherBans.Add(champion);
            if (league.PickedChampion == champion)
            {
                league.PickedChampion = 0;
            }
        }

        private void AssertHas(int champion, int runes, ulong spell1, ulong spell2)
        {
            Assert.Equal((champion, runes, spell1, spell2), (league.PickedChampion, league.RunePage, league.Spell1, league.Spell2));
        }

        [Fact]
        public void WhenARoleIsAssigned_ThenItsFirstPickIsUsedWithItsRunesAndSpells()
        {
            league.Position = "middle";
            Poll(2);
            Lock();
            AssertHas(Ahri, 3, 4, 14);
        }

        [Fact]
        public void WhenTheFirstPickIsBannedAfterItWasHovered_ThenTheSecondOneAndItsRunesAndSpellsAreUsed()
        {
            league.Position = "jungle";
            Poll(2);
            Ban(Briar);
            Poll(2);
            Lock();
            AssertHas(Viego, 2, 14, 11);
        }

        [Theory]
        [InlineData(true)] // hovered and locked in by the same poll
        [InlineData(false)]
        public void WhenThePlayerDoesNotHaveTheFirstPick_ThenTheSecondOneAndItsRunesAndSpellsAreUsed(bool isPickTurn)
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.Position = "jungle";
            league.Unavailable.Add(Briar);
            league.IsPickTurn = isPickTurn;
            Poll(3);
            Assert.Equal(Viego, league.PickedChampion);

            league.IsPickTurn = true;
            Poll(3);
            Assert.True(league.IsPickLocked);
            AssertHas(Viego, 2, 14, 11);
        }

        [Fact]
        public void WhenThePlayerHasNoneOfThePicks_ThenThePickIsLeftToThePlayer()
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.Position = "jungle";
            league.Unavailable.UnionWith(new[] { Briar, Viego });
            league.IsPickTurn = true;
            Poll(6);
            int actions = league.Actions.Count;
            Poll(3);
            Assert.Equal(actions, league.Actions.Count);
            Assert.False(league.IsPickLocked);

            league.PickedChampion = Lux;
            Poll(2);
            Assert.True(league.IsPickLocked);
            Assert.Equal(Lux, league.PickedChampion);
        }

        [Fact]
        public void WhenLeagueIgnoresTheFirstPickOnce_ThenItIsTriedAgain()
        {
            league.Position = "jungle";
            league.Unavailable.Add(Briar);
            Poll();
            league.Unavailable.Clear();
            Poll(2);
            Assert.Equal(Briar, league.PickedChampion);
        }

        [Fact]
        public void WhenEveryPickIsBanned_ThenThePickIsLeftToThePlayer()
        {
            league.Position = "jungle";
            Ban(Briar);
            Ban(Viego);
            Poll(3);
            AssertHas(0, 0, 4, 14);

            league.PickedChampion = Lux;
            Lock();
            AssertHas(Lux, 0, 4, 11);
        }

        [Fact]
        public void WhenThePlayerSwitchesToAnotherPick_ThenItsRunesAndSpellsAreUsed()
        {
            league.Position = "jungle";
            Poll(2);
            league.PickedChampion = Viego;
            Lock();
            AssertHas(Viego, 2, 14, 11);
        }

        [Fact]
        public void WhenTheRoleIsSwapped_ThenThePicksOfTheNewRoleAreUsed()
        {
            league.Position = "middle";
            Poll(2);
            league.Position = "jungle";
            Poll(2);
            Lock();
            AssertHas(Briar, 1, 11, 4);
        }

        [Theory]
        [InlineData(Viego, 2, 14UL, 11UL)]
        [InlineData(Lux, 1, 11UL, 4UL)] // not one of the picks, so the player takes over
        public void WhenTheChampionIsSwappedAfterEverythingIsSet_ThenOnlyTheRunesAndSpellsOfAPickAreUsed(int champion, int runes, ulong spell1, ulong spell2)
        {
            settings.SecondaryRole = Role.Jungle;
            league.Position = "jungle";
            Poll(2);
            Lock();
            AssertHas(Briar, 1, 11, 4);

            league.PickedChampion = champion;
            Poll(2);
            AssertHas(champion, runes, spell1, spell2);
        }

        [Fact]
        public void WhenThePlayerChangesTheSpellsAfterTheyAreSet_ThenTheyStay()
        {
            league.Position = "middle";
            Poll(2);
            Lock();
            (league.Spell1, league.Spell2) = (14, 32);
            Poll(3);
            AssertHas(Ahri, 3, 14, 32);
        }

        [Fact]
        public void WhenThePickIsNeverCompleted_ThenTheRunesAndSpellsAreSetInTheLastPhase()
        {
            league.Position = "jungle";
            Poll(2);
            AssertHas(Briar, 0, 4, 14);

            league.ChampSelectPhase = "FINALIZATION";
            Poll(2);
            AssertHas(Briar, 1, 11, 4);
        }

        [Fact]
        public void WhenTheRoleIsSwappedAfterLockingIn_ThenTheChampionStaysAndTheJunglerGetsSmite()
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.IsPickTurn = true;
            league.Position = "middle";
            Poll(2);
            Assert.True(league.IsPickLocked);

            league.Position = "jungle";
            Poll(2);
            AssertHas(Ahri, 3, 4, 11);
        }

        [Fact]
        public void WhenOnlyOtherSpellsAreChosen_ThenAJunglerStillGetsSmite()
        {
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            Choose(settings.JunglePicks[0], 0, runes: 5, spell1: 14, spell2: 4);
            league.Position = "jungle";
            league.PickedChampion = Lux;
            Lock();
            AssertHas(Lux, 5, 11, 4);
        }

        [Theory]
        [InlineData("CLASSIC", 74, 714, 4UL, 14UL)]
        [InlineData("JADE", 4, 14, 74UL, 714UL)]
        [InlineData("JADE", 74, 714, 74UL, 714UL)]
        [InlineData("ARAM", 14, 74, 14UL, 4UL)]
        public void WhenASpellHasAnotherIdInTheGameMode_ThenThatOneIsUsed(string gameMode, int saved1, int saved2, ulong spell1, ulong spell2)
        {
            Choose(settings.MiddlePicks[0], Ahri, runes: 3, saved1, saved2);
            league.Position = "middle";
            league.PickedChampion = Ahri;
            league.HasActions = gameMode != "ARAM";
            (league.Spell1, league.Spell2) = (0, 0);
            Lock(gameMode);
            AssertHas(Ahri, 3, spell1, spell2);
        }

        [Fact]
        public void WhenAJunglerHasTheSpellsOfAnotherMode_ThenSmiteIsTheOneOfThatModeAndFlashIsKept()
        {
            Choose(settings.JunglePicks[0], Briar, runes: 1, spell1: 0, spell2: 11);
            league.Position = "jungle";
            (league.Spell1, league.Spell2) = (714, 74);
            Poll(2, "JADE");
            Lock("JADE");
            AssertHas(Briar, 1, 74, 711);
        }

        [Fact]
        public void WhenTheSavedIdIsNotKnown_ThenTheSpellIsFoundByName()
        {
            settings.MiddlePicks[0].Spell1.Set("Smite", "9999");
            league.Position = "middle";
            Poll(2);
            Lock();
            AssertHas(Ahri, 3, 11, 14);
        }

        [Fact]
        public void WhenTheModeHasNoRoles_ThenThePicksOfTheFirstQueuedRoleAreUsed()
        {
            settings.PrimaryRole = Role.Top;
            Choose(settings.TopPicks[0], Lux, runes: 6, spell1: 14, spell2: 4);
            league.Position = "";
            Poll(2);
            Lock();
            AssertHas(Lux, 6, 14, 4);
        }

        [Fact]
        public void WhenTheModeHasNoPicking_ThenOnlyTheSpellsAreUsed()
        {
            settings.PrimaryRole = Role.Top;
            Choose(settings.TopPicks[0], Lux, runes: 6, spell1: 14, spell2: 4);
            league.Position = "";
            league.HasActions = false;
            league.PickedChampion = 0;
            Poll(2, "ARAM");
            AssertHas(0, 0, 14, 4);
        }

        [Theory]
        [InlineData("MIDDLE", "TOP")] // autofilled
        [InlineData("MIDDLE", "JUNGLE")]
        [InlineData("FILL", "UNSELECTED")]
        public void WhenARoleIsAssigned_ThenItsPicksAreUsedAlsoIfItWasNotQueuedFor(string primary, string secondary)
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.IsPickTurn = true;
            league.PrimaryRole = primary;
            league.SecondaryRole = secondary;
            league.Position = "jungle";
            Poll(3);
            AssertHas(Briar, 1, 11, 4);
        }

        [Theory]
        [InlineData("jungle", "MIDDLE", "TOP")]
        [InlineData("", "FILL", "UNSELECTED")] // a mode without roles
        public void WhenNothingIsChosenForTheRole_ThenThePlayerTakesOver(string position, string primary, string secondary)
        {
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.IsPickTurn = true;
            league.PrimaryRole = primary;
            league.SecondaryRole = secondary;
            league.Position = position;
            Poll(3);
            Assert.Empty(league.Actions);
            Assert.Equal((4UL, 14UL), (league.Spell1, league.Spell2));
        }

        [Fact]
        public void WhenTheRoleIsSwappedToOneThatWasNotQueuedFor_ThenThePlayerTakesOverUntilItIsSwappedBack()
        {
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            league.PrimaryRole = "MIDDLE";
            league.SecondaryRole = "TOP";
            league.Position = "middle";
            Poll(2);
            Assert.Equal(Ahri, league.PickedChampion);

            league.Actions.Clear();
            league.Position = "jungle";
            Poll(3);
            Assert.Empty(league.Actions);

            league.PickedChampion = 0;
            league.Position = "middle";
            Poll(2);
            Lock();
            AssertHas(Ahri, 3, 4, 14);
        }

        private void ChooseBans()
        {
            settings.BanHoverDelaySeconds.Value = 0;
            settings.JungleBans[0].Set("Viego", Viego.ToString());
            settings.JungleBans[1].Set("Wukong", Wukong.ToString());
            settings.MiddleBans[0].Set("Lux", Lux.ToString());
            league.IsBanTurn = true;
        }

        [Theory]
        [InlineData("jungle", 0, 0, Viego)]
        [InlineData("jungle", Viego, 0, Wukong)] // banned already
        [InlineData("jungle", 0, Viego, Wukong)] // a teammate wants it
        [InlineData("jungle", Viego, Wukong, 0)]
        [InlineData("middle", 0, 0, Lux)]
        public void WhenItIsMyTurnToBan_ThenTheFirstUsableBanOfTheRoleIsUsed(string position, int banned, int teammate, int expected)
        {
            ChooseBans();
            league.OtherBans.Add(banned);
            league.TeammateChampion = teammate;
            league.TimeLeft = 5000;
            league.Position = position;
            Poll(2);
            Assert.Equal(expected, league.BannedChampion);
        }

        /// <summary>A teammate shows the first ban, 10 of the 30 seconds into the phase.</summary>
        private void StartWaiting()
        {
            ChooseBans();
            settings.BanLockDelayStartSeconds.Choose("instant");
            league.TeammateChampion = Viego;
            league.Position = "jungle";
            Poll(2);
            Assert.Empty(BanActions);
        }

        private IEnumerable<string> BanActions => league.Actions.Where(action =>
            action.StartsWith($"hover {FakeLeagueClient.BanAction} ") || action.StartsWith($"lock {FakeLeagueClient.BanAction} "));

        [Theory]
        [InlineData(30000, 9000)]
        [InlineData(15000, 900)] // a phase that is shorter than the wait
        public void WhenATeammateWantsTheFirstBan_ThenTheSecondOneIsOnlyUsedAfterTheWait(int totalTime, int timeLeft)
        {
            StartWaiting();
            league.TotalTime = totalTime;
            league.TimeLeft = timeLeft;
            Poll();
            Assert.Equal((Wukong, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenTheTeammateMovesOffTheFirstBanDuringTheWait_ThenItIsUsed()
        {
            StartWaiting();
            league.TeammateChampion = Lux;
            Poll();
            Assert.Equal((Viego, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Theory]
        [InlineData(Viego)] // the one that the teammate wants
        [InlineData(Ahri)]
        public void WhenThePlayerHoversABanDuringTheWait_ThenItIsLockedInAfterTheWait(int champion)
        {
            StartWaiting();
            league.BannedChampion = champion;
            Poll(2);
            Assert.Empty(BanActions);

            league.TimeLeft = 9000;
            Poll();
            Assert.Equal((champion, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenATeammateWantsTheBanThatTheAppHovered_ThenItWaitsAndUsesTheNextOne()
        {
            ChooseBans();
            league.Position = "jungle";
            Poll(2);
            league.TeammateChampion = Viego;
            settings.BanLockDelayStartSeconds.Choose("instant");
            Poll(2);
            Assert.Equal((Viego, false), (league.BannedChampion, league.IsBanLocked));

            league.TimeLeft = 9000;
            Poll();
            Assert.Equal((Wukong, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenTheHoveredBanIsBannedByAnotherPlayer_ThenTheNextOneIsUsed()
        {
            ChooseBans();
            league.Position = "jungle";
            Poll(2);
            Assert.Equal(Viego, league.BannedChampion);

            league.OtherBans.Add(Viego);
            league.TimeLeft = 900;
            Poll();
            Assert.Equal((Wukong, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenNoBanIsLeft_ThenTheHoveredOneThatATeammateWantsIsNotLockedIn()
        {
            ChooseBans();
            settings.JungleBans[1].Set(Choice.NoName, Choice.NoId);
            league.Position = "jungle";
            Poll();
            Assert.Equal(Viego, league.BannedChampion);

            league.TeammateChampion = Viego;
            league.TimeLeft = 900;
            Poll(2);
            Assert.False(league.IsBanLocked);

            league.BannedChampion = Ahri;
            Poll();
            Assert.Equal((Ahri, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenAnotherPlayerBansNoOne_ThenBanningNoOneIsStillPossible()
        {
            ChooseBans();
            settings.JungleBans[0].Set("None", "-1");
            settings.BanLockDelayStartSeconds.Choose("instant");
            league.OtherBans.Add(-1);
            league.Position = "jungle";
            Poll();
            Assert.Equal((-1, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenThePlayerHoversAnotherBan_ThenItStays()
        {
            ChooseBans();
            league.Position = "jungle";
            Poll();
            league.BannedChampion = Ahri;
            league.OtherBans.Add(Viego);
            Poll(2);
            Assert.Equal(Ahri, league.BannedChampion);
        }

        [Fact]
        public void WhenNothingIsChosenForARoleThatWasNotQueuedFor_ThenThePlayerAlsoBans()
        {
            ChooseBans();
            league.PrimaryRole = "MIDDLE";
            league.SecondaryRole = "JUNGLE";
            league.Position = "top";
            Poll(2);
            league.TimeLeft = 900;
            Poll(2);
            Assert.Empty(league.Actions);

            league.TimeLeft = 20000;
            league.Position = "jungle";
            Poll();
            league.TimeLeft = 900;
            Poll();
            Assert.Equal((Viego, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Fact]
        public void WhenAPickAndBanAreOnlyChosenDuringChampSelect_ThenTheyAreStillUsed()
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            settings.BanLockDelayStartSeconds.Choose("instant");
            settings.BanHoverDelaySeconds.Value = 0;
            settings.MiddlePicks = RolePicks.CreateDefault(Role.Middle);
            league.Position = "middle";
            league.IsBanTurn = true;
            league.IsPickTurn = true;
            Poll(3);
            Assert.Empty(league.Actions);

            Choose(settings.MiddlePicks[0], Ahri, runes: 3, spell1: 4, spell2: 14);
            settings.MiddleBans[0].Set("Lux", Lux.ToString());
            Poll(2);
            Assert.Equal((Ahri, true), (league.PickedChampion, league.IsPickLocked));
            Assert.Equal((Lux, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Theory]
        [InlineData(11, 4, false)] // the chosen spells are there already, until the rune page replaces them
        [InlineData(4, 14, false)]
        [InlineData(4, 14, true)]
        public void WhenTheRunePageReplacesTheSpells_ThenTheChosenOnesAreSetAfterIt(ulong spell1, ulong spell2, bool isRefusedAtFirst)
        {
            league.Position = "jungle";
            (league.Spell1, league.Spell2) = (spell1, spell2);
            league.RunePageSpells = (11, 14);
            if (isRefusedAtFirst)
            {
                league.Refused.Add("runes");
            }
            Poll(2);
            league.IsPickLocked = true;
            Poll();
            league.Refused.Clear();
            Poll(2);
            AssertHas(Briar, 1, 11, 4);
        }

        [Fact]
        public void WhenTheSpellsAreSet_ThenNoRequestAsksForTheSameSpellTwice()
        {
            league.Position = "jungle";
            league.Spell1 = 4;
            league.Spell2 = 11;
            Poll();
            Lock();
            Poll();

            AssertHas(Briar, 1, 11, 4);
            Assert.Single(league.Actions, action => action.StartsWith("spells"));
        }
    }
}

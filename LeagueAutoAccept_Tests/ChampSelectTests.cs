using System;
using System.Threading;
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
        private readonly SettingsData settings = Settings.Current;

        public ChampSelectTests()
        {
            Reset();
            settings.InstantHover = true;
            Data.clear();
            LeagueClients.Current = league;
            MainLogic.sleep = _ => { };

            Choose(settings.JunglePicks[0], Briar, runes: 1, spell1: 11, spell2: 4);
            Choose(settings.JunglePicks[1], Viego, runes: 2, spell1: 14, spell2: 11);
            Choose(settings.MiddlePicks[0], Ahri, runes: 3, spell1: 4, spell2: 14);
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            MainLogic.sleep = Thread.Sleep;
            Data.clear();
            Reset();
        }

        private void Reset()
        {
            settings.InstantHover = false;
            settings.InstaLock = false;
            settings.BanHoverDelay = 1500;
            settings.InstaBan = false;
            settings.TopBans = RolePicks.CreateBans();
            settings.JungleBans = RolePicks.CreateBans();
            settings.AnyRoleBans = RolePicks.CreateBans();
            settings.ShowEveryRole = false;
            settings.PrimaryRole = null;
            settings.SecondaryRole = null;
            settings.TopPicks = RolePicks.CreateDefault(Role.Top);
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            settings.MiddlePicks = RolePicks.CreateDefault(Role.Middle);
            settings.AnyRolePicks = RolePicks.CreateDefault(Role.Any);
        }

        private static void Choose(ChampionPick pick, int champion, int runes, int spell1, int spell2)
        {
            pick.Champion.Set("Champion", champion.ToString());
            pick.Runes.Set("Runes", runes.ToString());
            pick.Spell1.Set("Spell", spell1.ToString());
            pick.Spell2.Set("Spell", spell2.ToString());
        }

        private static void Poll(int times = 1, string gameMode = "CLASSIC")
        {
            for (int i = 0; i < times; i++)
            {
                MainLogic.handleChampSelect(gameMode);
            }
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
            AssertHas(Ahri, 3, 4, 14);
        }

        [Fact]
        public void WhenTheFirstPickIsBannedAfterItWasHovered_ThenTheSecondOneAndItsRunesAndSpellsAreUsed()
        {
            league.Position = "jungle";
            Poll(2);
            AssertHas(Briar, 1, 11, 4);

            Ban(Briar);
            Poll(2);
            AssertHas(Viego, 2, 14, 11);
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
            Poll(2);
            AssertHas(Lux, 0, 4, 11);
        }

        [Fact]
        public void WhenThePlayerSwitchesToAnotherPick_ThenItsRunesAndSpellsAreUsed()
        {
            league.Position = "jungle";
            Poll(2);
            league.PickedChampion = Viego;
            Poll(2);
            AssertHas(Viego, 2, 14, 11);
        }

        [Fact]
        public void WhenTheRoleIsSwapped_ThenThePicksOfTheNewRoleAreUsed()
        {
            league.Position = "middle";
            Poll(2);
            league.Position = "jungle";
            Poll(2);
            AssertHas(Briar, 1, 11, 4);
        }

        [Fact]
        public void WhenTheRoleIsSwappedAfterLockingIn_ThenTheChampionStaysAndTheJunglerGetsSmite()
        {
            settings.InstaLock = true;
            league.IsPickTurn = true;
            league.Position = "middle";
            Poll(2);
            Assert.True(league.IsPickLocked);

            league.Position = "jungle";
            Poll(2);
            AssertHas(Ahri, 3, 4, 11);
        }

        [Fact]
        public void WhenOnlyTheSpellsForAnyRoleAreChosen_ThenAJunglerStillGetsSmite()
        {
            settings.JunglePicks = RolePicks.CreateDefault(Role.Jungle);
            Choose(settings.AnyRolePicks[0], 0, runes: 5, spell1: 14, spell2: 4);
            league.Position = "jungle";
            Poll(2);
            AssertHas(0, 5, 11, 4);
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
            (league.Spell1, league.Spell2) = (0, 0);
            Poll(2, gameMode);
            AssertHas(Ahri, 3, spell1, spell2);
        }

        [Fact]
        public void WhenAJunglerHasTheSpellsOfAnotherMode_ThenSmiteIsTheOneOfThatModeAndFlashIsKept()
        {
            Choose(settings.JunglePicks[0], Briar, runes: 1, spell1: 0, spell2: 11);
            league.Position = "jungle";
            (league.Spell1, league.Spell2) = (714, 74);
            Poll(2, "JADE");
            AssertHas(Briar, 1, 74, 711);
        }

        [Fact]
        public void WhenTheSavedIdIsNotKnown_ThenTheSpellIsFoundByName()
        {
            settings.MiddlePicks[0].Spell1.Set("Smite", "9999");
            league.Position = "middle";
            Poll(2);
            AssertHas(Ahri, 3, 11, 14);
        }

        [Fact]
        public void WhenTheModeHasNoRoles_ThenThePicksForAnyRoleAreUsed()
        {
            Choose(settings.AnyRolePicks[0], Lux, runes: 6, spell1: 14, spell2: 4);
            league.Position = "";
            Poll(2);
            AssertHas(Lux, 6, 14, 4);
        }

        [Fact]
        public void WhenTheModeHasNoPicking_ThenOnlyTheSpellsAreUsed()
        {
            Choose(settings.AnyRolePicks[0], Lux, runes: 6, spell1: 14, spell2: 4);
            league.Position = "";
            league.HasActions = false;
            league.PickedChampion = 0;
            Poll(2, "ARAM");
            AssertHas(0, 0, 14, 4);
        }

        [Theory]
        [InlineData("MIDDLE", "TOP", false, false)]
        [InlineData("MIDDLE", "TOP", true, true)]
        [InlineData("MIDDLE", "JUNGLE", false, true)]
        [InlineData("FILL", "UNSELECTED", false, true)]
        public void WhenTheAssignedRoleWasNotQueuedFor_ThenThePlayerTakesOver(string primary, string secondary, bool showsEveryRole, bool isUsed)
        {
            settings.ShowEveryRole = showsEveryRole;
            settings.InstaLock = true;
            league.IsPickTurn = true;
            league.PrimaryRole = primary;
            league.SecondaryRole = secondary;
            league.Position = "jungle";
            Poll(3);
            if (isUsed)
            {
                AssertHas(Briar, 1, 11, 4);
                return;
            }
            Assert.Empty(league.Actions);

            // Not even when they hover one of the picks
            league.PickedChampion = Briar;
            Poll(3);
            Assert.Empty(league.Actions);
        }

        [Fact]
        public void WhenTheRoleIsSwappedToOneThatWasNotQueuedFor_ThenThePlayerTakesOverUntilItIsSwappedBack()
        {
            league.PrimaryRole = "MIDDLE";
            league.SecondaryRole = "TOP";
            league.Position = "middle";
            Poll(2);
            AssertHas(Ahri, 3, 4, 14);

            league.Actions.Clear();
            league.Position = "jungle";
            Poll(3);
            Assert.Empty(league.Actions);

            league.PickedChampion = 0;
            league.Position = "middle";
            Poll(2);
            AssertHas(Ahri, 3, 4, 14);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)] // these aren't shown, so they must not be used
        public void WhenThereArePicksForAnyRole_ThenTheyAreUsedInARoleThatWasNotQueuedFor(bool hasPicksForThatRole)
        {
            if (hasPicksForThatRole)
            {
                Choose(settings.TopPicks[0], Ahri, runes: 3, spell1: 4, spell2: 14);
            }
            Choose(settings.AnyRolePicks[0], Lux, runes: 6, spell1: 14, spell2: 4);
            league.PrimaryRole = "MIDDLE";
            league.SecondaryRole = "JUNGLE";
            league.Position = "top";
            Poll(2);
            AssertHas(Lux, 6, 14, 4);
        }

        private void ChooseBans()
        {
            settings.BanHoverDelay = -1;
            settings.JungleBans[0].Set("Viego", Viego.ToString());
            settings.JungleBans[1].Set("Wukong", Wukong.ToString());
            settings.AnyRoleBans[0].Set("Lux", Lux.ToString());
            league.IsBanTurn = true;
        }

        [Theory]
        [InlineData("jungle", 0, 0, Viego)]
        [InlineData("jungle", Viego, 0, Wukong)] // banned already
        [InlineData("jungle", 0, Viego, Wukong)] // a teammate wants it
        [InlineData("jungle", Viego, Wukong, 0)]
        [InlineData("middle", 0, 0, Lux)]        // nothing chosen for the role
        public void WhenItIsMyTurnToBan_ThenTheFirstUsableBanOfTheRoleIsUsed(string position, int banned, int teammate, int expected)
        {
            ChooseBans();
            league.OtherBans.Add(banned);
            league.TeammateChampion = teammate;
            league.Position = position;
            Poll(2);
            Assert.Equal(expected, league.BannedChampion);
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
            settings.InstaBan = true;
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
        public void WhenTheAssignedRoleWasNotQueuedFor_ThenThePlayerAlsoBans()
        {
            ChooseBans();
            settings.AnyRoleBans[0].Set(Choice.NoName, Choice.NoId);
            settings.TopBans[0].Set("Ahri", Ahri.ToString());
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
        public void WhenTheSpellsAreSet_ThenNoRequestAsksForTheSameSpellTwice()
        {
            league.Position = "jungle";
            league.Spell1 = 4;
            league.Spell2 = 11;
            Poll(3);

            AssertHas(Briar, 1, 11, 4);
            Assert.Single(league.Actions, action => action.StartsWith("spells"));
        }
    }
}

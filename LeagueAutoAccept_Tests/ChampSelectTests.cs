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

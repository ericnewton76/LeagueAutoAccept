using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class RolePicksTests
    {
        private const int Flash = 4;
        private const int Smite = 11;
        private const int Teleport = 12;
        private const int Ignite = 14;

        [Theory]
        [InlineData("top", "Top")]
        [InlineData("JUNGLE", "Jungle")]
        [InlineData("middle", "Middle")]
        [InlineData("bottom", "Bottom")]
        [InlineData("utility", "Support")]
        [InlineData("", "Any")]
        [InlineData(null, "Any")]
        public void WhenLeagueAssignsAPosition_ThenItsRoleIsKnown(string position, string expected)
        {
            Assert.Equal(expected, RolePicks.ParseRole(position).ToString());
        }

        [Fact]
        public void WhenARoleIsNotQueuedFor_ThenItsPicksAreOnlyUsedIfThereAreAny()
        {
            var settings = new AppSettings { PrimaryRole = Role.Middle, SecondaryRole = Role.Top };
            Assert.Empty(RolePicks.For(settings, Role.Jungle));
            Assert.Same(settings.MiddlePicks, RolePicks.For(settings, Role.Middle));

            settings.JunglePicks[1].Champion.Set("Briar", "233");
            Assert.Same(settings.JunglePicks, RolePicks.For(settings, Role.Jungle));
            Assert.Equal(new[] { Role.Middle, Role.Top }, RolePicks.RolesToShow(settings));
        }

        [Fact]
        public void WhenThereIsNoRole_ThenTheFirstQueuedOneIsUsedUnlessItIsFill()
        {
            var settings = new AppSettings();
            Assert.Empty(RolePicks.For(settings, Role.Any));

            settings.PrimaryRole = Role.Any;
            Assert.Empty(RolePicks.BansFor(settings, Role.Any));

            settings.PrimaryRole = Role.Bottom;
            Assert.Same(settings.BottomPicks, RolePicks.For(settings, Role.Any));
            Assert.Same(settings.BottomBans, RolePicks.BansFor(settings, Role.Any));
        }

        [Theory]
        [InlineData(Flash, Ignite, Teleport, Flash, false, Flash, Ignite)]
        [InlineData(0, 0, Flash, Ignite, false, Flash, Ignite)]       // nothing chosen
        [InlineData(Flash, 0, Ignite, Flash, false, Flash, Ignite)]   // Flash moves to the other slot
        [InlineData(0, Flash, Flash, Ignite, false, Ignite, Flash)]
        [InlineData(Flash, Flash, Ignite, Teleport, false, Flash, Teleport)]
        [InlineData(Ignite, 0, 0, 0, false, Ignite, 0)]               // the current spells aren't known
        [InlineData(Smite, Flash, Flash, Smite, true, Smite, Flash)]
        [InlineData(Flash, Ignite, Flash, Ignite, true, Flash, Smite)] // Flash stays
        [InlineData(Ignite, Flash, Flash, Ignite, true, Smite, Flash)]
        [InlineData(Ignite, 0, Flash, Teleport, true, Ignite, Smite)]  // the free slot
        [InlineData(Smite, 0, Flash, Ignite, true, Smite, Flash)]      // only Smite is chosen
        [InlineData(0, Smite, Ignite, Flash, true, Flash, Smite)]
        [InlineData(0, 0, Smite, Flash, true, Smite, Flash)]
        [InlineData(0, 0, Flash, Ignite, true, Flash, Smite)]
        public void WhenSpellsAreWorkedOut_ThenTheyDifferAndJunglersHaveSmite(int wanted1, int wanted2, int current1, int current2, bool needsSmite, int spell1, int spell2)
        {
            Assert.Equal((spell1, spell2), SummonerSpells.Resolve(wanted1, wanted2, current1, current2, needsSmite));
        }

        [Fact]
        public void WhenAJunglerReplacesSmite_ThenItMovesToTheOtherSlot()
        {
            ChampionPick pick = RolePicks.CreateDefault(Role.Jungle)[0];
            Assert.Equal("Smite", pick.Spell1.Name);

            SummonerSpells.Select(pick.Spell2, pick.Spell1, "Ignite", "14", needsSmite: true);
            Assert.Equal(("Smite", "Ignite"), (pick.Spell1.Name, pick.Spell2.Name));

            SummonerSpells.Select(pick.Spell1, pick.Spell2, "Flash", "4", needsSmite: true);
            Assert.Equal(("Flash", "Smite"), (pick.Spell1.Name, pick.Spell2.Name));

            SummonerSpells.Select(pick.Spell2, pick.Spell1, "Unselected", "0", needsSmite: true);
            Assert.Equal(("Smite", "Unselected"), (pick.Spell1.Name, pick.Spell2.Name));
        }

        [Fact]
        public void WhenTheSpellOfTheOtherSlotIsChosen_ThenTheTwoAreSwapped()
        {
            var pick = new ChampionPick();
            SummonerSpells.Select(pick.Spell1, pick.Spell2, "Flash", "4", needsSmite: false);
            SummonerSpells.Select(pick.Spell2, pick.Spell1, "Ignite", "14", needsSmite: false);
            SummonerSpells.Select(pick.Spell2, pick.Spell1, "Flash", "4", needsSmite: false);

            Assert.Equal(("Ignite", "Flash"), (pick.Spell1.Name, pick.Spell2.Name));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SpellAvailableTests : IDisposable
    {
        public SpellAvailableTests()
        {
            LeagueData.spellsSorted = new List<SummonerSpell>
            {
                new() { name = "Flash", id = "4", gameModes = { "CLASSIC", "ARAM" } },
                new() { name = "Smite", id = "711", gameModes = { "JADE" } },
                new() { name = "Flash", id = "74", gameModes = { "JADE" } },
                new() { name = "Smite", id = "11", gameModes = { "CLASSIC" } },
                new() { name = "Mark", id = "39", gameModes = { "SNOWURF" } },
                new() { name = "Mark", id = "32", gameModes = { "ARAM" } }
            };
        }

        public void Dispose() => LeagueData.spellsSorted = new List<SummonerSpell>();

        [Theory]
        [InlineData(4, "CLASSIC", 4)]
        [InlineData(4, "ARAM", 4)]
        [InlineData(4, "JADE", 74)]
        [InlineData(74, "CLASSIC", 4)]
        [InlineData(74, "JADE", 74)]
        [InlineData(11, "ARAM", 0)] // not in this mode
        [InlineData(1, "CLASSIC", 0)] // starts like Smite's id
        [InlineData(99, "CLASSIC", 0)] // no such spell
        [InlineData(0, "CLASSIC", 0)]
        public void WhenLookingUpASpell_ThenTheOneOfTheGameModeIsFound(int id, string gameMode, int expected)
        {
            Assert.Equal(expected, LeagueData.spellIdForMode(id, null, gameMode));
        }

        [Fact]
        public void WhenListingTheSpells_ThenEachNameIsThereOnceWithTheIdOfNormalGames()
        {
            Assert.Equal(new[] { "4", "11", "32" }, LeagueData.uniqueSpells().Select(spell => spell.id));
        }

        [Fact]
        public void WhenTheOtherSlotHasTheSameSpellOfAnotherMode_ThenTheyAreSwapped()
        {
            var slot = new Choice { Name = "Ignite", Id = "14" };
            var otherSlot = new Choice { Name = "Flash", Id = "74" };
            SummonerSpells.Select(slot, otherSlot, "Flash", "4", needsSmite: false);
            Assert.Equal(("Flash", "4", "Ignite", "14"), (slot.Name, slot.Id, otherSlot.Name, otherSlot.Id));
        }
    }
}

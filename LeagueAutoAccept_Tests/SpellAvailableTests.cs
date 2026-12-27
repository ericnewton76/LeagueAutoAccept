using System;
using System.Collections.Generic;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SpellAvailableTests : IDisposable
    {
        public SpellAvailableTests()
        {
            Data.spellsSorted = new List<spellList>
            {
                new() { name = "Flash", id = "4", gameModes = { "CLASSIC", "ARAM" } },
                new() { name = "Smite", id = "11", gameModes = { "CLASSIC" } }
            };
        }

        public void Dispose() => Data.spellsSorted = new List<spellList>();

        [Theory]
        [InlineData("4", "CLASSIC", true)]
        [InlineData("4", "ARAM", true)]
        [InlineData("11", "CLASSIC", true)]
        [InlineData("11", "ARAM", false)] // not in this mode
        [InlineData("1", "CLASSIC", false)] // starts like Smite's id
        [InlineData("99", "CLASSIC", false)] // no such spell
        public void WhenCheckingASpell_ThenOnlySpellsOfTheGameModeAreAvailable(string spellId, string gameMode, bool expected)
        {
            Assert.Equal(expected, MainLogic.isSpellAvailable(spellId, gameMode));
        }
    }
}

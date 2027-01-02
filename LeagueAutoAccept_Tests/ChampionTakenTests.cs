using LeagueAutoAccept.GameModes;
using LeagueAutoAccept.LCU.Types;
using System.Text.Json;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class ChampionTakenTests
    {
        private static LolChampSelectSessionV1 Session(string type, bool completed, int actorCellId, bool allowDuplicatePicks = false)
        {
            string json = $$"""
                {
                  "localPlayerCellId": 2,
                  "allowDuplicatePicks": {{(allowDuplicatePicks ? "true" : "false")}},
                  "actions": [
                    [{ "type": "ten_bans_reveal", "championId": 0, "completed": true, "actorCellId": -1 }],
                    [{ "type": "{{type}}", "championId": 233, "completed": {{(completed ? "true" : "false")}}, "actorCellId": {{actorCellId}} }]
                  ]
                }
                """;
            return JsonSerializer.Deserialize<LolChampSelectSessionV1>(json);
        }

        [Theory]
        [InlineData("ban", true, 7, false, true)]    // banned
        [InlineData("ban", true, 7, true, true)]     // banned, in a mode with duplicate picks
        [InlineData("ban", false, 7, false, false)]  // only hovered as a ban
        [InlineData("pick", true, 7, false, true)]   // locked in by someone else
        [InlineData("pick", true, 7, true, false)]   // same, but duplicates are allowed
        [InlineData("pick", false, 7, false, false)] // only hovered by someone else
        [InlineData("pick", true, 2, false, false)]  // our own pick
        public void WhenCheckingAChampion_ThenOnlyBansAndOtherPlayersPicksCountAsTaken(string type, bool completed, int actorCellId, bool allowDuplicatePicks, bool expected)
        {
            var session = Session(type, completed, actorCellId, allowDuplicatePicks);

            Assert.Equal(expected, MainLogicBase.isChampionTaken(session, 233));
            Assert.False(MainLogicBase.isChampionTaken(session, 82));
        }
    }
}

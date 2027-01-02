using System.Collections.Generic;

namespace LeagueAutoAccept.LCU
{
    /// <summary>A summoner spell, and the game modes that have it.</summary>
    public class SummonerSpell
    {
        public string name { get; set; }
        public string id { get; set; }
        public List<string> gameModes { get; set; } = new();
    }
}

using System.Collections.Generic;
using System.Text.Json;

namespace LeagueAutoAccept.LCU.Types;

/// <summary>One item of lol-game-data/assets/v1/summoner-spells.json</summary>
/// <param name="Id">Any number, because one odd id must not lose the whole list.</param>
public record LolGameDataSummonerSpellV1(JsonElement Id, string Name, List<string> GameModes);

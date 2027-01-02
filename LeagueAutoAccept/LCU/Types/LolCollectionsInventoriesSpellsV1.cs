using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace LeagueAutoAccept.LCU.Types;

public record LolCollectionsInventoriesSpellsV1(
	[property: JsonPropertyName("spells")] IReadOnlyList<ulong> Spells,
	[property: JsonPropertyName("summonerId")] long SummonerId
);
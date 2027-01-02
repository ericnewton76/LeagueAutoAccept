using System.Text.Json.Serialization;

namespace LeagueAutoAccept.LCU.Types;

/// <summary>Only the part of the lobby that the app uses.</summary>
public record LolLobbyV2Lobby(
	[property: JsonPropertyName("localMember")] LobbyMember LocalMember
);

/// <param name="FirstPositionPreference">Such as "TOP", "FILL", or "UNSELECTED".</param>
public record LobbyMember(
	[property: JsonPropertyName("firstPositionPreference")] string FirstPositionPreference,
	[property: JsonPropertyName("secondPositionPreference")] string SecondPositionPreference
);

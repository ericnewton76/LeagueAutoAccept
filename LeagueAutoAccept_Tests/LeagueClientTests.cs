using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Pins the exact requests, because League doesn't say what is wrong with a bad one.</summary>
    public class LeagueClientTests
    {
        private static readonly LolChatConversationsMessagesV1 Message = new()
        {
            type = "chat", fromId = "me", fromSummonerId = 5, isHistorical = false, timestamp = "now", body = "hi"
        };

        // Without a space in the name, because the test splits on those
        private static readonly RunePageContent Runes = new("Auto_Accept", 8000, 8200, new[] { 8010, 5001 });

        private static readonly Dictionary<string, Action<ILeagueClient>> Calls = new()
        {
            ["GET lol-gameflow/v1/session"] = client => client.GetGameflowSession(),
            ["POST lol-matchmaking/v1/ready-check/accept"] = client => client.AcceptReadyCheck(),
            ["POST lol-matchmaking/v1/ready-check/decline"] = client => client.DeclineReadyCheck(),
            ["POST lol-lobby/v2/lobby/matchmaking/search"] = client => client.StartQueue(),
            ["DELETE lol-lobby/v2/lobby/matchmaking/search"] = client => client.StopQueue(),
            ["GET lol-lobby/v2/lobby"] = client => client.GetLobby(),
            ["GET lol-champ-select/v1/session"] = client => client.GetChampSelectSession(),
            ["GET lol-lobby-team-builder/champ-select/v1/crowd-favorte-champion-list"] = client => client.GetArenaCrowdFavourites(),
            ["PATCH lol-champ-select/v1/session/actions/7 {\"championId\":233}"] = client => client.HoverChampion(7, 233),
            ["PATCH lol-champ-select/v1/session/actions/7 {\"completed\":true,\"championId\":233}"] = client => client.LockChampion(7, 233),
            ["PUT lol-perks/v1/currentpage 42"] = client => client.SelectRunePage(42),
            ["POST lol-perks/v1/pages {\"name\":\"Auto_Accept\",\"primaryStyleId\":8000,\"subStyleId\":8200,\"selectedPerkIds\":[8010,5001],\"current\":true}"]
                = client => client.CreateRunePage(Runes),
            ["PUT lol-perks/v1/pages/42 {\"name\":\"Auto_Accept\",\"primaryStyleId\":8000,\"subStyleId\":8200,\"selectedPerkIds\":[8010,5001],\"current\":true}"]
                = client => client.UpdateRunePage(42, Runes),
            ["GET lol-perks/v1/recommended-pages/champion/82/position/TOP/map/11"] = client => client.GetRecommendedRunePages(82, "TOP"),
            ["PATCH lol-champ-select/v1/session/my-selection {\"spell1Id\":4}"] = client => client.SelectSpells(4, null),
            ["PATCH lol-champ-select/v1/session/my-selection {\"spell2Id\":11}"] = client => client.SelectSpells(null, 11),
            ["PATCH lol-champ-select/v1/session/my-selection {\"spell1Id\":4,\"spell2Id\":11}"] = client => client.SelectSpells(4, 11),
            ["GET lol-champ-select/v1/ongoing-swap"] = client => client.GetOngoingSwap(),
            ["POST lol-champ-select/v1/session/swaps/3/accept"] = client => client.AcceptSwap(3),
            ["POST lol-champ-select/v1/ongoing-swap/3/clear"] = client => client.ClearSwap(3),
            ["GET lol-chat/v1/conversations"] = client => client.HasChatRoom("room"),
            ["GET lol-chat/v1/me"] = client => client.GetChatProfile(),
            ["POST lol-chat/v1/conversations/room/messages {\"type\":\"chat\",\"fromId\":\"me\",\"fromSummonerId\":5,\"isHistorical\":false,\"timestamp\":\"now\",\"body\":\"hi\"}"]
                = client => client.SendChatMessage("room", Message),
            ["GET lol-summoner/v1/current-summoner"] = client => client.GetCurrentSummoner(),
            ["GET lol-champions/v1/inventories/5/champions-minimal"] = client => client.GetChampions(5),
            ["GET lol-perks/v1/pages"] = client => client.GetRunePages(),
            ["GET lol-game-data/assets/v1/summoner-spells.json"] = client => client.GetSummonerSpells(),
            ["GET riotclient/region-locale"] = client => client.GetRegionLocale()
        };

        public static IEnumerable<object[]> Expected => Calls.Keys.Select(request => new object[] { request });

        private static (FakeServer Server, ILeagueClient Client) Create(string response)
        {
            var server = new FakeServer { Respond = _ => FakeServer.Json(response) };
            return (server, new LeagueClient(server.Connect(isLeagueRunning: () => false)));
        }

        [Theory]
        [MemberData(nameof(Expected))]
        public void WhenTheClientIsCalled_ThenItSendsThisRequest(string expected)
        {
            var (server, client) = Create("{}");
            Calls[expected](client);
            Assert.Equal(expected.Replace(" ", "\0").Replace("\0lol", " https://127.0.0.1:1234/lol").Replace("\0riot", " https://127.0.0.1:1234/riot").Replace("\0", " "),
                Assert.Single(server.Requests));
        }

        [Fact]
        public void WhenTheInterfaceGetsAMethod_ThenItsRequestIsPinnedToo()
        {
            // SelectSpells is pinned three times
            Assert.Equal(typeof(ILeagueClient).GetMethods().Length + 2, Calls.Count);
        }

        [Fact]
        public void WhenTheSpellsAreRead_ThenOddItemsDoNotLoseTheRest()
        {
            var spells = Create("""[null, { "id": 18446744073709551615, "name": "" }, { "id": 4, "name": "Flash", "gameModes": ["CLASSIC"], "new": 1 }]""")
                .Client.GetSummonerSpells().Value;

            Assert.Null(spells[0]);
            Assert.Null(spells[1].GameModes);
            Assert.Equal("4 Flash CLASSIC", $"{spells[2].Id} {spells[2].Name} {spells[2].GameModes.Single()}");
        }

        [Fact]
        public void WhenAResponseIsRead_ThenItsFieldsAreFilled()
        {
            Assert.Equal("pt_BR", Create("""{ "locale": "pt_BR", "region": "BR" }""").Client.GetRegionLocale().Value.Locale);
            Assert.Equal(new LobbyMember("TOP", "UTILITY"),
                Create("""{ "localMember": { "firstPositionPreference": "TOP", "secondPositionPreference": "UTILITY" } }""").Client.GetLobby().Value.LocalMember);
            Assert.Equal(new LolChampSelectOngoingSwapV1(3, true), Create("""{ "id": 3, "initiatedByLocalPlayer": true }""").Client.GetOngoingSwap().Value);
            Assert.True(Create("""[{ "id": "room@champ-select.pvp.net" }]""").Client.HasChatRoom("room"));
            Assert.False(Create("[]").Client.HasChatRoom("room"));
        }
    }
}

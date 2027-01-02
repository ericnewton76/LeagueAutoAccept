using System.Collections.Generic;
using System.Net.Http;
using LeagueAutoAccept.LCU.Types;

namespace LeagueAutoAccept.LCU
{
    /// <summary>The real League client. The only place that knows its endpoints.</summary>
    internal sealed class LeagueClient : ILeagueClient
    {
        private const string ReadyCheck = "lol-matchmaking/v1/ready-check/";
        private const string Search = "lol-lobby/v2/lobby/matchmaking/search";
        private const string ChampSelect = "lol-champ-select/v1/";

        private readonly LcuTransport transport;

        public LeagueClient(LcuTransport transport)
        {
            this.transport = transport;
        }

        public ClientResult<LolGameflowSessionV1> GetGameflowSession() => transport.Get<LolGameflowSessionV1>("lol-gameflow/v1/session");

        public ClientResult<LolLobbyV2Lobby> GetLobby() => transport.Get<LolLobbyV2Lobby>("lol-lobby/v2/lobby");

        public bool AcceptReadyCheck() => transport.Send(HttpMethod.Post, ReadyCheck + "accept");

        public bool DeclineReadyCheck() => transport.Send(HttpMethod.Post, ReadyCheck + "decline");

        public bool StartQueue() => transport.Send(HttpMethod.Post, Search);

        public bool StopQueue() => transport.Send(HttpMethod.Delete, Search);

        public ClientResult<LolChampSelectSessionV1> GetChampSelectSession() => transport.Get<LolChampSelectSessionV1>(ChampSelect + "session");

        // League itself misspells "favorite" here
        public ClientResult<int[]> GetArenaCrowdFavourites() => transport.Get<int[]>("lol-lobby-team-builder/champ-select/v1/crowd-favorte-champion-list");

        public bool HoverChampion(int actionId, int championId)
        {
            return transport.Send(HttpMethod.Patch, $"{ChampSelect}session/actions/{actionId}", new { championId });
        }

        public bool LockChampion(int actionId, int championId)
        {
            return transport.Send(HttpMethod.Patch, $"{ChampSelect}session/actions/{actionId}", new { completed = true, championId });
        }

        public bool SelectRunePage(int pageId) => transport.Send(HttpMethod.Put, "lol-perks/v1/currentpage", pageId);

        public bool CreateRunePage(RunePageContent content) => transport.Send(HttpMethod.Post, "lol-perks/v1/pages", content);

        public bool UpdateRunePage(int pageId, RunePageContent content) => transport.Send(HttpMethod.Put, $"lol-perks/v1/pages/{pageId}", content);

        // Map 11 is Summoner's Rift
        public ClientResult<LolPerksRecommendedPagesV1[]> GetRecommendedRunePages(int championId, string position)
        {
            return transport.Get<LolPerksRecommendedPagesV1[]>($"lol-perks/v1/recommended-pages/champion/{championId}/position/{position}/map/11");
        }

        public bool SelectSpells(ulong? spell1Id, ulong? spell2Id)
        {
            var selection = new Dictionary<string, ulong>();
            if (spell1Id != null)
            {
                selection["spell1Id"] = spell1Id.Value;
            }
            if (spell2Id != null)
            {
                selection["spell2Id"] = spell2Id.Value;
            }
            return transport.Send(HttpMethod.Patch, ChampSelect + "session/my-selection", selection);
        }

        public ClientResult<LolChampSelectOngoingSwapV1> GetOngoingSwap() => transport.Get<LolChampSelectOngoingSwapV1>(ChampSelect + "ongoing-swap");

        public bool AcceptSwap(int swapId) => transport.Send(HttpMethod.Post, $"{ChampSelect}session/swaps/{swapId}/accept");

        public bool ClearSwap(int swapId) => transport.Send(HttpMethod.Post, $"{ChampSelect}ongoing-swap/{swapId}/clear");

        // Searches the whole text, because the id of the conversation can be longer than the one in champ select
        public bool HasChatRoom(string chatId) => transport.GetText("lol-chat/v1/conversations")?.Contains(chatId) == true;

        public ClientResult<LolChatMeV1> GetChatProfile() => transport.Get<LolChatMeV1>("lol-chat/v1/me");

        public bool SendChatMessage(string chatId, LolChatConversationsMessagesV1 message)
        {
            return transport.Send(HttpMethod.Post, $"lol-chat/v1/conversations/{chatId}/messages", message);
        }

        public ClientResult<LolSummonerV1CurrentSummoner> GetCurrentSummoner()
        {
            return transport.GetWithRetry<LolSummonerV1CurrentSummoner>("lol-summoner/v1/current-summoner");
        }

        public ClientResult<LolChampionsInventoriesChampionsMinimalV1[]> GetChampions(long summonerId)
        {
            return transport.GetWithRetry<LolChampionsInventoriesChampionsMinimalV1[]>($"lol-champions/v1/inventories/{summonerId}/champions-minimal");
        }

        public ClientResult<LolPerksPagesV1[]> GetRunePages() => transport.GetWithRetry<LolPerksPagesV1[]>("lol-perks/v1/pages");

        public ClientResult<LolGameDataSummonerSpellV1[]> GetSummonerSpells()
        {
            return transport.Get<LolGameDataSummonerSpellV1[]>("lol-game-data/assets/v1/summoner-spells.json");
        }

        public ClientResult<RiotClientRegionLocale> GetRegionLocale() => transport.GetWithRetry<RiotClientRegionLocale>("riotclient/region-locale");
    }

    internal static class LeagueClients
    {
        /// <summary>The client that the whole app uses. Every request fails until there is a connection.</summary>
        public static ILeagueClient Current { get; set; } = new LeagueClient(new LcuTransport());
    }
}

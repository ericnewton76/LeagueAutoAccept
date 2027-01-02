using LeagueAutoAccept.LCU.Types;

namespace LeagueAutoAccept.LCU
{
    /// <summary>
    /// What the app asks of League. Nothing throws when League is closed or refuses: queries return a result
    /// without a value, and actions return false.
    /// </summary>
    internal interface ILeagueClient
    {
        ClientResult<LolGameflowSessionV1> GetGameflowSession();

        /// <summary>The lobby that the player is in, with the roles they queue for.</summary>
        ClientResult<LolLobbyV2Lobby> GetLobby();

        bool AcceptReadyCheck();
        bool DeclineReadyCheck();
        bool StartQueue();
        bool StopQueue();

        ClientResult<LolChampSelectSessionV1> GetChampSelectSession();

        /// <summary>The champions that the crowd likes in Arena. Can be fewer than five.</summary>
        ClientResult<int[]> GetArenaCrowdFavourites();

        /// <param name="actionId">The player's pick or ban in the champ select session.</param>
        bool HoverChampion(int actionId, int championId);

        /// <param name="actionId">The player's pick or ban in the champ select session.</param>
        bool LockChampion(int actionId, int championId);

        bool SelectRunePage(int pageId);

        /// <returns>False also if the player has no free rune page.</returns>
        bool CreateRunePage(RunePageContent content);
        bool UpdateRunePage(int pageId, RunePageContent content);

        /// <summary>
        /// The pages that League recommends on Summoner's Rift. If it has none for the position, they are the ones for
        /// the usual position of the champion.
        /// </summary>
        /// <param name="position">TOP, JUNGLE, MIDDLE, BOTTOM, UTILITY or NONE.</param>
        ClientResult<LolPerksRecommendedPagesV1[]> GetRecommendedRunePages(int championId, string position);

        /// <summary>Null leaves that spell as it is.</summary>
        bool SelectSpells(ulong? spell1Id, ulong? spell2Id);

        /// <summary>The pick order swap that is going on, if any.</summary>
        ClientResult<LolChampSelectOngoingSwapV1> GetOngoingSwap();
        bool AcceptSwap(int swapId);
        bool ClearSwap(int swapId);

        /// <summary>Whether League knows the chat room yet.</summary>
        bool HasChatRoom(string chatId);
        ClientResult<LolChatMeV1> GetChatProfile();
        bool SendChatMessage(string chatId, LolChatConversationsMessagesV1 message);

        // These are asked while League starts, so they are tried a few times
        ClientResult<LolSummonerV1CurrentSummoner> GetCurrentSummoner();
        ClientResult<LolChampionsInventoriesChampionsMinimalV1[]> GetChampions(long summonerId);
        ClientResult<LolPerksPagesV1[]> GetRunePages();

        ClientResult<LolGameDataSummonerSpellV1[]> GetSummonerSpells();
        ClientResult<RiotClientRegionLocale> GetRegionLocale();
    }
}

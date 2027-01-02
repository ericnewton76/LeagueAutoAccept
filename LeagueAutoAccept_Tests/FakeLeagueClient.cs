using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using LeagueAutoAccept;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;

namespace LeagueAutoAccept_Tests
{
    /// <summary>
    /// A League client without League. Tests set the state that they need, and look at what the app changed in it
    /// or at the list of actions. The player is cell 2, with action 7 as pick and action 6 as ban.
    /// </summary>
    internal sealed class FakeLeagueClient : ILeagueClient
    {
        public const int Cell = 2;
        public const int BanAction = 6;
        public const int PickAction = 7;

        /// <summary>What the app did, such as "hover 7 233". Queries aren't listed.</summary>
        public List<string> Actions { get; } = new();

        /// <summary>The first words of the actions that League refuses.</summary>
        public HashSet<string> Refused { get; } = new();

        /// <summary>Champions that the player doesn't have. League says that it hovers and locks them in, but doesn't.</summary>
        public HashSet<int> Unavailable { get; } = new();

        /// <summary>Makes every query fail, as when League closes.</summary>
        public bool IsClosed { get; set; }

        /// <summary>Runs while League answers a query, for what happens at the same time on another thread.</summary>
        public Action DuringQuery { get; set; }

        public string Phase { get; set; } = "ChampSelect";
        public string GameMode { get; set; } = "CLASSIC";
        public int QueueId { get; set; } = 420;

        // Unique, because the app starts over when the chat room changes
        public string ChatRoom { get; set; } = Guid.NewGuid().ToString();
        public bool IsChatRoomOpen { get; set; } = true;
        public string ChampSelectPhase { get; set; } = "BAN_PICK";
        public int TimeLeft { get; set; } = 20000;
        public int TotalTime { get; set; } = 30000;

        public string Position { get; set; } = "";

        /// <summary>The roles selected in the lobby. There is no lobby if the first one is null.</summary>
        public string PrimaryRole { get; set; }
        public string SecondaryRole { get; set; }
        public int[] CrowdFavourites { get; set; } = Array.Empty<int>();
        public LolChampSelectOngoingSwapV1 Swap { get; set; }

        /// <summary>Whether there is anything to pick and ban, which isn't so in modes such as ARAM.</summary>
        public bool HasActions { get; set; } = true;
        public bool IsPickTurn { get; set; }
        public bool IsBanTurn { get; set; }
        public int PickedChampion { get; set; }
        public int BannedChampion { get; set; }
        public bool IsPickLocked { get; set; }
        public bool IsBanLocked { get; private set; }
        public int TeammateChampion { get; set; }
        public List<int> OtherBans { get; } = new();

        public ulong Spell1 { get; set; }
        public ulong Spell2 { get; set; }
        public int RunePage { get; private set; }

        /// <summary>The spells that League changes to when a rune page is selected, or null if it leaves them alone.</summary>
        public (ulong Spell1, ulong Spell2)? RunePageSpells { get; set; }

        public LolChampionsInventoriesChampionsMinimalV1[] Champions { get; set; }
        public LolPerksPagesV1[] RunePages { get; set; }

        /// <summary>By position, for whichever champion is asked for. The one for NONE is used if there is no other.</summary>
        public Dictionary<string, LolPerksRecommendedPagesV1[]> RecommendedPages { get; } = new();
        public string Locale { get; set; } = "en_US";
        public LolGameDataSummonerSpellV1[] Spells { get; set; } =
        {
            Spell(4, "Flash", "CLASSIC", "ARAM"),
            Spell(11, "Smite", "CLASSIC"),
            Spell(14, "Ignite", "CLASSIC", "ARAM"),
            Spell(32, "Mark", "ARAM"),
            Spell(714, "Ignite", "JADE"),
            Spell(74, "Flash", "JADE"),
            Spell(711, "Smite", "JADE")
        };

        /// <summary>The automation for this client, which doesn't really sleep. League is still closed for it.</summary>
        public MainLogic CreateLogic() => new(this, new PollSignal(), _ => { });

        public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        private static LolGameDataSummonerSpellV1 Spell(int id, string name, params string[] gameModes)
        {
            return new LolGameDataSummonerSpellV1(JsonSerializer.SerializeToElement(id), name, gameModes.ToList());
        }

        private ClientResult<T> Answer<T>(T value) where T : class
        {
            DuringQuery?.Invoke();
            return IsClosed || value == null
                ? new ClientResult<T>(false, HttpStatusCode.NotFound, null)
                : new ClientResult<T>(true, HttpStatusCode.OK, value);
        }

        private bool Act(string action, Action change = null)
        {
            Actions.Add(action);
            if (IsClosed || Refused.Contains(action.Split(' ')[0]))
            {
                return false;
            }
            change?.Invoke();
            return true;
        }

        public ClientResult<LolGameflowSessionV1> GetGameflowSession() => Answer(Read<LolGameflowSessionV1>(new JsonObject
        {
            ["phase"] = Phase,
            ["gameData"] = new JsonObject { ["queue"] = new JsonObject { ["gameMode"] = GameMode } }
        }.ToJsonString()));

        public ClientResult<LolLobbyV2Lobby> GetLobby() => Answer(PrimaryRole == null ? null : new LolLobbyV2Lobby(new LobbyMember(PrimaryRole, SecondaryRole)));

        public bool AcceptReadyCheck() => Act("accept");

        public bool DeclineReadyCheck() => Act("decline");

        public bool StartQueue() => Act("start");

        public bool StopQueue() => Act("stop");

        public ClientResult<LolChampSelectSessionV1> GetChampSelectSession()
        {
            var actions = new JsonArray();
            if (HasActions)
            {
                actions.Add(new JsonArray(OtherBans.Select(ban => (JsonNode)Action(1, "ban", ban, isCompleted: true, isTurn: false, cell: 8)).ToArray()));
                actions.Add(new JsonArray(Action(BanAction, "ban", BannedChampion, IsBanLocked, IsBanTurn, Cell)));
                actions.Add(new JsonArray(Action(PickAction, "pick", PickedChampion, IsPickLocked, IsPickTurn, Cell)));
            }
            return Answer(Read<LolChampSelectSessionV1>(new JsonObject
            {
                ["actions"] = actions,
                ["chatDetails"] = new JsonObject { ["multiUserChatId"] = ChatRoom },
                ["localPlayerCellId"] = Cell,
                ["queueId"] = QueueId,
                ["timer"] = new JsonObject { ["phase"] = ChampSelectPhase, ["adjustedTimeLeftInPhase"] = TimeLeft, ["totalTimeInPhase"] = TotalTime },
                ["myTeam"] = new JsonArray(
                    new JsonObject { ["cellId"] = 1, ["championPickIntent"] = TeammateChampion },
                    new JsonObject
                    {
                        ["cellId"] = Cell,
                        ["assignedPosition"] = Position,
                        ["championId"] = PickedChampion,
                        ["spell1Id"] = Spell1,
                        ["spell2Id"] = Spell2
                    })
            }.ToJsonString()));
        }

        private static JsonObject Action(int id, string type, int champion, bool isCompleted, bool isTurn, int cell) => new()
        {
            ["id"] = id,
            ["type"] = type,
            ["championId"] = champion,
            ["completed"] = isCompleted,
            ["isInProgress"] = isTurn && isCompleted == false,
            ["actorCellId"] = cell
        };

        public ClientResult<int[]> GetArenaCrowdFavourites() => Answer(CrowdFavourites);

        public bool HoverChampion(int actionId, int championId) => Act($"hover {actionId} {championId}", () => SetChampion(actionId, championId));

        public bool LockChampion(int actionId, int championId) => Act($"lock {actionId} {championId}", () =>
        {
            if (actionId == PickAction && Unavailable.Contains(championId))
            {
                return;
            }
            SetChampion(actionId, championId);
            IsPickLocked |= actionId == PickAction;
            IsBanLocked |= actionId == BanAction;
        });

        private void SetChampion(int actionId, int championId)
        {
            if (actionId == PickAction)
            {
                PickedChampion = Unavailable.Contains(championId) ? PickedChampion : championId;
            }
            else
            {
                BannedChampion = championId;
            }
        }

        public bool SelectRunePage(int pageId) => Act($"runes {pageId}", () =>
        {
            RunePage = pageId;
            (Spell1, Spell2) = RunePageSpells ?? (Spell1, Spell2);
        });

        public bool CreateRunePage(RunePageContent content) => Act("create " + content.Name, () => RunePages = RunePages.Append(Page(900 + RunePages.Length, content)).ToArray());

        public bool UpdateRunePage(int pageId, RunePageContent content) => Act("update " + pageId, () =>
            RunePages = RunePages.Select(page => page.Id == pageId ? Page(pageId, content) : page).ToArray());

        public static LolPerksPagesV1 Page(int id, RunePageContent content) => Read<LolPerksPagesV1>(new JsonObject
        {
            ["id"] = id,
            ["name"] = content.Name,
            ["isEditable"] = true,
            ["isValid"] = true,
            ["primaryStyleId"] = content.PrimaryStyleId,
            ["subStyleId"] = content.SubStyleId,
            ["selectedPerkIds"] = JsonSerializer.SerializeToNode(content.SelectedPerkIds)
        }.ToJsonString());

        public ClientResult<LolPerksRecommendedPagesV1[]> GetRecommendedRunePages(int championId, string position)
        {
            return Answer(RecommendedPages.GetValueOrDefault(position) ?? RecommendedPages.GetValueOrDefault("NONE"));
        }

        /// <summary>Refuses the same spell twice.</summary>
        public bool SelectSpells(ulong? spell1Id, ulong? spell2Id)
        {
            var (spell1, spell2) = (spell1Id ?? Spell1, spell2Id ?? Spell2);
            return Act($"spells {spell1Id} {spell2Id}", () =>
            {
                if (spell1 != spell2)
                {
                    (Spell1, Spell2) = (spell1, spell2);
                }
            }) && spell1 != spell2;
        }

        public ClientResult<LolChampSelectOngoingSwapV1> GetOngoingSwap() => Answer(Swap);

        public bool AcceptSwap(int swapId) => Act($"swap {swapId}");

        public bool ClearSwap(int swapId) => Act($"clear {swapId}");

        public bool HasChatRoom(string chatId) => IsClosed == false && IsChatRoomOpen && chatId == ChatRoom;

        public ClientResult<LolChatMeV1> GetChatProfile() => Answer(Read<LolChatMeV1>("""{ "id": "me", "summonerId": 5 }"""));

        public bool SendChatMessage(string chatId, LolChatConversationsMessagesV1 message) => Act($"chat {message.fromId} {message.body}");

        public ClientResult<LolSummonerV1CurrentSummoner> GetCurrentSummoner() => Answer(Read<LolSummonerV1CurrentSummoner>("""{ "summonerId": 5 }"""));

        public ClientResult<LolChampionsInventoriesChampionsMinimalV1[]> GetChampions(long summonerId) => Answer(Champions);

        public ClientResult<LolPerksPagesV1[]> GetRunePages() => Answer(RunePages);

        public ClientResult<LolGameDataSummonerSpellV1[]> GetSummonerSpells() => Answer(Spells);

        public ClientResult<RiotClientRegionLocale> GetRegionLocale() => Answer(new RiotClientRegionLocale(Locale));
    }
}

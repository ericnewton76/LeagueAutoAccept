using System;
using System.Collections.Generic;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Settings;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;

namespace LeagueAutoAccept
{
    internal class MainLogic
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        /// <summary>Whether the user paused everything that the app does in League. Not saved, so the app always starts unpaused.</summary>
        internal static bool isPaused = false;

        /// <summary>Raised on the thread that noticed it, which is never the UI thread.</summary>
        internal static event Action PhaseChanged;

        internal static bool isClientOpen = false;

        /// <summary>The game phase as League names it, or empty while it isn't known.</summary>
        internal static string currentPhase { get; private set; } = "";

        private static ChampState champState = ChampState.NotPicked;
        private static BanState banState = BanState.NotPicked;
        private static bool pickedSpells = false;
        private static bool sentChatMessages = false;

        // Null until the first poll of a champ select
        private static Role? currentRole = null;
        // Whose runes and spells are used, or null if that isn't known yet
        private static ChampionPick activePick = null;
        // How often to still try to set the runes of that pick, or 0 when done
        private const int RuneAttempts = 3;
        private static int runeAttemptsLeft = 0;

        // Arena
        private static bool isArena = false;
        private static string crowdFavorite1ChampId = "";
        private static string crowdFavorite2ChampId = "";
        private static string crowdFavorite3ChampId = "";
        private static string crowdFavorite4ChampId = "";
        private static string crowdFavorite5ChampId = "";

        private static long champSelectStart;
        private static readonly StaleTimer lockTimer = new StaleTimer();
        private static string lastChatRoom = "";

        private static long queueStartTime;
        // When the current ready check was first seen, or null outside of one
        private static long? readyCheckStart = null;
        private static string lastPhase = "";
        private static string lastLoggedProgress = "";

        // Tests replace this, so that they don't have to wait
        internal static Action<int> sleep = Thread.Sleep;

        /// <summary>Set when something changed in League, to poll now instead of later.</summary>
        internal static readonly PollSignal leagueChanged = new();

        public static void acceptQueue()
        {
            while (true)
            {
                int wait = 1000;
                try
                {
                    wait = poll();
                }
                catch (Exception ex)
                {
                    // Without this, one unexpected answer would stop the app while the UI still says it's on
                    Log.Error(ex, "Handling the game phase failed.");
                }
                leagueChanged.Wait(wait);
            }
        }

        /// <returns>How many milliseconds to wait before the next poll, unless something changes in League before that.</returns>
        internal static int poll()
        {
            if (isClientOpen == false || isPaused)
            {
                // Only to show the phase
                if (isClientOpen)
                {
                    getGameflowSession();
                }
                forgetQueue();
                return 2000;
            }

            var gameSessionResp = getGameflowSession();
            if (gameSessionResp.IsSuccess == false)
            {
                return 1000;
            }

            var gameSession = gameSessionResp.Value;
            if (SettingsStore.Current.AutoRestartQueue.Value)
            {
                handleQueueRestart(gameSession.Phase);
            }

            int wait;
            switch (gameSession.Phase)
            {
                case "Lobby":
                    wait = 6000;
                    break;
                case "Matchmaking":
                    handleMatchmakingCancel();
                    wait = 3000;
                    break;
                case "ReadyCheck":
                    wait = handleMatchmakingAccept();
                    break;
                case "ChampSelect":
                    var gameMode = gameSession.GameData?.Queue?.GameMode ?? "";
                    bool isDone = handleChampSelect(gameMode);
                    handlePickOrderSwap();
                    // Not longer, because the hover and lock delays pass without any change in League
                    wait = isDone ? 2000 : 1000;
                    break;
                case "InProgress":
                // Waiting for stats screen (nice game riot)
                case "WaitingForStats":
                // Honor screen
                case "PreEndOfGame":
                    // No need to spam requests
                    wait = 10000;
                    break;
                case "EndOfGame":
                    // End of game stats screen
                    wait = 6000;
                    break;
                default:
                    wait = 2000;
                    break;
            }

            if (gameSession.Phase != "ChampSelect")
            {
                lastChatRoom = "";
            }
            if (gameSession.Phase != "ReadyCheck")
            {
                readyCheckStart = null;
            }
            return wait;
        }

        /// <summary>What happened before a pause must not cancel or restart the queue after it.</summary>
        private static void forgetQueue()
        {
            lastPhase = "";
            readyCheckStart = null;
            // Kept during a champ select, and while the phase isn't known, to continue there without repeating anything
            if (currentPhase is not ("" or "ChampSelect"))
            {
                lastChatRoom = "";
            }
        }

        private static ClientResult<LCU.Types.LolGameflowSessionV1> getGameflowSession()
        {
            var session = LeagueClients.Current.GetGameflowSession();
            // Without a lobby or game there is no session
            bool isIdle = session.Status == HttpStatusCode.NotFound;
            setPhase(session.IsSuccess ? session.Value.Phase : isIdle ? "None" : "");
            if (currentPhase is "Lobby" or "Matchmaking")
            {
                loadQueuedRoles();
            }
            return session;
        }

        /// <summary>Remembers the two roles that the player queues for. Modes without roles don't change them.</summary>
        private static void loadQueuedRoles()
        {
            var member = LeagueClients.Current.GetLobby().Value?.LocalMember;
            Role? primary = RolePicks.ParseQueuedRole(member?.FirstPositionPreference);
            // With Fill, League doesn't ask for a second role
            Role? secondary = primary == Role.Any ? Role.Any : RolePicks.ParseQueuedRole(member?.SecondPositionPreference);
            if (primary != null && secondary != null)
            {
                SettingsStore.selectRoles(primary.Value, secondary.Value);
            }
        }

        internal static void setPhase(string phase)
        {
            phase ??= "";
            if (phase != currentPhase)
            {
                currentPhase = phase;
                // Empty when League is closed or doesn't answer
                Log.Info("Phase={0}", phase == "" ? "Unknown" : phase);
                PhaseChanged?.Invoke();
            }
        }

        private static void handleMatchmakingCancel()
        {
            if (SettingsStore.Current.CancelQueueAfterDodge.Value == false)
            {
                return;
            }
            if (lastChatRoom != "")
            {
                LeagueClients.Current.StopQueue();
                lastChatRoom = "";
            }
        }

        /// <returns>How many milliseconds to wait before the next poll, shorter if the accept delay ends before that.</returns>
        private static int handleMatchmakingAccept()
        {
            const int longestWait = 1000;
            if (SettingsStore.Current.CancelQueueAfterDodge.Value && lastChatRoom != "")
            {
                LeagueClients.Current.DeclineReadyCheck();
                lastChatRoom = "";
                return longestWait;
            }

            // Checked on every poll instead of sleeping, so that a pause in the meantime still counts
            long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            readyCheckStart ??= currentTime;
            long remaining = readyCheckStart.Value + SettingsStore.Current.AcceptDelaySeconds.Value * 1000L - currentTime;
            if (remaining > 0)
            {
                return (int)Math.Min(remaining, longestWait);
            }
            LeagueClients.Current.AcceptReadyCheck();
            return longestWait;
        }

        private static void handleQueueRestart(string phase)
        {
            if (phase == "Matchmaking" && phase != lastPhase)
            {
                queueStartTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            }
            else if (phase == "Matchmaking")
            {
                long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                if ((currentTime - SettingsStore.Current.MaxQueueTimeSeconds.Value * 1000L) >= queueStartTime)
                {
                    LeagueClients.Current.StopQueue();
                    LeagueClients.Current.StartQueue();
                    queueStartTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                }
            }
            lastPhase = phase;
        }


        /// <summary>Logs what is done in this champ select, but only when that changed since the last poll.</summary>
        private static void logProgress()
        {
            string progress = $"champState={champState} banState={banState} pickedSpells={pickedSpells} sentChatMessages={sentChatMessages}";
            if (progress != lastLoggedProgress)
            {
                lastLoggedProgress = progress;
                Log.Debug(progress);
            }
        }

        /// <returns>Whether everything was done already.</returns>
        internal static bool handleChampSelect(string gameMode)
        {
            // Get data for the current ongoing champ select
            var currentChampSelect = LeagueClients.Current.GetChampSelectSession();

            if (currentChampSelect.IsSuccess)
            {
                // Get needed data from the current champ select 
                string currentChatRoom = currentChampSelect.Value.ChatDetails?.MultiUserChatId ?? "";
                if (lastChatRoom != currentChatRoom || lastChatRoom == "")
                {
                    // Reset stuff in case someone dodged the champ select
                    Log.Debug("Resetting variables due to chat room change. currentChatRoom={0} lastChatRoom={1}", currentChatRoom, lastChatRoom);

                    champState = ChampState.NotPicked;
                    banState = BanState.NotPicked;
                    pickedSpells = false;
                    currentRole = null;
                    activePick = null;
                    runeAttemptsLeft = 0;
                    sentChatMessages = false;
                    lastLoggedProgress = "";
                    champSelectStart = DateTimeOffset.Now.ToUnixTimeMilliseconds();

                    isArena = currentChampSelect.Value.QueueId == 1700; //1700=arena
                    crowdFavorite1ChampId = "";
                    crowdFavorite2ChampId = "";
                    crowdFavorite3ChampId = "";
                    crowdFavorite4ChampId = "";
                    crowdFavorite5ChampId = "";

                    // In case the app was started after the lobby
                    loadQueuedRoles();
                }
                lastChatRoom = currentChatRoom;

                logProgress();

                var player = currentChampSelect.Value.MyTeam?.FirstOrDefault(member => member.CellId == currentChampSelect.Value.LocalPlayerCellId);
                Role role = RolePicks.ParseRole(player?.AssignedPosition);
                if (role != currentRole)
                {
                    handleRoleChange(role);
                }

                bool isPickDone = champState == ChampState.Picked || isPickLeftToPlayer();
                bool isBanDone = banState == BanState.Picked || isBanLeftToPlayer();
                if (isPickDone && isBanDone && pickedSpells && runeAttemptsLeft == 0 && sentChatMessages)
                {
                    return true;
                }
                else
                {
                    // Get more needed data from the current champ select
                    var picks = RolePicks.For(SettingsStore.Current, role);
                    if (isArena == false)
                    {
                        handlePlayerChampion(currentChampSelect.Value, picks, player?.ChampionId ?? 0);
                    }
                    var bans = RolePicks.BansFor(SettingsStore.Current, role);
                    if (!SettingsStore.chatMessagesEnabled)
                    {
                        sentChatMessages = true;
                    }
                    else
                    {
                        if (SettingsStore.Current.ChatMessages.Count == 0)
                        {
                            sentChatMessages = true;
                        }
                    }

                    if (isArena)
                    {
                        var arenaCrowdFavorites = LeagueClients.Current.GetArenaCrowdFavourites();
                        if (arenaCrowdFavorites.IsSuccess)
                        {
                            var arenaCrowdFavoritesData = arenaCrowdFavorites.Value;

                            // Might be less than 5 champs if the player doesn't own that many champs
                            if (arenaCrowdFavoritesData.Length > 0) crowdFavorite1ChampId = arenaCrowdFavoritesData[0].ToString();
                            if (arenaCrowdFavoritesData.Length > 1) crowdFavorite2ChampId = arenaCrowdFavoritesData[1].ToString();
                            if (arenaCrowdFavoritesData.Length > 2) crowdFavorite3ChampId = arenaCrowdFavoritesData[2].ToString();
                            if (arenaCrowdFavoritesData.Length > 3) crowdFavorite4ChampId = arenaCrowdFavoritesData[3].ToString();
                            if (arenaCrowdFavoritesData.Length > 4) crowdFavorite5ChampId = arenaCrowdFavoritesData[4].ToString();
                        }
                    }
                    
                    if (isArena || isPickDone == false || isBanDone == false)
                    {
                        handleChampSelectActions(currentChampSelect.Value, currentChampSelect.Value.LocalPlayerCellId, picks, bans);
                    }
                    if (!sentChatMessages)
                    {
                        handleChampSelectChat(currentChatRoom);
                    }

                    // Not even Smite, in a role that the player didn't queue for and has nothing chosen for
                    if (RolePicks.IsLeftToPlayer(SettingsStore.Current, role))
                    {
                        pickedSpells = true;
                    }

                    handleRunes();

                    // Handle Summoner Spell selection
                    handleSpells(role, gameMode, player);
                }
            }
            return false;
        }

        /// <summary>Whether no champion is chosen for the role. Arena has more to choose from than the picks of the role.</summary>
        private static bool isPickLeftToPlayer()
        {
            return isArena == false
                && RolePicks.For(SettingsStore.Current, currentRole ?? Role.Any).Any(pick => pick.Champion.IsSelected) == false;
        }

        /// <summary>Whether no ban is chosen for the role.</summary>
        private static bool isBanLeftToPlayer()
        {
            return RolePicks.BansFor(SettingsStore.Current, currentRole ?? Role.Any).Any(ban => ban.IsSelected) == false;
        }

        /// <summary>Starts over with the picks and bans of another role, except for what is locked in already.</summary>
        private static void handleRoleChange(Role role)
        {
            Log.Info("Role={0}", role);
            currentRole = role;
            pickedSpells = false;
            if (champState != ChampState.Picked)
            {
                champState = ChampState.NotPicked;
                activePick = null;
                runeAttemptsLeft = 0;
            }
            if (banState != BanState.Picked)
            {
                banState = BanState.NotPicked;
            }
        }

        /// <summary>
        /// Uses the runes and spells of the champion that the player has, also if the app didn't choose it
        /// </summary>
        private static void handlePlayerChampion(LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, int championId)
        {
            var pick = championId > 0 ? picks.FirstOrDefault(candidate => ParseId(candidate.Champion.Id) == championId) : null;
            if (pick != null)
            {
                usePick(pick);
            }
            else if (activePick == null)
            {
                if (isPickLeftToPlayer() || championId > 0)
                {
                    usePick(RolePicks.WithoutChampion(picks));
                }
                else if (currentChampSelect.Actions == null || currentChampSelect.Actions.Count == 0)
                {
                    // Modes without picking, such as ARAM, only use the spells
                    activePick = picks.FirstOrDefault() ?? new ChampionPick();
                }
            }
        }

        /// <summary>Lets this poll set the runes and summoner spells of a pick, once</summary>
        private static void usePick(ChampionPick pick)
        {
            if (ReferenceEquals(pick, activePick))
            {
                return;
            }

            activePick = pick;
            // In arena mode runes and spells are disabled
            pickedSpells = isArena;
            runeAttemptsLeft = RuneAttempts;
        }

        private static void handleSpells(Role role, string gameMode, LCU.Types.MyTeam player)
        {
            if (pickedSpells || activePick == null)
            {
                return;
            }

            int wanted1 = ParseId(activePick.Spell1.Id);
            int wanted2 = ParseId(activePick.Spell2.Id);
            if (wanted1 == 0 && wanted2 == 0 && role != Role.Jungle)
            {
                pickedSpells = true;
                return;
            }

            // Usually not loaded yet, unless preloading is on or the user opened a spell picker
            if (LeagueData.loadSpellsList(AppStatus.None) == false)
            {
                // Try again on the next poll
                return;
            }

            // Worked out with the ids of normal games, because the same spell can have another id in this mode
            wanted1 = normalIdIfAvailable(activePick.Spell1, gameMode);
            wanted2 = normalIdIfAvailable(activePick.Spell2, gameMode);
            bool needsSmite = role == Role.Jungle && LeagueData.spellIdForMode(ParseId(SummonerSpells.SmiteId), null, gameMode) != 0;
            var (current1, current2) = (player?.Spell1Id ?? 0, player?.Spell2Id ?? 0);
            var (normal1, normal2) = SummonerSpells.Resolve(wanted1, wanted2, LeagueData.normalSpellId(current1), LeagueData.normalSpellId(current2), needsSmite);
            int spell1 = idInMode(normal1, gameMode);
            int spell2 = idInMode(normal2, gameMode);
            if (spell1 == current1 && spell2 == current2)
            {
                pickedSpells = true;
                return;
            }

            // Together, because League doesn't allow the same spell twice, not even between two requests
            Log.Info("handleSpells: spell1={0} spell2={1}", spell1, spell2);
            pickedSpells = LeagueClients.Current.SelectSpells(spell1 > 0 ? (ulong)spell1 : null, spell2 > 0 ? (ulong)spell2 : null);
        }

        /// <returns>0 if the spell isn't chosen, or if the game mode doesn't have it.</returns>
        private static int normalIdIfAvailable(Choice spell, string gameMode)
        {
            int id = ParseId(spell.Id);
            return LeagueData.spellIdForMode(id, spell.Name, gameMode) == 0 ? 0 : LeagueData.normalSpellId(id, spell.Name);
        }

        private static int idInMode(int normalId, string gameMode)
        {
            int id = LeagueData.spellIdForMode(normalId, null, gameMode);
            return id == 0 ? normalId : id;
        }

        private static void handleChampSelectChat(string chatId)
        {
            if (string.IsNullOrEmpty(chatId) == false && LeagueClients.Current.HasChatRoom(chatId))
            {
                if (!LeagueData.loadPlayerChatId())
                {
                    return;
                }

                long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();

                if ((currentTime - SettingsStore.Current.ChatMessagesDelaySeconds.Value * 1000L) >= champSelectStart)
                {
                    handleChampSelectChatSendMsg(chatId);
                }

            }

        }

        private static void handleChampSelectChatSendMsg(string chatId)
        {
            foreach (var message in SettingsStore.Current.ChatMessages)
            {
                Log.Info("Sending chat message '{0}'.", message);

                int attempts = 0;
                bool isSent;
                do
                {
                    string timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

                    var json = new LCU.Types.LolChatConversationsMessagesV1 {
                        type = "chat",
                        fromId = LeagueData.currentChatId,
                        fromSummonerId = LeagueData.currentSummonerId,
                        isHistorical = false,
                        timestamp = timestamp,
                        body = message
                    };
                    isSent = LeagueClients.Current.SendChatMessage(chatId, json);

                    if (isSent)
                    {
                        sentChatMessages = true;
                        break;
                    }

                    Log.Debug("Failed to send message.  attempts={0}", attempts);
                    attempts++;
                    sleep(attempts * 20);
                } while (isSent == false && attempts < 3);

            }

        }

        internal static void handleChampSelectActions(LCU.Types.LolChampSelectSessionV1 currentChampSelect, int localPlayerCellId, IReadOnlyList<ChampionPick> picks, IReadOnlyList<Choice> bans)
        {
            // This logic skips modes that aren't draft
            if (currentChampSelect.Actions == null || currentChampSelect.Actions.Count == 0) return;

            var actionsFlat = currentChampSelect.Actions.SelectMany(list => list.AsArray()); //flatten the weird two dimensional array

            foreach (var act in actionsFlat.Where(x => (int?)x["actorCellId"] == localPlayerCellId && (bool?)x["completed"] == false))
            {
                string actionType = (string)act["type"];
                int championId = (int?)act["championId"] ?? 0;
                int actId = (int?)act["id"] ?? 0;
                bool ActIsInProgress = (bool?)act["isInProgress"] ?? false;

                switch(actionType)
                {
                    case "pick":
                        handlePickAction(actId, championId, ActIsInProgress, currentChampSelect, picks);
                        break;
                    case "ban":
                        handleBanAction(actId, championId, ActIsInProgress, currentChampSelect, bans);
                        break;
                }
            }
        }

        private static bool ShouldHoverChampion(LCU.Types.LolChampSelectSessionV1 currentChampSelect)
        {
            // Hover champion when champ select starts
            string champSelectPhase = currentChampSelect.Timer.Phase;
            long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            IntSetting delay = SettingsStore.Current.PickHoverDelaySeconds;
            bool isDelayOver = delay.Is("never") == false && currentTime - delay.Value * 1000L >= champSelectStart;
            return isDelayOver
                   || champSelectPhase != "PLANNING";
        }

        private static bool isInCrowdFavoriteChamps(string champId) =>
            champId == crowdFavorite1ChampId ||
            champId == crowdFavorite2ChampId ||
            champId == crowdFavorite3ChampId ||
            champId == crowdFavorite4ChampId ||
            champId == crowdFavorite5ChampId;

        private static bool isTeammateOnChampion(LCU.Types.LolChampSelectSessionV1 currentChampSelect, string champIdStr)
        {
            if (!int.TryParse(champIdStr, out int champId) || champId <= 0)
            {
                return false;
            }

            return currentChampSelect.MyTeam.Any(p =>
                p.CellId != currentChampSelect.LocalPlayerCellId &&
                (p.ChampionId == champId || p.ChampionPickIntent == champId));
        }

        /// <summary>
        /// Checks whether a champion can no longer be picked, because it was banned or another player locked it in
        /// </summary>
        internal static bool isChampionTaken(LCU.Types.LolChampSelectSessionV1 currentChampSelect, int champId)
        {
            if (currentChampSelect.Actions == null)
            {
                return false;
            }

            return currentChampSelect.Actions
                .SelectMany(list => list.AsArray())
                .Where(act => (bool?)act["completed"] == true && (int?)act["championId"] == champId)
                .Any(act => (string)act["type"] == "ban"
                    || ((string)act["type"] == "pick"
                        && currentChampSelect.AllowDuplicatePicks == false
                        && (int?)act["actorCellId"] != currentChampSelect.LocalPlayerCellId));
        }

        private static void handlePickAction(int actId, int championId, bool ActIsInProgress, LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            if (isPickLeftToPlayer())
            {
                return;
            }

            // With bravery on, it is locked in again for as long as League still waits for the pick
            bool usesBravery = isArena && ActIsInProgress && SettingsStore.Current.Bravery.Value;
            if (usesBravery && champState == ChampState.Picked)
            {
                champState = ChampState.NotLocked;
            }

            // Check if the hover gets cleared (by either a ban or teammate taking it)
            if (championId == 0 && champState == ChampState.NotLocked)
            {
                champState = ChampState.NotPicked;
            }

            if (champState == ChampState.NotPicked && ShouldHoverChampion(currentChampSelect))
            {
                if (isArena)
                {
                    string[] favorites = {
                        SettingsStore.Current.CrowdFavourites[0].Id,
                        SettingsStore.Current.CrowdFavourites[1].Id,
                        SettingsStore.Current.CrowdFavourites[2].Id,
                        SettingsStore.Current.CrowdFavourites[3].Id,
                        SettingsStore.Current.CrowdFavourites[4].Id
                    };

                    foreach (var favIdStr in favorites)
                    {
                        if (champState == ChampState.NotPicked && int.TryParse(favIdStr, out int favId) && isInCrowdFavoriteChamps(favIdStr))
                        {
                            hoverChampion(actId, favId, "pick");
                            if (champState == ChampState.NotLocked) championId = favId; // assign only if hover succeeded
                        }
                    }

                    // In arena mode runes and spells are disabled, so mark them as picked
                    pickedSpells = true;
                }

                if (champState == ChampState.NotPicked && championId != -3)  //TODO: -3 is what???
                {
                    foreach (var pick in picks)
                    {
                        int champId = ParseId(pick.Champion.Id);
                        if (champId <= 0)
                        {
                            continue;
                        }

                        // The client reports success for hovering a banned champion, but doesn't apply it
                        if (isChampionTaken(currentChampSelect, champId))
                        {
                            Log.Info("Champion {0} is banned or already picked, skipping", champId);
                            continue;
                        }

                        hoverChampion(actId, champId, "pick");
                        if (champState == ChampState.NotLocked)
                        {
                            championId = champId;
                            usePick(pick);
                            break;
                        }
                    }
                }
            }

            if (ActIsInProgress == true)
            {
                if (Log.IsTraceEnabled)
                    Log.Trace($"ActIsInProgress: {ActIsInProgress} | champState: {champState}, championId: {championId}");

                if (usesBravery && champState == ChampState.NotPicked)
                {
                    hoverChampion(actId, -3, "pick");
                    if (champState == ChampState.NotLocked) championId = -3;
                }

                // Nothing to lock in if no champion could be hovered
                if (champState != ChampState.Picked && championId != 0)
                {
                    checkLockDelay(actId, championId, currentChampSelect, "pick");
                }
            }
        }

        /// <summary>The first ban that can be used, or null if there is none.</summary>
        private static Choice chooseBan(LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
        {
            return bans.FirstOrDefault(ban => ban.IsSelected && isBanUsable(currentChampSelect, ban));
        }

        /// <summary>Whether it isn't banned already, and no teammate picked it or intends to.</summary>
        private static bool isBanUsable(LCU.Types.LolChampSelectSessionV1 currentChampSelect, Choice ban)
        {
            // Banning no one, which is id -1, is always possible
            int champId = ParseId(ban.Id);
            return champId <= 0
                || (isTeammateOnChampion(currentChampSelect, ban.Id) == false && isChampionTaken(currentChampSelect, champId) == false);
        }

        private static void handleBanAction(int actId, int championId, bool ActIsInProgress, LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
        {
            // make sure it's my turn to ban and that it is not the planning phase anymore
            if (banState == BanState.Picked || isBanLeftToPlayer() || ActIsInProgress == false || currentChampSelect.Timer.Phase == "PLANNING")
            {
                return;
            }

            // The hovered ban got banned, or a teammate wants it now. One that isn't in the list is the player's choice.
            Choice hoveredBan = bans.FirstOrDefault(ban => championId > 0 && ParseId(ban.Id) == championId);
            if (hoveredBan != null && isBanUsable(currentChampSelect, hoveredBan) == false)
            {
                championId = 0;
            }

            // Without a usable one, the ban is left to the player
            Choice nextBan = chooseBan(currentChampSelect, bans);

            // Ban none if the setting is disabled. This is the only time that no champion, which is id 0, is locked in.
            bool dontBanCrowd = isArena && SettingsStore.Current.BanCrowdFavourite.Value && nextBan != null && isInCrowdFavoriteChamps(nextBan.Id);

            // Check if the hover got cleared
            if (championId == 0 && dontBanCrowd == false) banState = BanState.NotPicked;

            // Check if enough time has passed since planning phase has started
            long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            if (banState == BanState.NotPicked && nextBan != null && currentTime - SettingsStore.Current.BanHoverDelaySeconds.Value * 1000L >= champSelectStart)
            {
                int banTargetId = dontBanCrowd ? 0 : ParseId(nextBan.Id);
                hoverChampion(actId, banTargetId, "ban");
                if (banState == BanState.NotLocked)
                {
                    // The session is from before the hover
                    championId = banTargetId;
                }
            }

            bool isHovered = championId != 0 || (dontBanCrowd && banState == BanState.NotLocked);
            if (isHovered == false)
            {
                return;
            }

            checkLockDelay(actId, championId, currentChampSelect, "ban");
        }

        private static void hoverChampion(int actId, int currentChampId, string actType)
        {
            if (LeagueClients.Current.HoverChampion(actId, currentChampId))
            {
                if (actType == "pick")
                {
                    champState = ChampState.NotLocked;
                }
                else if (actType == "ban")
                {
                    banState = BanState.NotLocked;
                }
            }
        }

        private static void handleRunes()
        {
            if (runeAttemptsLeft == 0 || activePick == null)
            {
                return;
            }

            if (RecommendedRunes.IsRecommended(activePick.Runes) && isArena == false)
            {
                Log.Info("handleRunes: recommended={0}", activePick.Runes.Name);
                runeAttemptsLeft = RecommendedRunes.Apply(activePick) ? 0 : runeAttemptsLeft - 1;
                return;
            }

            runeAttemptsLeft = 0;
            int runesId = ParseId(activePick.Runes.Id);
            if (runesId > 0)
            {
                Log.Info("handleRunes: runesId={0}", runesId);
                LeagueClients.Current.SelectRunePage(runesId);
            }
        }

        private static void lockChampion(int actId, int championId, string actType)
        {
            Log.Info("lockChampion: championId={0} actType={1}", championId, actType);
            if (LeagueClients.Current.LockChampion(actId, championId))
            {
                if (actType == "pick")
                {
                    champState = ChampState.Picked;
                }
                else if (actType == "ban")
                {
                    banState = BanState.Picked;
                }
            }
        }

        private static void checkLockDelay(int actId, int championId, LCU.Types.LolChampSelectSessionV1 currentChampSelect, string actType)
        {
            IntSetting startDelay = actType == "pick" ? SettingsStore.Current.PickLockDelayStartSeconds : SettingsStore.Current.BanLockDelayStartSeconds;
            if (startDelay.Is("instant"))
            {
                lockChampion(actId, championId, actType);
                return;
            }

            var timer = currentChampSelect.Timer;

            // The client only updates its timer when something happens in champ select,
            // so add the time that has passed since we first saw the current values
            string snapshot = $"{currentChampSelect.ChatDetails?.MultiUserChatId}|{actId}|{timer.Phase}|{timer.TotalTimeInPhase}|{timer.AdjustedTimeLeftInPhase}";
            long sinceUpdate = lockTimer.MillisecondsSinceChange(snapshot, Environment.TickCount64);

            long remaining = timer.AdjustedTimeLeftInPhase - sinceUpdate;
            long elapsed = timer.TotalTimeInPhase - remaining;

            IntSetting endDelay = actType == "pick" ? SettingsStore.Current.PickLockDelayEndSeconds : SettingsStore.Current.BanLockDelayEndSeconds;
            bool isStartDelayOver = startDelay.Is("never") == false && elapsed >= startDelay.Value * 1000L;

            if (remaining <= endDelay.Value * 1000L || isStartDelayOver)
            {
                Log.Debug("Lock delay reached: actType={0} elapsed={1} remaining={2} sinceUpdate={3}", actType, elapsed, remaining, sinceUpdate);
                lockChampion(actId, championId, actType);
            }
        }

        private static void handlePickOrderSwap()
        {
            // Return if we already locked in, if the player picks, or if the setting is off
            if (SettingsStore.Current.AutoPickOrderTrade.Value == false || champState == ChampState.Picked || isPickLeftToPlayer())
            {
                return;
            }

            // Get ongoing swap data
            var swapResp = LeagueClients.Current.GetOngoingSwap();
            if (swapResp.IsSuccess)
            {
                var swap = swapResp.Value;

                // If the swap was called by local player, return
                if (swap.InitiatedByLocalPlayer == true)
                {
                    return;
                }
                // Get action ID
                int? swapId = swap.Id;
                if (swapId == null)
                {
                    return;
                }

                // Swap pick order
                LeagueClients.Current.AcceptSwap(swapId.Value);
                LeagueClients.Current.ClearSwap(swapId.Value);
            }
        }

        private static int ParseId(string value)
        {
            return int.TryParse(value, out int result) ? result : 0;
        }
    }
}

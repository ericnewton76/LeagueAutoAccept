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
    internal sealed class MainLogic
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        /// <summary>Whether the user paused everything that the app does in League. Not saved, so the app always starts unpaused.</summary>
        internal bool isPaused = false;

        /// <summary>Raised on the thread that noticed it, which is never the UI thread.</summary>
        internal event Action PhaseChanged;

        internal bool isClientOpen => phase != null;

        /// <summary>The game phase as League names it, or empty while it isn't known or League is closed.</summary>
        internal string currentPhase => phase ?? "";

        private readonly ILeagueClient league;
        // Set when something changed in League, to poll now instead of later
        private readonly PollSignal leagueChanged;
        private readonly Action<int> sleep;

        private readonly object phaseLock = new();
        // Empty while it isn't known, and null while League is closed
        private string phase = null;

        private ChampState champState = ChampState.NotPicked;
        private BanState banState = BanState.NotPicked;
        private RuneState runeState = RuneState.Waiting;
        private SpellState spellState = SpellState.Waiting;
        private bool sentChatMessages = false;

        // Null until the first poll of a champ select
        private Role? currentRole = null;
        // The champion and role that the runes and spells are for, or null while no champion is locked in
        private (int ChampionId, Role Role)? loadoutKey = null;
        // Where those runes and spells come from
        private ChampionPick loadout = new ChampionPick();
        // How often to try to set the runes
        private const int RuneAttempts = 3;
        private int runeAttempts = 0;

        // Arena
        private bool isArena = false;
        private string crowdFavorite1ChampId = "";
        private string crowdFavorite2ChampId = "";
        private string crowdFavorite3ChampId = "";
        private string crowdFavorite4ChampId = "";
        private string crowdFavorite5ChampId = "";

        private long champSelectStart;
        private readonly StaleTimer lockTimer = new StaleTimer();
        private string lastChatRoom = "";

        private long queueStartTime;
        // When the current ready check was first seen, or null outside of one
        private long? readyCheckStart = null;
        private string lastPhase = "";
        private string lastLoggedProgress = "";

        /// <param name="leagueChanged">Set when something changed in League, to poll now instead of later.</param>
        /// <param name="sleep">Waits this many milliseconds. Tests replace it, so that they don't have to wait.</param>
        public MainLogic(ILeagueClient league, PollSignal leagueChanged, Action<int> sleep = null)
        {
            this.league = league;
            this.leagueChanged = leagueChanged;
            this.sleep = sleep ?? Thread.Sleep;
        }

        public void acceptQueue()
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
        internal int poll()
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
        private void forgetQueue()
        {
            lastPhase = "";
            readyCheckStart = null;
            // Kept during a champ select, and while the phase isn't known, to continue there without repeating anything
            if (currentPhase is not ("" or "ChampSelect"))
            {
                lastChatRoom = "";
            }
        }

        private ClientResult<LCU.Types.LolGameflowSessionV1> getGameflowSession()
        {
            var session = league.GetGameflowSession();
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
        private void loadQueuedRoles()
        {
            var member = league.GetLobby().Value?.LocalMember;
            Role? primary = RolePicks.ParseQueuedRole(member?.FirstPositionPreference);
            // With Fill, League doesn't ask for a second role
            Role? secondary = primary == Role.Any ? Role.Any : RolePicks.ParseQueuedRole(member?.SecondPositionPreference);
            if (primary != null && secondary != null)
            {
                SettingsStore.selectRoles(primary.Value, secondary.Value);
            }
        }

        /// <summary>From now on the app acts in League, unless it is paused.</summary>
        public void ClientOpened()
        {
            lock (phaseLock)
            {
                phase ??= "";
            }
        }

        public void ClientClosed() => changePhase(null);

        internal void setPhase(string newPhase) => changePhase(newPhase ?? "");

        /// <param name="newPhase">Null if League closed.</param>
        private void changePhase(string newPhase)
        {
            lock (phaseLock)
            {
                // A poll can end after League closed, and must not open it again
                if (isClientOpen == false)
                {
                    return;
                }

                string shownBefore = currentPhase;
                phase = newPhase;
                if (currentPhase == shownBefore)
                {
                    return;
                }
            }

            // Empty when League is closed or doesn't answer
            Log.Info("Phase={0}", string.IsNullOrEmpty(newPhase) ? "Unknown" : newPhase);
            PhaseChanged?.Invoke();
        }

        private void handleMatchmakingCancel()
        {
            if (SettingsStore.Current.CancelQueueAfterDodge.Value == false)
            {
                return;
            }
            if (lastChatRoom != "")
            {
                league.StopQueue();
                lastChatRoom = "";
            }
        }

        /// <returns>How many milliseconds to wait before the next poll, shorter if the accept delay ends before that.</returns>
        private int handleMatchmakingAccept()
        {
            const int longestWait = 1000;
            if (SettingsStore.Current.CancelQueueAfterDodge.Value && lastChatRoom != "")
            {
                league.DeclineReadyCheck();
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
            league.AcceptReadyCheck();
            return longestWait;
        }

        private void handleQueueRestart(string phase)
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
                    league.StopQueue();
                    league.StartQueue();
                    queueStartTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                }
            }
            lastPhase = phase;
        }


        /// <summary>Logs what is done in this champ select, but only when that changed since the last poll.</summary>
        private void logProgress()
        {
            string progress = $"champState={champState} banState={banState} runeState={runeState} spellState={spellState} sentChatMessages={sentChatMessages}";
            if (progress != lastLoggedProgress)
            {
                lastLoggedProgress = progress;
                Log.Debug(progress);
            }
        }

        /// <returns>Whether everything was done already.</returns>
        internal bool handleChampSelect(string gameMode)
        {
            // Get data for the current ongoing champ select
            var currentChampSelect = league.GetChampSelectSession();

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
                    currentRole = null;
                    loadoutKey = null;
                    sentChatMessages = false;
                    lastLoggedProgress = "";
                    champSelectStart = DateTimeOffset.Now.ToUnixTimeMilliseconds();

                    isArena = currentChampSelect.Value.QueueId == 1700; //1700=arena
                    // Arena has no runes, and its spells are fixed
                    runeState = isArena ? RuneState.Done : RuneState.Waiting;
                    spellState = isArena ? SpellState.Done : SpellState.Waiting;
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

                int championId = player?.ChampionId ?? 0;
                if (isPickLocked(currentChampSelect.Value, championId))
                {
                    // Also if the player locked it in
                    champState = ChampState.Picked;
                }
                var picks = RolePicks.For(SettingsStore.Current, role);
                handleLockedChampion(currentChampSelect.Value, picks, championId, role);

                bool isPickDone = champState == ChampState.Picked || isPickLeftToPlayer();
                bool isBanDone = banState == BanState.Picked || isBanLeftToPlayer();
                if (isPickDone && isBanDone && runeState == RuneState.Done && spellState == SpellState.Done && sentChatMessages)
                {
                    return true;
                }
                else
                {
                    // Get more needed data from the current champ select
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
                        var arenaCrowdFavorites = league.GetArenaCrowdFavourites();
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

                    handleRunes();

                    // Handle Summoner Spell selection
                    handleSpells(role, gameMode, player);
                }
            }
            return false;
        }

        /// <summary>Whether no champion is chosen for the role. Arena has more to choose from than the picks of the role.</summary>
        private bool isPickLeftToPlayer()
        {
            return isArena == false
                && RolePicks.For(SettingsStore.Current, currentRole ?? Role.Any).Any(pick => pick.Champion.IsSelected) == false;
        }

        /// <summary>Whether no ban is chosen for the role.</summary>
        private bool isBanLeftToPlayer()
        {
            return RolePicks.BansFor(SettingsStore.Current, currentRole ?? Role.Any).Any(ban => ban.IsSelected) == false;
        }

        /// <summary>Starts over with the picks and bans of another role, except for what is locked in already.</summary>
        private void handleRoleChange(Role role)
        {
            Log.Info("Role={0}", role);
            currentRole = role;
            if (champState != ChampState.Picked)
            {
                champState = ChampState.NotPicked;
            }
            if (banState != BanState.Picked)
            {
                banState = BanState.NotPicked;
            }
        }

        /// <summary>Whether there is anything to pick or ban, which isn't so in modes such as ARAM.</summary>
        private static bool hasActions(LCU.Types.LolChampSelectSessionV1 currentChampSelect) => currentChampSelect.Actions?.Count > 0;

        /// <summary>Whether the champion of the player is locked in, by the app or by the player.</summary>
        private static bool isPickLocked(LCU.Types.LolChampSelectSessionV1 currentChampSelect, int championId)
        {
            if (hasActions(currentChampSelect) == false || championId == 0)
            {
                return false;
            }

            var picks = currentChampSelect.Actions
                .SelectMany(list => list.AsArray())
                .Where(act => (string)act["type"] == "pick" && (int?)act["actorCellId"] == currentChampSelect.LocalPlayerCellId)
                .ToList();
            bool isCompleted = picks.Count > 0 && picks.All(act => (bool?)act["completed"] == true);
            // Nobody can pick anymore in this phase, so also if the mode never completes the pick
            return isCompleted || currentChampSelect.Timer?.Phase == "FINALIZATION";
        }

        /// <summary>
        /// Lets this poll set the runes and spells once a champion is locked in, and again if the champion or the role
        /// is swapped after that. Modes without picking don't wait for a champion.
        /// </summary>
        private void handleLockedChampion(LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, int championId, Role role)
        {
            bool hasPicking = hasActions(currentChampSelect);
            bool isWaiting = hasPicking && (champState != ChampState.Picked || championId == 0);
            if (isArena || isWaiting || loadoutKey == (championId, role))
            {
                return;
            }

            loadoutKey = (championId, role);
            loadout = chooseLoadout(picks, championId, hasPicking);
            runeAttempts = 0;
            // Not even Smite, in a role that the player didn't queue for and has nothing chosen for
            bool isLeftToPlayer = RolePicks.IsLeftToPlayer(SettingsStore.Current, role);
            runeState = isLeftToPlayer ? RuneState.Done : RuneState.NotSet;
            spellState = isLeftToPlayer ? SpellState.Done : SpellState.NotSet;
        }

        /// <summary>The pick with the runes and spells for a champion, also if the app didn't choose it.</summary>
        /// <returns>An empty one if nothing is chosen for it, which leaves the runes and spells to the player.</returns>
        private static ChampionPick chooseLoadout(IReadOnlyList<ChampionPick> picks, int championId, bool hasPicking)
        {
            var pick = championId > 0 ? picks.FirstOrDefault(candidate => ParseId(candidate.Champion.Id) == championId) : null;
            pick ??= RolePicks.WithoutChampion(picks);
            if (hasPicking == false && RolePicks.IsEmpty(pick) && picks.Count > 0)
            {
                // Modes without picking, such as ARAM, only use the spells
                return new ChampionPick { Spell1 = picks[0].Spell1, Spell2 = picks[0].Spell2 };
            }
            return pick;
        }

        private void handleSpells(Role role, string gameMode, LCU.Types.MyTeam player)
        {
            if (spellState != SpellState.NotSet)
            {
                return;
            }

            int wanted1 = ParseId(loadout.Spell1.Id);
            int wanted2 = ParseId(loadout.Spell2.Id);
            if (wanted1 == 0 && wanted2 == 0 && role != Role.Jungle)
            {
                spellState = SpellState.Done;
                return;
            }

            // Usually not loaded yet, unless preloading is on or the user opened a spell picker
            if (LeagueData.loadSpellsList(AppStatus.None) == false)
            {
                // Try again on the next poll
                return;
            }

            // Worked out with the ids of normal games, because the same spell can have another id in this mode
            wanted1 = normalIdIfAvailable(loadout.Spell1, gameMode);
            wanted2 = normalIdIfAvailable(loadout.Spell2, gameMode);
            bool needsSmite = role == Role.Jungle && LeagueData.spellIdForMode(ParseId(SummonerSpells.SmiteId), null, gameMode) != 0;
            var (current1, current2) = (player?.Spell1Id ?? 0, player?.Spell2Id ?? 0);
            var (normal1, normal2) = SummonerSpells.Resolve(wanted1, wanted2, LeagueData.normalSpellId(current1), LeagueData.normalSpellId(current2), needsSmite);
            int spell1 = idInMode(normal1, gameMode);
            int spell2 = idInMode(normal2, gameMode);
            if (spell1 == current1 && spell2 == current2)
            {
                spellState = SpellState.Done;
                return;
            }

            // Together, because League doesn't allow the same spell twice, not even between two requests
            Log.Info("handleSpells: spell1={0} spell2={1}", spell1, spell2);
            if (league.SelectSpells(spell1 > 0 ? (ulong)spell1 : null, spell2 > 0 ? (ulong)spell2 : null))
            {
                spellState = SpellState.Done;
            }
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

        private void handleChampSelectChat(string chatId)
        {
            if (string.IsNullOrEmpty(chatId) == false && league.HasChatRoom(chatId))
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

        private void handleChampSelectChatSendMsg(string chatId)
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
                    isSent = league.SendChatMessage(chatId, json);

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

        internal void handleChampSelectActions(LCU.Types.LolChampSelectSessionV1 currentChampSelect, int localPlayerCellId, IReadOnlyList<ChampionPick> picks, IReadOnlyList<Choice> bans)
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

        private bool ShouldHoverChampion(LCU.Types.LolChampSelectSessionV1 currentChampSelect)
        {
            // Hover champion when champ select starts
            string champSelectPhase = currentChampSelect.Timer.Phase;
            long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            IntSetting delay = SettingsStore.Current.PickHoverDelaySeconds;
            bool isDelayOver = delay.Is("never") == false && currentTime - delay.Value * 1000L >= champSelectStart;
            return isDelayOver
                   || champSelectPhase != "PLANNING";
        }

        private bool isInCrowdFavoriteChamps(string champId) =>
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

        private void handlePickAction(int actId, int championId, bool ActIsInProgress, LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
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

        private void handleBanAction(int actId, int championId, bool ActIsInProgress, LCU.Types.LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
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

        private void hoverChampion(int actId, int currentChampId, string actType)
        {
            if (league.HoverChampion(actId, currentChampId))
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

        private void handleRunes()
        {
            if (runeState != RuneState.NotSet)
            {
                return;
            }

            bool isSet;
            if (RecommendedRunes.IsRecommended(loadout.Runes))
            {
                Log.Info("handleRunes: recommended={0}", loadout.Runes.Name);
                isSet = RecommendedRunes.Apply(league, loadout);
            }
            else
            {
                int runesId = ParseId(loadout.Runes.Id);
                Log.Info("handleRunes: runesId={0}", runesId);
                isSet = runesId <= 0 || league.SelectRunePage(runesId);
            }

            runeAttempts++;
            if (isSet || runeAttempts == RuneAttempts)
            {
                runeState = RuneState.Done;
            }
        }

        private void lockChampion(int actId, int championId, string actType)
        {
            Log.Info("lockChampion: championId={0} actType={1}", championId, actType);
            if (league.LockChampion(actId, championId))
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

        private void checkLockDelay(int actId, int championId, LCU.Types.LolChampSelectSessionV1 currentChampSelect, string actType)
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

        private void handlePickOrderSwap()
        {
            // Return if we already locked in, if the player picks, or if the setting is off
            if (SettingsStore.Current.AutoPickOrderTrade.Value == false || champState == ChampState.Picked || isPickLeftToPlayer())
            {
                return;
            }

            // Get ongoing swap data
            var swapResp = league.GetOngoingSwap();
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
                league.AcceptSwap(swapId.Value);
                league.ClearSwap(swapId.Value);
            }
        }

        private static int ParseId(string value)
        {
            return int.TryParse(value, out int result) ? result : 0;
        }
    }
}

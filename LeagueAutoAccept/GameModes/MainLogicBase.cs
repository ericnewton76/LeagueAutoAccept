using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.GameModes
{
    /// <summary>
    /// One champ select, with what is the same in every game mode. <see cref="MainLogic"/> creates a new one for each
    /// champ select, so nothing that is remembered here has to be reset.
    /// </summary>
    internal abstract class MainLogicBase
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        protected readonly ILeagueClient league;
        private readonly Action<int> sleep;

        protected ChampState champState = ChampState.NotPicked;
        private BanState banState = BanState.NotPicked;
        private bool sentChatMessages = false;

        // Null until the first poll
        private Role? currentRole = null;

        // How often League may ignore a pick before the next one is used. Not once, because its answer can be a bit behind.
        private const int IgnoredHoversAllowed = 1;

        // A pick that League said it hovered, until the next poll shows whether it did. 0 for none.
        private int unconfirmedPick = 0;
        private readonly Dictionary<int, int> ignoredHovers = new();

        // How much of the ban phase the player gets to react when a teammate shows the champion to ban
        private const long TeammateBanWaitMilliseconds = 20000;

        // The ban that the app hovered last, or 0 if the player has hovered another one since
        private int appHoveredBan = 0;

        private readonly long champSelectStart = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        private readonly StaleTimer lockTimer = new StaleTimer();
        private string lastLoggedProgress = "";

        // Everything that is still to do, as this poll found it
        private readonly List<NextAction> upcoming = new();

        protected MainLogicBase(ILeagueClient league, Action<int> sleep)
        {
            this.league = league;
            this.sleep = sleep;
        }

        /// <summary>What the last poll left to do first, or null for nothing.</summary>
        public NextAction NextAction => upcoming.OrderBy(rank).ThenBy(action => action.DueAt ?? long.MaxValue).FirstOrDefault();

        /// <summary>What is done, for the log.</summary>
        protected virtual string Progress => $"champState={champState} banState={banState} sentChatMessages={sentChatMessages}";

        /// <summary>Whether the runes and spells are set, or there is nothing to set.</summary>
        protected virtual bool isLoadoutDone => true;

        /// <summary>Called on every poll, before anything is done.</summary>
        /// <param name="championId">The champion that the player has or hovers, or 0.</param>
        protected virtual void handleLockedChampion(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, int championId, Role role)
        {
        }

        /// <summary>Sets the runes and spells, in modes that have them.</summary>
        protected virtual void handleLoadout(Role role, string gameMode, MyTeam player)
        {
        }

        /// <summary>Hovers a champion when nothing else could be hovered and the player has to pick now.</summary>
        /// <returns>The hovered champion, or the given one if nothing changed.</returns>
        protected virtual int hoverLastResort(int actId, int championId) => championId;

        /// <summary>The champion that <see cref="hoverLastResort"/> would hover, or 0 for none.</summary>
        protected virtual int lastResort => 0;

        /// <summary>Whether to ban no one instead of this champion.</summary>
        protected virtual bool skipsBan(Choice ban) => false;

        /// <returns>Whether everything was done already.</returns>
        public bool handleChampSelect(LolChampSelectSessionV1 currentChampSelect, string gameMode)
        {
            logProgress();
            upcoming.Clear();

            var player = currentChampSelect.MyTeam?.FirstOrDefault(member => member.CellId == currentChampSelect.LocalPlayerCellId);
            Role role = RolePicks.ParseRole(player?.AssignedPosition);
            if (role != currentRole)
            {
                handleRoleChange(role);
            }

            int championId = player?.ChampionId ?? 0;
            confirmPick(currentChampSelect, player);
            if (isPickLocked(currentChampSelect, championId))
            {
                // Also if the player locked it in
                champState = ChampState.Picked;
            }
            var picks = RolePicks.For(SettingsStore.Current, role);
            handleLockedChampion(currentChampSelect, picks, championId, role);

            bool isPickDone = champState == ChampState.Picked || isPickLeftToPlayer();
            bool isBanDone = banState == BanState.Picked || isBanLeftToPlayer();
            if (isPickDone && isBanDone && isLoadoutDone && sentChatMessages)
            {
                return true;
            }

            if (SettingsStore.chatMessagesEnabled == false || SettingsStore.Current.ChatMessages.Count == 0)
            {
                sentChatMessages = true;
            }

            handleChampSelectActions(currentChampSelect, picks, RolePicks.BansFor(SettingsStore.Current, role));
            if (sentChatMessages == false)
            {
                handleChampSelectChat(currentChampSelect.ChatDetails?.MultiUserChatId);
            }
            handleLoadout(role, gameMode, player);
            return false;
        }

        /// <summary>What is the player's turn comes first, then what happens before a turn, and then the turns to come.</summary>
        private static int rank(NextAction action) => action.Kind switch
        {
            NextActionKind.HoverPick => 1,
            NextActionKind.BanOnTurn => 2,
            NextActionKind.PickOnTurn => 3,
            _ => 0
        };

        /// <param name="dueIn">In how many milliseconds, or null if that isn't known. 0 or less if it was tried and has to be repeated.</param>
        private void addUpcoming(NextActionKind kind, int championId = 0, long? dueIn = null)
        {
            upcoming.Add(new NextAction(kind, championId, championName(championId), dueIn > 0 ? Environment.TickCount64 + dueIn : null));
        }

        /// <returns>Null if it isn't known.</returns>
        private string championName(int championId)
        {
            if (championId <= 0)
            {
                return null;
            }

            AppSettings settings = SettingsStore.Current;
            Role role = currentRole ?? Role.Any;
            Choice chosen = RolePicks.For(settings, role).Select(pick => pick.Champion)
                .Concat(RolePicks.BansFor(settings, role))
                .Concat(settings.CrowdFavourites)
                .FirstOrDefault(choice => ParseId(choice.Id) == championId);
            if (chosen != null)
            {
                return chosen.Name;
            }

            // Something that the player hovers
            LeagueData.loadChampionsList(AppStatus.None);
            return LeagueData.champsSorted.FirstOrDefault(champion => ParseId(champion.id) == championId)?.name;
        }

        /// <summary>Logs what is done in this champ select, but only when that changed since the last poll.</summary>
        private void logProgress()
        {
            string progress = Progress;
            if (progress != lastLoggedProgress)
            {
                lastLoggedProgress = progress;
                Log.Debug(progress);
            }
        }

        /// <summary>Whether no champion is chosen for the role.</summary>
        protected virtual bool isPickLeftToPlayer()
        {
            return RolePicks.For(SettingsStore.Current, currentRole ?? Role.Any).Any(pick => pick.Champion.IsSelected) == false;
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
        protected static bool hasActions(LolChampSelectSessionV1 currentChampSelect) => currentChampSelect.Actions?.Count > 0;

        /// <summary>
        /// Checks whether League did what it said. For a champion that the player doesn't have, it reports success for
        /// hovering and locking in, but does neither.
        /// </summary>
        private void confirmPick(LolChampSelectSessionV1 currentChampSelect, MyTeam player)
        {
            if (unconfirmedPick == 0)
            {
                return;
            }

            int pick = unconfirmedPick;
            unconfirmedPick = 0;
            var action = ownPicks(currentChampSelect).FirstOrDefault(act => (bool?)act["completed"] != true);
            bool isIntended = currentChampSelect.Timer?.Phase == "PLANNING" && player?.ChampionPickIntent > 0;
            if (action == null || ((int?)action["championId"] ?? 0) != 0 || player?.ChampionId > 0 || isIntended)
            {
                ignoredHovers.Remove(pick);
                return;
            }

            ignoredHovers[pick] = ignoredHovers.GetValueOrDefault(pick) + 1;
            Log.Info("League ignored champion {0}, {1} time(s). Maybe the player doesn't have it.", pick, ignoredHovers[pick]);
            // Even if it said that it was locked in
            champState = ChampState.NotPicked;
        }

        private static IEnumerable<JsonNode> ownPicks(LolChampSelectSessionV1 currentChampSelect)
        {
            return (currentChampSelect.Actions ?? [])
                .SelectMany(list => list.AsArray())
                .Where(act => (string)act["type"] == "pick" && (int?)act["actorCellId"] == currentChampSelect.LocalPlayerCellId);
        }

        /// <summary>Whether the champion of the player is locked in, by the app or by the player.</summary>
        private static bool isPickLocked(LolChampSelectSessionV1 currentChampSelect, int championId)
        {
            if (hasActions(currentChampSelect) == false || championId == 0)
            {
                return false;
            }

            var picks = ownPicks(currentChampSelect).ToList();
            bool isCompleted = picks.Count > 0 && picks.All(act => (bool?)act["completed"] == true);
            // Nobody can pick anymore in this phase, so also if the mode never completes the pick
            return isCompleted || currentChampSelect.Timer?.Phase == "FINALIZATION";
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

                    var json = new LolChatConversationsMessagesV1 {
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

        protected virtual void handleChampSelectActions(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, IReadOnlyList<Choice> bans)
        {
            // This logic skips modes that aren't draft
            if (currentChampSelect.Actions == null || currentChampSelect.Actions.Count == 0) return;

            var actionsFlat = currentChampSelect.Actions.SelectMany(list => list.AsArray()); //flatten the weird two dimensional array

            foreach (var act in actionsFlat.Where(x => (int?)x["actorCellId"] == currentChampSelect.LocalPlayerCellId && (bool?)x["completed"] == false))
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

        /// <summary>How long until a delay is over that starts with champ select. 0 or less if it is over.</summary>
        private long millisecondsUntilOver(IntSetting delay)
        {
            return champSelectStart + delay.Value * 1000L - DateTimeOffset.Now.ToUnixTimeMilliseconds();
        }

        /// <returns>0 or less if it is time to hover the pick, or null if that is only after the planning phase.</returns>
        private long? millisecondsUntilPickHover(LolChampSelectSessionV1 currentChampSelect)
        {
            if (currentChampSelect.Timer.Phase != "PLANNING")
            {
                return 0;
            }

            IntSetting delay = SettingsStore.Current.PickHoverDelaySeconds;
            return delay.Is("never") ? null : millisecondsUntilOver(delay);
        }

        private static bool isTeammateOnChampion(LolChampSelectSessionV1 currentChampSelect, string champIdStr)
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
        internal static bool isChampionTaken(LolChampSelectSessionV1 currentChampSelect, int champId)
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

        protected virtual void handlePickAction(int actId, int championId, bool ActIsInProgress, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            if (isPickLeftToPlayer())
            {
                return;
            }

            // Check if the hover gets cleared (by either a ban or teammate taking it)
            if (championId == 0 && champState == ChampState.NotLocked)
            {
                champState = ChampState.NotPicked;
            }

            if (champState == ChampState.NotPicked && millisecondsUntilPickHover(currentChampSelect) <= 0)
            {
                championId = hoverPick(actId, championId, currentChampSelect, picks);
            }

            if (ActIsInProgress == true)
            {
                if (Log.IsTraceEnabled)
                    Log.Trace($"ActIsInProgress: {ActIsInProgress} | champState: {champState}, championId: {championId}");

                if (champState == ChampState.NotPicked)
                {
                    championId = hoverLastResort(actId, championId);
                }

                // Nothing to lock in if no champion could be hovered
                if (champState != ChampState.Picked && championId != 0)
                {
                    checkLockDelay(actId, championId, currentChampSelect, "pick");
                }
                else if (champState != ChampState.Picked)
                {
                    int refusedPick = nextPick(currentChampSelect, picks);
                    addUpcoming(refusedPick != 0 ? NextActionKind.HoverPick : NextActionKind.PlayerPicks, refusedPick);
                }
            }
            else if (champState != ChampState.Picked)
            {
                addUpcomingPick(championId, currentChampSelect, picks);
            }
        }

        /// <summary>Works out what happens with the pick before it is the player's turn, or else on that turn.</summary>
        /// <param name="championId">The champion that is hovered, or 0.</param>
        private void addUpcomingPick(int championId, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            if (champState == ChampState.NotPicked)
            {
                int pick = nextPick(currentChampSelect, picks);
                long? untilHover = millisecondsUntilPickHover(currentChampSelect);
                if (pick != 0 && untilHover != null)
                {
                    addUpcoming(NextActionKind.HoverPick, pick, untilHover);
                    return;
                }

                // These replace what the player hovers
                championId = pick != 0 ? pick : lastResort != 0 ? lastResort : championId;
            }

            if (championId != 0)
            {
                addUpcoming(NextActionKind.PickOnTurn, championId);
            }
        }

        /// <summary>The champion that <see cref="hoverPick"/> would try first, or 0 for none. Changes nothing in League.</summary>
        protected virtual int nextPick(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            return picks.Select(pick => ParseId(pick.Champion.Id))
                .FirstOrDefault(champId => champId > 0 && isChampionTaken(currentChampSelect, champId) == false && isIgnoredByLeague(champId) == false);
        }

        private bool isIgnoredByLeague(int champId) => ignoredHovers.GetValueOrDefault(champId) > IgnoredHoversAllowed;

        /// <summary>Hovers the first pick that isn't banned or taken, and that League doesn't ignore.</summary>
        /// <returns>The hovered champion, or the given one if nothing changed.</returns>
        protected virtual int hoverPick(int actId, int championId, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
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
                if (isIgnoredByLeague(champId))
                {
                    continue;
                }

                hoverChampion(actId, champId, "pick");
                if (champState == ChampState.NotLocked)
                {
                    unconfirmedPick = champId;
                    return champId;
                }
            }
            return championId;
        }

        /// <summary>The first ban that can be used, or null if there is none.</summary>
        private static Choice chooseBan(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
        {
            return bans.FirstOrDefault(ban => ban.IsSelected && isBanUsable(currentChampSelect, ban));
        }

        /// <summary>Whether it isn't banned already, and no teammate picked it or intends to.</summary>
        private static bool isBanUsable(LolChampSelectSessionV1 currentChampSelect, Choice ban)
        {
            // Banning no one, which is id -1, is always possible
            return isBanTaken(currentChampSelect, ban) == false && isTeammateOnChampion(currentChampSelect, ban.Id) == false;
        }

        private static bool isBanTaken(LolChampSelectSessionV1 currentChampSelect, Choice ban)
        {
            int champId = ParseId(ban.Id);
            return champId > 0 && isChampionTaken(currentChampSelect, champId);
        }

        /// <summary>Whether a teammate picked or shows the ban that would be used otherwise.</summary>
        private static bool isTeammateOnBan(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
        {
            Choice wantedBan = bans.FirstOrDefault(ban => ban.IsSelected && isBanTaken(currentChampSelect, ban) == false);
            return wantedBan != null && isTeammateOnChampion(currentChampSelect, wantedBan.Id);
        }

        /// <returns>0 or less if the player had enough time to react, or the ban has to be locked in now.</returns>
        private long millisecondsUntilTeammateWaitOver(int actId, LolChampSelectSessionV1 currentChampSelect)
        {
            var (elapsed, remaining) = phaseTimes(actId, currentChampSelect);
            long untilEndDelay = remaining - SettingsStore.Current.BanLockDelayEndSeconds.Value * 1000L;
            return Math.Min(TeammateBanWaitMilliseconds - elapsed, untilEndDelay);
        }

        private void handleBanAction(int actId, int championId, bool ActIsInProgress, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<Choice> bans)
        {
            if (banState == BanState.Picked || isBanLeftToPlayer())
            {
                return;
            }

            // Without a usable one, the ban is left to the player
            Choice nextBan = chooseBan(currentChampSelect, bans);

            // The only time that no champion, which is id 0, is locked in
            bool bansNoOne = nextBan != null && skipsBan(nextBan);
            int banTargetId = nextBan == null || bansNoOne ? 0 : ParseId(nextBan.Id);

            // make sure it's my turn to ban and that it is not the planning phase anymore
            if (ActIsInProgress == false || currentChampSelect.Timer.Phase == "PLANNING")
            {
                if (nextBan != null)
                {
                    addUpcoming(NextActionKind.BanOnTurn, banTargetId);
                }
                return;
            }

            bool isPlayersChoice = championId > 0 && championId != appHoveredBan;
            if (isPlayersChoice)
            {
                appHoveredBan = 0;
            }

            // The hovered ban got banned, or a teammate wants it now. The player may choose one that a teammate wants, and
            // one that isn't in the list is always the player's choice.
            Choice hoveredBan = bans.FirstOrDefault(ban => championId > 0 && ParseId(ban.Id) == championId);
            if (hoveredBan != null && (isPlayersChoice ? isBanTaken(currentChampSelect, hoveredBan) : isBanUsable(currentChampSelect, hoveredBan) == false))
            {
                championId = 0;
            }

            // Check if the hover got cleared
            if (championId == 0 && bansNoOne == false) banState = BanState.NotPicked;

            // Check if enough time has passed since planning phase has started
            long untilHover = millisecondsUntilOver(SettingsStore.Current.BanHoverDelaySeconds);

            // Before using the next ban, give the player time to choose one, or the teammate time to show something else
            long untilWaitOver = nextBan != null && isTeammateOnBan(currentChampSelect, bans) ? millisecondsUntilTeammateWaitOver(actId, currentChampSelect) : 0;
            if (untilWaitOver > 0)
            {
                waitForPlayer(actId, championId, currentChampSelect, banTargetId, untilHover, untilWaitOver);
                return;
            }

            if (banState == BanState.NotPicked && nextBan != null && untilHover <= 0)
            {
                hoverChampion(actId, banTargetId, "ban");
                if (banState == BanState.NotLocked)
                {
                    // The session is from before the hover
                    championId = banTargetId;
                }
            }

            if (banState == BanState.NotPicked && nextBan != null)
            {
                addUpcoming(NextActionKind.HoverBan, banTargetId, untilHover);
            }

            bool isHovered = championId != 0 || (bansNoOne && banState == BanState.NotLocked);
            if (isHovered == false)
            {
                if (nextBan == null)
                {
                    addUpcoming(NextActionKind.PlayerBans);
                }
                return;
            }

            checkLockDelay(actId, championId, currentChampSelect, "ban");
        }

        /// <summary>Leaves the ban alone for now. What the player hovers is only locked in after the wait.</summary>
        private void waitForPlayer(int actId, int championId, LolChampSelectSessionV1 currentChampSelect, int banTargetId, long untilHover, long untilWaitOver)
        {
            if (championId != 0)
            {
                // So that it isn't replaced after the wait
                banState = BanState.NotLocked;
                addUpcoming(NextActionKind.LockBan, championId, Math.Max(untilWaitOver, millisecondsUntilLock(actId, currentChampSelect, "ban")));
                return;
            }

            banState = BanState.NotPicked;
            addUpcoming(NextActionKind.HoverBan, banTargetId, Math.Max(untilWaitOver, untilHover));
        }

        protected void hoverChampion(int actId, int currentChampId, string actType)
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
                    appHoveredBan = currentChampId;
                }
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

        /// <summary>Locks in once the lock delay is over.</summary>
        private void checkLockDelay(int actId, int championId, LolChampSelectSessionV1 currentChampSelect, string actType)
        {
            long untilLock = millisecondsUntilLock(actId, currentChampSelect, actType);
            if (untilLock <= 0)
            {
                lockChampion(actId, championId, actType);
            }

            bool isPick = actType == "pick";
            bool isLocked = isPick ? champState == ChampState.Picked : banState == BanState.Picked;
            if (isLocked == false)
            {
                addUpcoming(isPick ? NextActionKind.LockPick : NextActionKind.LockBan, championId, untilLock);
            }
        }

        /// <returns>0 or less if it is time to lock in.</returns>
        private long millisecondsUntilLock(int actId, LolChampSelectSessionV1 currentChampSelect, string actType)
        {
            IntSetting startDelay = actType == "pick" ? SettingsStore.Current.PickLockDelayStartSeconds : SettingsStore.Current.BanLockDelayStartSeconds;
            if (startDelay.Is("instant"))
            {
                return 0;
            }

            var (elapsed, remaining) = phaseTimes(actId, currentChampSelect);

            IntSetting endDelay = actType == "pick" ? SettingsStore.Current.PickLockDelayEndSeconds : SettingsStore.Current.BanLockDelayEndSeconds;
            long untilEndDelay = remaining - endDelay.Value * 1000L;
            long untilStartDelay = startDelay.Is("never") ? long.MaxValue : startDelay.Value * 1000L - elapsed;

            long untilLock = Math.Min(untilEndDelay, untilStartDelay);
            if (untilLock <= 0)
            {
                Log.Debug("Lock delay reached: actType={0} elapsed={1} remaining={2}", actType, elapsed, remaining);
            }
            return untilLock;
        }

        /// <returns>The milliseconds since the phase started and until it ends.</returns>
        private (long Elapsed, long Remaining) phaseTimes(int actId, LolChampSelectSessionV1 currentChampSelect)
        {
            var timer = currentChampSelect.Timer;

            // The client only updates its timer when something happens in champ select,
            // so add the time that has passed since we first saw the current values
            string snapshot = $"{currentChampSelect.ChatDetails?.MultiUserChatId}|{actId}|{timer.Phase}|{timer.TotalTimeInPhase}|{timer.AdjustedTimeLeftInPhase}";
            long sinceUpdate = lockTimer.MillisecondsSinceChange(snapshot, Environment.TickCount64);

            long remaining = timer.AdjustedTimeLeftInPhase - sinceUpdate;
            return (timer.TotalTimeInPhase - remaining, remaining);
        }

        /// <summary>Accepts a pick order swap that another player started.</summary>
        public void handlePickOrderSwap()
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

        protected static int ParseId(string value)
        {
            return int.TryParse(value, out int result) ? result : 0;
        }
    }
}

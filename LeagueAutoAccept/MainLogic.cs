using System;
using LeagueAutoAccept.GameModes;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.Settings;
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

        /// <summary>Raised when the app is about to do something else, but not if only the time changed. Never on the UI thread.</summary>
        internal event Action NextActionChanged;

        internal bool isClientOpen => phase != null;

        /// <summary>The game phase as League names it, or empty while it isn't known or League is closed.</summary>
        internal string currentPhase => phase ?? "";

        /// <summary>What the app does next in League, or null if there is nothing. While it is paused, that is nothing.</summary>
        internal NextAction nextAction => isPaused || isClientOpen == false ? null : upcomingAction;

        private readonly ILeagueClient league;
        // Set when something changed in League, to poll now instead of later
        private readonly PollSignal leagueChanged;
        private readonly Action<int> sleep;

        private readonly object phaseLock = new();
        // Empty while it isn't known, and null while League is closed
        private string phase = null;

        // Set by the poll, and read by the UI thread
        private volatile NextAction upcomingAction = null;

        // The current or last champ select, by the rules of its game mode. Null before the first one.
        private MainLogicBase modeLogic = null;
        private string lastChatRoom = "";

        private long queueStartTime;
        // When the current ready check was first seen, or null outside of one
        private long? readyCheckStart = null;
        private string lastPhase = "";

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
                    setUpcomingAction(null);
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
                setUpcomingAction(null);
                return 2000;
            }

            var gameSessionResp = getGameflowSession();
            if (gameSessionResp.IsSuccess == false)
            {
                setUpcomingAction(null);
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
                    modeLogic?.handlePickOrderSwap();
                    // Not longer, because the hover and lock delays pass without any change in League
                    wait = isDone ? 2000 : (int)Math.Min(nextAction?.MillisecondsLeft ?? 1000, 1000);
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
            if (gameSession.Phase is not ("ChampSelect" or "ReadyCheck"))
            {
                setUpcomingAction(null);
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

        private void setUpcomingAction(NextAction action)
        {
            NextAction before = upcomingAction;
            upcomingAction = action;
            if (action == null ? before != null : action.IsSameAs(before) == false)
            {
                NextActionChanged?.Invoke();
            }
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
                setUpcomingAction(null);
                return longestWait;
            }

            // Checked on every poll instead of sleeping, so that a pause in the meantime still counts
            long currentTime = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            readyCheckStart ??= currentTime;
            long remaining = readyCheckStart.Value + SettingsStore.Current.AcceptDelaySeconds.Value * 1000L - currentTime;
            if (remaining > 0)
            {
                setUpcomingAction(new NextAction(NextActionKind.Accept, DueAt: Environment.TickCount64 + remaining));
                return (int)Math.Min(remaining, longestWait);
            }
            league.AcceptReadyCheck();
            setUpcomingAction(null);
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

        /// <summary>Leaves the champ select to the rules of its game mode, and starts over for a new one.</summary>
        /// <returns>Whether everything was done already.</returns>
        internal bool handleChampSelect(string gameMode)
        {
            var currentChampSelect = league.GetChampSelectSession();
            if (currentChampSelect.IsSuccess == false)
            {
                setUpcomingAction(null);
                return false;
            }

            string currentChatRoom = currentChampSelect.Value.ChatDetails?.MultiUserChatId ?? "";
            if (lastChatRoom != currentChatRoom || lastChatRoom == "")
            {
                // Also if someone dodged the last one
                modeLogic = createModeLogic(currentChampSelect.Value.QueueId);
                Log.Debug("New champ select: {0}. currentChatRoom={1} lastChatRoom={2}", modeLogic.GetType().Name, currentChatRoom, lastChatRoom);
                // In case the app was started after the lobby
                loadQueuedRoles();
            }
            lastChatRoom = currentChatRoom;
            bool isDone = modeLogic.handleChampSelect(currentChampSelect.Value, gameMode);
            setUpcomingAction(modeLogic.NextAction);
            return isDone;
        }

        private MainLogicBase createModeLogic(int queueId) => queueId switch
        {
            ArenaMainLogic.QueueId or ArenaMainLogic.LargeLobbyQueueId => new ArenaMainLogic(league, sleep),
            _ => new RankedMainLogic(league, sleep)
        };
    }
}

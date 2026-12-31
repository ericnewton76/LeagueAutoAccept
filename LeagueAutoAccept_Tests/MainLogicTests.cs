using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using LeagueAutoAccept;
using LeagueAutoAccept.GameModes;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Runs the real automation against a fake League client.</summary>
    [Collection("Static state")]
    public sealed class MainLogicTests : IDisposable
    {
        private const int Briar = 233;
        private const int Viego = 234;
        private const int Ahri = 103;
        private const int Lux = 99;

        private readonly ILeagueClient originalClient = LeagueClients.Current;
        private readonly FakeLeagueClient league = new();
        private readonly AppSettings settings = SettingsStore.Current;
        private readonly MainLogic mainLogic;

        public MainLogicTests()
        {
            LeagueClients.Current = league;
            mainLogic = league.CreateLogic();
            mainLogic.ClientOpened();
            LeagueData.clear();
            ResetSettings();

            settings.AcceptDelaySeconds.Value = 0;
            settings.BanHoverDelaySeconds.Value = 0;
            settings.ChatMessagesDelaySeconds.Value = 0;
            settings.PickHoverDelaySeconds.Choose("instant");
            // Used without an assigned role
            settings.PrimaryRole = Role.Top;
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            LeagueData.clear();
            ResetSettings();
        }

        private void ResetSettings()
        {
            var defaults = new AppSettings();
            foreach (FieldInfo field in typeof(AppSettings).GetFields().Where(field => field.IsLiteral == false && field.Name != nameof(AppSettings.Language)))
            {
                field.SetValue(settings, field.GetValue(defaults));
            }
        }

        private void Poll(int times = 1)
        {
            for (int i = 0; i < times; i++)
            {
                mainLogic.poll();
            }
        }

        private static Choice Chosen(int id) => new() { Name = "Name" + id, Id = id.ToString() };

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenRolesAreSelectedInTheLobby_ThenTheyAreRemembered(bool isPaused)
        {
            mainLogic.isPaused = isPaused;
            league.Phase = "Lobby";
            league.PrimaryRole = "UTILITY";
            league.SecondaryRole = "UNSELECTED";
            settings.PrimaryRole = null;
            Poll();
            Assert.Null(settings.PrimaryRole);

            league.SecondaryRole = "TOP";
            Poll();
            Assert.Equal((Role.Support, Role.Top), (settings.PrimaryRole, settings.SecondaryRole));

            // A mode without roles
            league.PrimaryRole = "UNSELECTED";
            league.SecondaryRole = "UNSELECTED";
            Poll();
            Assert.Equal((Role.Support, Role.Top), (settings.PrimaryRole, settings.SecondaryRole));

            league.PrimaryRole = "FILL";
            Poll();
            Assert.Equal((Role.Any, Role.Any), (settings.PrimaryRole, settings.SecondaryRole));
        }

        [Theory]
        [InlineData(false, new[] { "accept" })]
        [InlineData(true, new string[0])]
        public void WhenAGameIsFound_ThenItIsOnlyAcceptedWhileNotPaused(bool isPaused, string[] expected)
        {
            mainLogic.isPaused = isPaused;
            league.Phase = "ReadyCheck";
            Poll();
            Assert.Equal(expected, league.Actions);
        }

        [Fact]
        public void WhenAGameIsFound_ThenItIsOnlyAcceptedAfterTheDelay()
        {
            settings.AcceptDelaySeconds.Value = AppSettings.MaxAcceptDelaySeconds;
            league.Phase = "ReadyCheck";
            Poll();
            Assert.Equal(1000, mainLogic.poll());
            Assert.Empty(league.Actions);

            settings.AcceptDelaySeconds.Value = 0;
            Poll();
            Assert.Equal(new[] { "accept" }, league.Actions);
        }

        [Fact]
        public void WhenTheAcceptDelayIsAlmostOver_ThenTheNextPollIsWhenItEnds()
        {
            settings.AcceptDelaySeconds.Value = 1;
            league.Phase = "ReadyCheck";
            Poll();
            Thread.Sleep(100);
            Assert.InRange(mainLogic.poll(), 1, 950);
            Assert.Empty(league.Actions);
        }

        [Theory]
        [InlineData("Matchmaking", true, "stop")]
        [InlineData("ReadyCheck", true, "decline")]
        [InlineData("ReadyCheck", false, "accept")]
        public void WhenSomeoneDodges_ThenTheQueueIsOnlyLeftIfTheSettingIsOn(string phase, bool isOn, string expected)
        {
            settings.CancelQueueAfterDodge.Value = isOn;
            Poll();
            league.Actions.Clear();

            league.Phase = phase;
            Poll();
            Assert.Equal(new[] { expected }, league.Actions);

            // The next game is a normal one again
            league.Phase = "ReadyCheck";
            Poll();
            Assert.Equal(new[] { expected, "accept" }, league.Actions);
        }

        [Fact]
        public void WhenTheQueueTakesTooLong_ThenItIsRestarted()
        {
            settings.AutoRestartQueue.Value = true;
            settings.MaxQueueTimeSeconds.Value = 0;
            league.Phase = "Matchmaking";
            Poll();
            Assert.Empty(league.Actions);
            Poll();
            Assert.Equal(new[] { "stop", "start" }, league.Actions);
        }

        [Fact]
        public void WhenPausedInChampSelectAndResumedInTheNextQueue_ThenTheQueueIsNotCancelled()
        {
            settings.CancelQueueAfterDodge.Value = true;
            Poll();
            mainLogic.isPaused = true;
            Poll();
            league.Phase = "Matchmaking";
            Poll();
            league.Actions.Clear();

            mainLogic.isPaused = false;
            Poll();
            Assert.Empty(league.Actions);
            league.Phase = "ReadyCheck";
            Poll();
            Assert.Equal(new[] { "accept" }, league.Actions);
        }

        [Fact]
        public void WhenPausedAndResumedInTheQueue_ThenItsTimeStartsAgain()
        {
            settings.AutoRestartQueue.Value = true;
            settings.MaxQueueTimeSeconds.Value = 0;
            league.Phase = "Matchmaking";
            Poll();
            mainLogic.isPaused = true;
            Poll();
            mainLogic.isPaused = false;
            Poll();
            Assert.Empty(league.Actions);
            Poll();
            Assert.Equal(new[] { "stop", "start" }, league.Actions);
        }

        [Fact]
        public void WhenPausedAndResumedInTheSameChampSelect_ThenItContinuesWithoutRepeatingAnything()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.PickLockDelayStartSeconds.Choose("instant");
            settings.ChatMessages = new List<string> { "hi" };
            Poll(2);
            Assert.Contains("chat me hi", league.Actions);
            league.Actions.Clear();

            mainLogic.isPaused = true;
            league.IsPickTurn = true;
            Poll(2);
            Assert.Empty(league.Actions);

            mainLogic.isPaused = false;
            Poll(2);
            Assert.Equal(new[] { "lock 7 233" }, league.Actions);
        }

        [Fact]
        public void WhenTheChampionIsOnlyHovered_ThenItsRunesAndSpellsWaitUntilItIsLockedIn()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[0].Runes = Chosen(42);
            settings.TopPicks[0].Spell1 = Chosen(4);
            settings.PickLockDelayStartSeconds.Choose("instant");
            Poll(3);
            Assert.Equal(new[] { "hover 7 233" }, league.Actions);

            league.Actions.Clear();
            league.IsPickTurn = true;
            Poll(4);
            Assert.Equal(new[] { "lock 7 233", "runes 42", "spells 4 " }, league.Actions);
        }

        [Fact]
        public void WhenLeagueRefusesTheRunePage_ThenItIsTriedThreeTimes()
        {
            settings.TopPicks[0].Runes = Chosen(42);
            league.PickedChampion = Lux;
            league.IsPickLocked = true;
            league.Refused.Add("runes");
            Poll(5);
            Assert.Equal(new[] { "runes 42", "runes 42", "runes 42" }, league.Actions);
        }

        [Theory]
        [InlineData(1700)]
        [InlineData(1710)]
        public void WhenItIsArena_ThenNoRunesOrSpellsAreSet(int queueId)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[0].Runes = Chosen(42);
            settings.TopPicks[0].Spell1 = Chosen(4);
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.QueueId = queueId;
            league.IsPickTurn = true;
            Poll(4);
            Assert.Equal(new[] { "hover 7 233", "lock 7 233" }, league.Actions);
        }

        [Fact]
        public void WhenItIsMyTurn_ThenTheChampionIsLockedInOnce()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.IsPickTurn = true;
            Poll(3);
            Assert.Equal(new[] { "hover 7 233", "lock 7 233" }, league.Actions);
        }

        [Theory]
        [InlineData(20000, false)]
        [InlineData(900, true)]
        public void WhenTheLockDelayIsNever_ThenTheChampionIsLockedInAtTheEndOfTheTurn(int timeLeft, bool expected)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            league.IsPickTurn = true;
            league.TimeLeft = timeLeft;
            Poll();
            Assert.Equal(expected, league.IsPickLocked);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WhenTheTurnStarts_ThenTheChampionIsLockedInUnlessTheDelayIsNever(bool isNever)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.PickLockDelayStartSeconds.Choose(isNever ? "never" : "instant");
            league.IsPickTurn = true;
            Poll(2);
            Assert.Equal(isNever == false, league.IsPickLocked);
        }

        [Theory]
        [InlineData("instant", true)]
        [InlineData("never", false)]
        public void WhenMoreTimeIsLeftThanThePhaseLasts_ThenOnlyInstantLocksIn(string delay, bool expected)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.PickLockDelayStartSeconds.Choose(delay);
            league.IsPickTurn = true;
            league.TimeLeft = league.TotalTime + 5000;
            Poll(2);
            Assert.Equal(expected, league.IsPickLocked);
        }

        [Fact]
        public void WhenTheChampionIsBannedAfterItWasHovered_ThenTheBackupIsUsedWithItsRunes()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[1].Champion = Chosen(Viego);
            settings.TopPicks[1].Runes = Chosen(43);
            Poll();
            league.OtherBans.Add(Briar);
            league.PickedChampion = 0;
            Poll();
            league.IsPickLocked = true;
            Poll();
            Assert.Equal((Viego, 43), (league.PickedChampion, league.RunePage));
        }

        [Theory]
        [InlineData("jungle", Briar)]
        [InlineData("middle", Ahri)]
        [InlineData("utility", Lux)] // autofilled
        public void WhenARoleIsAssigned_ThenTheChampionOfThatRoleIsUsed(string position, int expected)
        {
            settings.JunglePicks[0].Champion = Chosen(Briar);
            settings.MiddlePicks[0].Champion = Chosen(Ahri);
            settings.SupportPicks[0].Champion = Chosen(Lux);
            settings.SecondaryRole = Role.Jungle;
            league.Position = position;
            Poll();
            Assert.Equal(expected, league.PickedChampion);
        }

        [Fact]
        public void WhenLeagueRefusesARequest_ThenItIsTriedAgain()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[0].Runes = Chosen(42);
            settings.TopPicks[0].Spell1 = Chosen(4);
            league.Refused.UnionWith(new[] { "hover", "spells" });
            Poll(2);
            Assert.Equal(new[] { "hover 7 233", "hover 7 233" }, league.Actions);

            league.Actions.Clear();
            league.Refused.Remove("hover");
            Poll();
            league.IsPickLocked = true;
            Poll(2);
            Assert.Equal(new[] { "hover 7 233", "runes 42", "spells 4 ", "spells 4 " }, league.Actions);

            league.Refused.Clear();
            Poll(2);
            Assert.Equal((Briar, 42, 4UL), (league.PickedChampion, league.RunePage, league.Spell1));
        }

        [Theory]
        [InlineData(0, Lux)]
        [InlineData(Lux, Ahri)]
        public void WhenItIsMyTurnToBan_ThenAChampionThatATeammateWantsIsNotBanned(int teammate, int expected)
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.TopBans[1] = Chosen(Ahri);
            league.TeammateChampion = teammate;
            league.IsBanTurn = true;
            Poll();
            league.TimeLeft = 900;
            Poll();
            Assert.Equal((expected, true), (league.BannedChampion, league.IsBanLocked));
        }

        [Theory]
        [InlineData(true, 20000)]
        [InlineData(false, 900)]
        public void WhenTheBanIsHoveredAndLockedInTheSamePoll_ThenTheChosenChampionIsLocked(bool isInstant, int timeLeft)
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.BanLockDelayStartSeconds.Choose(isInstant ? "instant" : "never");
            league.IsBanTurn = true;
            league.TimeLeft = timeLeft;
            Poll(2);
            Assert.Equal(new[] { "hover 6 99", "lock 6 99" }, league.Actions);
        }

        [Fact]
        public void WhenTheBanCannotBeHoveredYet_ThenNothingIsLocked()
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.BanLockDelayStartSeconds.Choose("instant");
            settings.BanHoverDelaySeconds.Value = 60;
            league.IsBanTurn = true;
            Poll(2);
            Assert.Empty(league.Actions);

            settings.BanHoverDelaySeconds.Value = 0;
            league.Refused.Add("hover");
            Poll();
            Assert.Equal(new[] { "hover 6 99" }, league.Actions);
        }

        [Fact]
        public void WhenTheHoveredBanIsCleared_ThenItIsHoveredAgain()
        {
            settings.TopBans[0] = Chosen(Lux);
            league.IsBanTurn = true;
            Poll();
            league.BannedChampion = 0;
            Poll();
            Assert.Equal(new[] { "hover 6 99", "hover 6 99" }, league.Actions);
        }

        [Fact]
        public void WhenATeammateWantsTheBanAndThereIsNoBackup_ThenTheBanIsLeftToThePlayer()
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.BanLockDelayStartSeconds.Choose("instant");
            league.TeammateChampion = Lux;
            league.IsBanTurn = true;
            Poll(2);
            Assert.Empty(league.Actions);

            league.BannedChampion = Ahri;
            Poll();
            Assert.Equal(new[] { "lock 6 103" }, league.Actions);
        }

        [Fact]
        public void WhenTheBanIsACrowdFavouriteInArena_ThenTheBanIsSkippedOnPurpose()
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.BanCrowdFavourite.Value = true;
            settings.BanLockDelayStartSeconds.Choose("instant");
            league.QueueId = 1700;
            league.CrowdFavourites = new[] { Lux };
            league.IsBanTurn = true;
            Poll(2);
            Assert.Equal(new[] { "hover 6 0", "lock 6 0" }, league.Actions.Where(action => action.Contains(" 6 ")));
        }

        [Fact]
        public void WhenChampSelectIsStillInPlanning_ThenNothingIsBanned()
        {
            settings.TopBans[0] = Chosen(Lux);
            league.IsBanTurn = true;
            league.ChampSelectPhase = "PLANNING";
            Poll(2);
            Assert.Empty(league.Actions);
        }

        [Theory]
        [InlineData(false, 1)]
        [InlineData(true, 0)]
        public void WhenThePickHoverDelayIsNever_ThenNothingIsHoveredUntilPlanningIsOver(bool isNever, int hoversInPlanning)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.PickHoverDelaySeconds.Choose(isNever ? "never" : "instant");
            league.ChampSelectPhase = "PLANNING";
            Poll(2);
            Assert.Equal(hoversInPlanning, league.Actions.Count);

            league.ChampSelectPhase = "BAN_PICK";
            Poll(2);
            Assert.Equal(new[] { "hover 7 233" }, league.Actions);
        }

        [Theory]
        [InlineData("CLASSIC", 4UL, 11UL)]
        [InlineData("ARAM", 4UL, 0UL)] // there is no Smite
        public void WhenSpellsAreChosen_ThenTheOnesOfTheGameModeAreSet(string gameMode, ulong spell1, ulong spell2)
        {
            settings.TopPicks[0].Spell1 = Chosen(4);
            settings.TopPicks[0].Spell2 = Chosen(11);
            league.GameMode = gameMode;
            league.HasActions = gameMode != "ARAM";
            league.PickedChampion = Lux;
            league.IsPickLocked = true;
            Poll(3);
            Assert.Equal((spell1, spell2), (league.Spell1, league.Spell2));
            Assert.Single(league.Actions);
        }

        [Fact]
        public void WhenTheChatRoomOpens_ThenEveryMessageIsSentOnce()
        {
            settings.ChatMessages = new List<string> { "hi", "jungle please" };
            league.IsChatRoomOpen = false;
            Poll();
            Assert.Empty(league.Actions);

            league.IsChatRoomOpen = true;
            Poll(3);
            Assert.Equal(new[] { "chat me hi", "chat me jungle please" }, league.Actions);
        }

        [Fact]
        public void WhenAMessageIsRefused_ThenItIsTriedThreeTimesInAPoll()
        {
            settings.ChatMessages = new List<string> { "hi" };
            league.Refused.Add("chat");
            Poll();
            Assert.Equal(3, league.Actions.Count);
        }

        [Theory]
        [InlineData(true, false, new[] { "swap 3", "clear 3" })]
        [InlineData(true, true, new string[0])]  // my own request
        [InlineData(false, false, new string[0])]
        public void WhenAPickOrderSwapIsOffered_ThenItIsOnlyAcceptedIfTheSettingIsOn(bool isOn, bool isMine, string[] expected)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            league.Refused.Add("hover");
            settings.AutoPickOrderTrade.Value = isOn;
            league.Swap = new LolChampSelectOngoingSwapV1(3, isMine);
            Poll();
            Assert.Equal(expected, league.Actions.Where(action => action.StartsWith("hover") == false));
        }

        [Theory]
        [InlineData(new[] { Lux, Ahri }, Ahri)]
        [InlineData(new[] { Lux }, -3)] // no favourite of mine, so bravery
        public void WhenItIsArena_ThenACrowdFavouriteIsPickedBeforeBravery(int[] crowdFavourites, int expected)
        {
            settings.CrowdFavourites[0] = Chosen(Viego);
            settings.CrowdFavourites[1] = Chosen(Ahri);
            settings.Bravery.Value = true;
            settings.PickLockDelayStartSeconds.Choose("instant");
            league.QueueId = 1700;
            league.CrowdFavourites = crowdFavourites;
            league.IsPickTurn = true;
            Poll(2);
            Assert.Equal((expected, true), (league.PickedChampion, league.IsPickLocked));
        }

        private void StartArena()
        {
            settings.PickLockDelayStartSeconds.Choose("instant");
            settings.BanLockDelayStartSeconds.Choose("instant");
            league.QueueId = 1700;
        }

        [Fact]
        public void WhenNoFavouriteIsACrowdFavouriteInArena_ThenThePicksOfTheRoleComeBeforeBravery()
        {
            settings.CrowdFavourites[0] = Chosen(Viego);
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[1].Champion = Chosen(Ahri);
            settings.Bravery.Value = true;
            StartArena();
            league.CrowdFavourites = new[] { Lux };
            league.OtherBans.Add(Briar);
            league.IsPickTurn = true;
            Poll();
            Assert.Equal(new[] { "hover 7 103", "lock 7 103" }, league.Actions);
        }

        [Fact]
        public void WhenLeagueStillWaitsForThePickInArena_ThenBraveryIsLockedInAgain()
        {
            settings.Bravery.Value = true;
            settings.TopBans[0] = Chosen(Lux); // not done, so the app keeps going
            StartArena();
            league.IsPickTurn = true;
            Poll();
            Assert.Equal(new[] { "hover 7 -3", "lock 7 -3" }, league.Actions);

            league.Actions.Clear();
            league.IsPickLocked = false;
            Poll();
            Assert.Equal(new[] { "lock 7 -3" }, league.Actions);
        }

        [Theory]
        [InlineData(true, Ahri)] // not a crowd favourite
        [InlineData(false, Lux)]
        public void WhenTheBanIsNoCrowdFavouriteOrTheSettingIsOffInArena_ThenItIsBanned(bool isOn, int ban)
        {
            settings.TopBans[0] = Chosen(ban);
            settings.BanCrowdFavourite.Value = isOn;
            StartArena();
            league.CrowdFavourites = new[] { Lux };
            league.IsBanTurn = true;
            Poll(2);
            Assert.Equal(new[] { $"hover 6 {ban}", $"lock 6 {ban}" }, league.Actions);
        }

        [Fact]
        public void WhenNothingIsChosenInArena_ThenThePickIsLeftToThePlayer()
        {
            StartArena();
            league.IsPickTurn = true;
            Poll(2);
            Assert.Empty(league.Actions);
        }

        [Theory]
        [InlineData(420, 1700)]
        [InlineData(1700, 420)]
        public void WhenTheNextChampSelectIsAnotherMode_ThenItStartsOverWithTheRulesOfThatMode(int firstQueue, int nextQueue)
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopPicks[0].Runes = Chosen(42);
            StartArena();
            league.IsPickTurn = true;
            foreach (int queue in new[] { firstQueue, nextQueue })
            {
                league.QueueId = queue;
                league.ChatRoom = "room " + queue;
                league.PickedChampion = 0;
                league.IsPickLocked = false;
                league.Actions.Clear();
                Poll(3);
                string[] picked = { "hover 7 233", "lock 7 233" };
                Assert.Equal(queue == 1700 ? picked : picked.Append("runes 42"), league.Actions);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenThePhaseChanges_ThenItIsKnownWhetherOrNotTheAppIsPaused(bool isPaused)
        {
            mainLogic.isPaused = isPaused;
            league.Phase = "Matchmaking";
            Poll();
            Assert.Equal("Matchmaking", mainLogic.currentPhase);

            league.IsClosed = true; // answers 404, as League does without a lobby
            Poll();
            Assert.Equal("None", mainLogic.currentPhase);
        }

        [Fact]
        public void WhenLeagueClosesDuringAPoll_ThenItStaysClosed()
        {
            league.Phase = "Lobby";
            Poll();
            league.Phase = "ReadyCheck";
            league.DuringQuery = mainLogic.ClientClosed;
            Poll();
            Assert.Equal((false, ""), (mainLogic.isClientOpen, mainLogic.currentPhase));

            league.Actions.Clear();
            Poll();
            Assert.Empty(league.Actions);

            league.DuringQuery = null;
            mainLogic.ClientOpened();
            Poll();
            Assert.Equal("ReadyCheck", mainLogic.currentPhase);
        }

        private (NextActionKind Kind, int ChampionId)? Next => mainLogic.nextAction == null ? null : (mainLogic.nextAction.Kind, mainLogic.nextAction.ChampionId);

        private void AssertDueIn(int minimum, int maximum) => Assert.InRange(mainLogic.nextAction.MillisecondsLeft.Value, minimum, maximum);

        [Fact]
        public void WhenAGameIsFound_ThenTheNextActionIsToAcceptItUntilThatIsDone()
        {
            settings.AcceptDelaySeconds.Value = 5;
            league.Phase = "ReadyCheck";
            Poll();
            Assert.Equal((NextActionKind.Accept, 0), Next);
            AssertDueIn(4000, 5000);

            settings.AcceptDelaySeconds.Value = 0;
            Poll();
            Assert.Null(Next);
        }

        [Fact]
        public void WhenChampSelectGoesOn_ThenTheNextActionFollowsThePickAndTheBan()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopBans[0] = Chosen(Lux);
            settings.PickHoverDelaySeconds.Value = 8;
            league.ChampSelectPhase = "PLANNING";
            Poll();
            Assert.Equal((NextActionKind.HoverPick, Briar), Next);
            Assert.Equal("Name" + Briar, mainLogic.nextAction.ChampionName);
            AssertDueIn(7000, 8000);
            // Looking ahead changes nothing in League
            Assert.Empty(league.Actions);

            settings.PickHoverDelaySeconds.Choose("instant");
            Poll();
            Assert.Equal((NextActionKind.BanOnTurn, Lux), Next);

            league.ChampSelectPhase = "BAN_PICK";
            league.IsBanTurn = true;
            Poll();
            Assert.Equal((NextActionKind.LockBan, Lux), Next);
            // 20 seconds are left, and it locks in 1 second before the end
            AssertDueIn(18000, 19000);

            league.TimeLeft = 900;
            Poll();
            Assert.True(league.IsBanLocked);
            Assert.Equal((NextActionKind.PickOnTurn, Briar), Next);

            league.TimeLeft = 20000;
            league.IsPickTurn = true;
            Poll();
            Assert.Equal((NextActionKind.LockPick, Briar), Next);
            AssertDueIn(18000, 19000);

            league.TimeLeft = 900;
            Poll();
            Assert.True(league.IsPickLocked);
            Assert.Null(Next);
        }

        [Fact]
        public void WhenTheBanHoverDelayIsNotOver_ThenHoveringTheBanIsNext()
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.BanHoverDelaySeconds.Value = 5;
            league.IsBanTurn = true;
            Poll();
            Assert.Equal((NextActionKind.HoverBan, Lux), Next);
            AssertDueIn(4000, 5000);
            Assert.Empty(league.Actions);
        }

        [Fact]
        public void WhenTheNextActionIsAlmostDue_ThenTheNextPollIsWhenItHappens()
        {
            settings.TopBans[0] = Chosen(Lux);
            league.IsBanTurn = true;
            league.TimeLeft = 1500;
            Assert.InRange(mainLogic.poll(), 1, 500);
            Assert.False(league.IsBanLocked);
        }

        [Fact]
        public void WhenLeagueRefusesTheNextAction_ThenItIsNotRepeatedAtOnce()
        {
            settings.TopBans[0] = Chosen(Lux);
            league.Refused.Add("hover");
            league.IsBanTurn = true;
            Assert.Equal(1000, mainLogic.poll());
            Assert.Equal((NextActionKind.HoverBan, Lux), Next);
        }

        [Fact]
        public void WhenTheNextBanIsNoLongerUsable_ThenTheSecondOneIsNextAndThenThePlayer()
        {
            settings.TopBans[0] = Chosen(Lux);
            settings.TopBans[1] = Chosen(Ahri);
            Poll();
            Assert.Equal((NextActionKind.BanOnTurn, Lux), Next);

            league.TeammateChampion = Lux;
            Poll();
            Assert.Equal((NextActionKind.BanOnTurn, Ahri), Next);

            league.OtherBans.Add(Ahri);
            Poll();
            Assert.Null(Next);
            league.IsBanTurn = true;
            Poll();
            Assert.Equal((NextActionKind.PlayerBans, 0), Next);
        }

        [Fact]
        public void WhenNoPickIsUsable_ThenThePlayerPicksOrTheirHoverIsLockedIn()
        {
            settings.TopPicks[0].Champion = Chosen(Briar);
            league.OtherBans.Add(Briar);
            league.IsPickTurn = true;
            Poll();
            Assert.Equal((NextActionKind.PlayerPicks, 0), Next);

            league.PickedChampion = Viego;
            Poll();
            Assert.Equal((NextActionKind.LockPick, Viego), Next);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WhenPausedOrLeagueCloses_ThenThereIsNoNextAction(bool isPaused)
        {
            settings.TopBans[0] = Chosen(Lux);
            league.IsBanTurn = true;
            Poll();
            Assert.NotNull(Next);

            if (isPaused)
            {
                mainLogic.isPaused = true;
            }
            else
            {
                mainLogic.ClientClosed();
            }
            Assert.Null(Next);
        }

        [Fact]
        public void WhenOnlyTheTimeOfTheNextActionChanges_ThenNothingIsRaised()
        {
            int raised = 0;
            mainLogic.NextActionChanged += () => raised++;
            settings.TopBans[0] = Chosen(Lux);
            league.IsBanTurn = true;
            Poll();
            league.TimeLeft = 15000;
            Poll();
            Assert.Equal(1, raised);

            league.Phase = "Lobby";
            Poll();
            Assert.Equal((2, null), (raised, Next));
        }

        [Fact]
        public void WhenItIsArena_ThenTheNextActionKnowsFavouritesBraveryAndBanningNoOne()
        {
            StartArena();
            settings.Bravery.Value = true;
            settings.BanCrowdFavourite.Value = true;
            settings.CrowdFavourites[0] = Chosen(Lux);
            settings.TopPicks[0].Champion = Chosen(Briar);
            settings.TopBans[0] = Chosen(Lux);
            settings.PickHoverDelaySeconds.Value = 8;
            league.CrowdFavourites = new[] { Lux };
            league.ChampSelectPhase = "PLANNING";
            league.IsPickTurn = false;
            Poll();
            Assert.Equal((NextActionKind.HoverPick, Lux), Next);

            settings.PickHoverDelaySeconds.Choose("never");
            Poll();
            Assert.Equal((NextActionKind.BanOnTurn, 0), Next);

            settings.TopBans[0] = new Choice();
            settings.CrowdFavourites[0] = new Choice();
            settings.TopPicks[0].Champion = new Choice();
            Poll();
            Assert.Equal((NextActionKind.PickOnTurn, NextAction.Bravery), Next);
        }

        [Fact]
        public void WhenLeagueCloses_ThenNothingHappens()
        {
            league.IsClosed = true;
            Poll(2);
            Assert.Empty(league.Actions);
        }
    }
}

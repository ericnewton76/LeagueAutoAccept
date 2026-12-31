using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Threading.Tasks;
using LeagueAutoAccept;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class ClientLifecycleTests : IDisposable
    {
        private readonly List<string> events = new();
        private int? processId;
        private bool canRead = true;
        private bool failsToOpen;
        private int stillOpen;
        private readonly FakeUi ui = new();

        private readonly ILeagueClient originalClient = LeagueClients.Current;
        private readonly MainLogic mainLogic;
        private readonly string originalLanguage = SettingsStore.Current.Language;
        private readonly FakeLeagueClient league = new()
        {
            Champions = FakeLeagueClient.Read<LolChampionsInventoriesChampionsMinimalV1[]>("""
                [
                  { "id": -1, "name": "None" },
                  { "id": 233, "name": "Briar", "ownership": { "owned": true } },
                  { "id": 103, "name": "Ahri", "freeToPlay": true, "ownership": { "owned": false } },
                  { "id": 99, "name": "Lux", "ownership": { "owned": false } }
                ]
                """),
            RunePages = FakeLeagueClient.Read<LolPerksPagesV1[]>("""
                [
                    { "id": 42, "name": "Lethal", "isValid": true, "isEditable": true },
                    { "id": 43, "name": "Broken", "isValid": false, "isEditable": true },
                    { "id": 50, "name": "Made by League", "isValid": true, "isEditable": false },
                    { "id": 44, "name": "Temporary", "isValid": true, "isEditable": true, "isTemporary": true }
                ]
                """)
        };

        public ClientLifecycleTests()
        {
            Assert.False(SettingsStore.saveSettings);
            Strings.LoadLanguages();
            LeagueClients.Current = league;
            mainLogic = league.CreateLogic();
            LeagueData.clear();
        }

        public void Dispose()
        {
            LeagueClients.Current = originalClient;
            SettingsStore.Current.Language = originalLanguage;
            Strings.CurrentLanguage = "en";
            SettingsStore.Current.PreloadData.Value = false;
            LeagueData.clear();
            File.Delete(LeagueCache.FilePath);
        }

        private LeagueClientWatcher CreateWatcher() => new(
            () => processId,
            id => canRead ? new LcuConnection(id, 1, "") : null,
            connection =>
            {
                events.Add("opened " + connection.ProcessId);
                if (failsToOpen)
                {
                    throw new IOException();
                }
            },
            () => stillOpen++,
            () => events.Add("closed"));

        private ClientLifecycle CreateLifecycle(FakeEventServer events = null)
        {
            events ??= new FakeEventServer { IsReachable = false };
            return new ClientLifecycle(new FakeServer().Connect(), new LcuEventListener(() => { }, events.Open, 1), mainLogic, ui);
        }

        private void Check(LeagueClientWatcher watcher, params string[] expected)
        {
            events.Clear();
            watcher.Check();
            Assert.Equal(expected, events);
        }

        [Fact]
        public void WhenLeagueOpensRestartsAndCloses_ThenEachIsReportedOnce()
        {
            LeagueClientWatcher watcher = CreateWatcher();
            Check(watcher, "closed");
            Check(watcher);
            processId = 1;
            Check(watcher, "opened 1");
            Assert.Equal(0, stillOpen);
            Check(watcher);
            Assert.Equal(1, stillOpen);
            processId = 2;
            Check(watcher, "closed", "opened 2");
            processId = null;
            Check(watcher, "closed");
            Check(watcher);
        }

        [Fact]
        public void WhenLeagueCannotBeReachedYet_ThenItIsTriedAgain()
        {
            LeagueClientWatcher watcher = CreateWatcher();
            processId = 1;
            canRead = false;
            Check(watcher, "closed");
            Check(watcher);
            canRead = true;
            Check(watcher, "opened 1");
        }

        [Fact]
        public void WhenOpeningFails_ThenTheWatcherSurvivesAndTriesAgain()
        {
            LeagueClientWatcher watcher = CreateWatcher();
            processId = 1;
            failsToOpen = true;
            Check(watcher, "closed", "opened 1");
            failsToOpen = false;
            Check(watcher, "closed", "opened 1");
            Check(watcher);
        }

        [Fact]
        public void WhenLeagueOpensAndCloses_ThenTheDataIsLoadedAndForgotten()
        {
            SettingsStore.Current.Language = null;
            SettingsStore.Current.PreloadData.Value = true;
            league.Locale = "pt_BR";
            var lifecycle = CreateLifecycle();

            lifecycle.Opened(new LcuConnection(1, 1, ""));
            Assert.True(LeagueData.loadRunesList(AppStatus.None));

            Assert.Equal(new[] { "opened" }, ui.Events);
            Assert.True(mainLogic.isClientOpen);
            Assert.Equal("pt_BR", Strings.CurrentLanguage);
            Assert.Equal(new[] { "Ahri True", "Briar True", "Lux False" }, LeagueData.champsSorted.Select(champion => $"{champion.name} {champion.free}"));
            Assert.Equal(new[] { "Lethal" }, LeagueData.runesList.Select(page => page.name));
            Assert.Equal(new[] { "4", "11", "14", "32" }, LeagueData.uniqueSpells().Select(spell => spell.id));

            lifecycle.Closed();

            Assert.Equal(new[] { "opened", "closed" }, ui.Events);
            Assert.False(mainLogic.isClientOpen);
            Assert.Empty(LeagueData.champsSorted);
            Assert.Empty(LeagueData.runesList);
            Assert.Empty(LeagueData.spellsSorted);
            Assert.Equal(0, LeagueData.currentSummonerId);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenLeagueCloses_ThenItsChampionsAndSpellsAreStillInTheCache(bool preloads)
        {
            SettingsStore.Current.PreloadData.Value = preloads;
            var lifecycle = CreateLifecycle();

            lifecycle.Opened(new LcuConnection(1, 1, ""));
            lifecycle.Closed();

            Assert.Equal(new[] { "opened", "closed" }, ui.Events);
            Assert.Equal(new[] { "Ahri 103", "Briar 233", "Lux 99" }, LeagueCache.LoadChampions().Select(champion => $"{champion.name} {champion.id}"));
            Assert.Equal(new[] { "4", "11", "14", "32" }, LeagueCache.LoadSpells().Select(spell => spell.id));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenLeagueCannotListTheChampionsYet_ThenTheyAreLoadedLater(bool preloads)
        {
            SettingsStore.Current.PreloadData.Value = preloads;
            var champions = league.Champions;
            league.Champions = null;
            var lifecycle = CreateLifecycle();
            lifecycle.Opened(new LcuConnection(1, 1, ""));
            lifecycle.StillOpen();
            Assert.Empty(LeagueData.champsSorted);

            league.Champions = champions;
            lifecycle.StillOpen();
            Assert.Equal(3, LeagueData.champsSorted.Count);
            Assert.Equal(3, LeagueCache.LoadChampions().Count);

            int queries = 0;
            league.DuringQuery = () => queries++;
            lifecycle.StillOpen();
            Assert.Equal(0, queries);
        }

        [Fact]
        public void WhenLeagueNeverListsTheChampions_ThenTheAppStopsAsking()
        {
            league.Champions = null;
            var lifecycle = CreateLifecycle();
            lifecycle.Opened(new LcuConnection(1, 1, ""));
            for (int i = 0; i < 20; i++)
            {
                lifecycle.StillOpen();
            }

            int queries = 0;
            league.DuringQuery = () => queries++;
            lifecycle.StillOpen();
            Assert.Equal(0, queries);
        }

        [Fact]
        public void WhenLeagueDoesNotListAnyChampions_ThenTheCacheKeepsTheOldOnes()
        {
            LeagueCache.SaveChampions(new[] { new LeagueItem { name = "Ahri", id = "103" } });
            league.Champions = Array.Empty<LolChampionsInventoriesChampionsMinimalV1>();

            CreateLifecycle().Opened(new LcuConnection(1, 1, ""));

            Assert.Equal("Ahri", Assert.Single(LeagueCache.LoadChampions()).name);
        }

        [Fact]
        public void WhenPreloadingFails_ThenTheUserIsToldBeforeTheAppContinues()
        {
            SettingsStore.Current.PreloadData.Value = true;
            league.Champions = null;

            CreateLifecycle().Opened(new LcuConnection(1, 1, ""));

            Assert.Equal(new[] { "message OK 3", "opened" }, ui.Events);
        }

        private sealed class FakeUi : IAppUi, IDisposable
        {
            public List<string> Events { get; } = new();

            public IDisposable ShowWhile(params string[] lines) => this;

            public DialogResult ShowMessage(IReadOnlyList<string> lines, MessageBoxButtons buttons, int? timeoutSeconds = null)
            {
                Events.Add($"message {buttons} {timeoutSeconds}");
                return DialogResult.OK;
            }

            public void ClientOpened() => Events.Add("opened");

            public void ClientClosed() => Events.Add("closed");

            public void Dispose()
            {
            }
        }

        [Theory]
        [InlineData("champions", 1)]
        [InlineData("champions", 2)]
        [InlineData("runes", 1)]
        [InlineData("runes", 2)]
        [InlineData("spells", 1)]
        [InlineData("chat", 1)]
        public void WhenLeagueClosesDuringALoad_ThenTheAnswerIsDiscarded(string list, int closesDuringQuery)
        {
            var lifecycle = CreateLifecycle();
            string chatId = LeagueData.currentChatId;
            int queries = 0;
            league.DuringQuery = () =>
            {
                queries++;
                if (queries == closesDuringQuery)
                {
                    lifecycle.Closed();
                }
            };

            bool isLoaded = list switch
            {
                "champions" => LeagueData.loadChampionsList(AppStatus.None),
                "runes" => LeagueData.loadRunesList(AppStatus.None),
                "spells" => LeagueData.loadSpellsList(AppStatus.None),
                _ => LeagueData.loadPlayerChatId()
            };

            Assert.False(isLoaded);
            Assert.Empty(LeagueData.champsSorted);
            Assert.Empty(LeagueData.runesList);
            Assert.Empty(LeagueData.spellsSorted);
            Assert.Equal(0, LeagueData.currentSummonerId);
            Assert.Equal(chatId, LeagueData.currentChatId);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenLeagueRestarts_ThenAPauseStaysAsItWas(bool isPaused)
        {
            mainLogic.isPaused = isPaused;
            var lifecycle = CreateLifecycle();
            lifecycle.Opened(new LcuConnection(1, 1, ""));
            lifecycle.Closed();
            lifecycle.Opened(new LcuConnection(2, 1, ""));
            Assert.Equal(isPaused, mainLogic.isPaused);
        }

        [Fact]
        public async Task WhenLeagueRestarts_ThenTheEventsOfTheNewOneAreUsed()
        {
            using var events = new FakeEventServer();
            ClientLifecycle lifecycle = CreateLifecycle(events);

            lifecycle.Opened(new LcuConnection(1, 1, ""));
            WebSocket first = await events.Accept();
            lifecycle.Closed();
            await FakeEventServer.WaitUntilGone(first);

            lifecycle.Opened(new LcuConnection(2, 1, ""));
            await events.Accept();
            Assert.Equal(new[] { 1, 2 }, events.ProcessIds);
            lifecycle.Closed();
        }

        [Fact]
        public void WhenALanguageWasChosen_ThenTheOneOfLeagueIsIgnored()
        {
            SettingsStore.Current.Language = "en";
            league.Locale = "pt_BR";
            CreateLifecycle().Opened(new LcuConnection(1, 1, ""));
            Assert.Equal("en", Strings.CurrentLanguage);
        }
    }
}

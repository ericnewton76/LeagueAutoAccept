using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class LcuTransportTests
    {
        private readonly FakeServer server = new();

        [Fact]
        public void WhenARequestIsSent_ThenItHasTheLoginAndTheBodyAsJson()
        {
            Assert.True(server.Connect().Send(HttpMethod.Patch, "some/path", new { championId = 233 }));

            Assert.Equal("PATCH https://127.0.0.1:1234/some/path {\"championId\":233}", Assert.Single(server.Requests));
            Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:secret")), server.Authorization);
        }

        [Theory]
        [InlineData("[1,2]", HttpStatusCode.OK, true)]
        [InlineData("[1,2]", HttpStatusCode.NotFound, false)]
        [InlineData("", HttpStatusCode.OK, false)]
        [InlineData("null", HttpStatusCode.OK, false)]
        [InlineData("{", HttpStatusCode.OK, false)]
        public void WhenLeagueAnswers_ThenOnlyAReadableValueIsASuccess(string content, HttpStatusCode status, bool expected)
        {
            server.Respond = _ => FakeServer.Json(content, status);

            ClientResult<int[]> result = server.Connect().Get<int[]>("path");

            Assert.Equal(expected, result.IsSuccess);
            Assert.Equal(expected, result.Value != null);
            Assert.Equal(status, result.Status);
        }

        [Fact]
        public void WhenLeagueDoesNotAnswerInTime_ThenTheRequestFails()
        {
            server.Respond = cancellation =>
            {
                cancellation.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
                cancellation.ThrowIfCancellationRequested();
                return FakeServer.Json("{}");
            };

            Assert.False(server.Connect(timeoutMilliseconds: 50).Send(HttpMethod.Post, "path"));
        }

        [Fact]
        public void WhenTheConnectionBreaks_ThenTheRequestFails()
        {
            server.Respond = _ => throw new HttpRequestException("refused");

            Assert.Null(server.Connect().Get<int[]>("path").Status);
        }

        [Fact]
        public void WhenThereIsNoConnection_ThenTheRequestFails()
        {
            LcuTransport transport = server.Connect();
            transport.Disconnect();

            Assert.False(transport.Send(HttpMethod.Post, "path"));
            Assert.Empty(server.Requests);
            Assert.True(server.IsDisposed);
        }

        [Theory]
        [InlineData(2, true, 2, true)]    // works the second time
        [InlineData(99, true, 5, false)]  // never works
        [InlineData(99, false, 1, false)] // League has closed
        public void WhenARequestIsRetried_ThenItStopsOnSuccessOrWhenThereIsNoPoint(int succeedsAt, bool isRunning, int requests, bool expected)
        {
            var pauses = new List<int>();
            server.Respond = _ => server.Requests.Count >= succeedsAt ? FakeServer.Json("[1]") : FakeServer.Json("", HttpStatusCode.NotFound);

            var result = server.Connect(() => isRunning, pauses.Add).GetWithRetry<int[]>("path");

            Assert.Equal(expected, result.IsSuccess);
            Assert.Equal(requests, server.Requests.Count);
            Assert.Equal(requests - 1, pauses.Count);
            Assert.All(pauses, pause => Assert.Equal(1000, pause));
        }

        [Fact]
        public async Task WhenLeagueRestartsDuringARequest_ThenThatRequestStillFinishes()
        {
            var next = new FakeServer();
            var servers = new Queue<FakeServer>(new[] { server, next });
            var transport = new LcuTransport(servers.Dequeue, () => true, _ => { }, TimeSpan.FromSeconds(30));
            transport.Connect(new LcuConnection(1, 1111, "a"));

            using var started = new ManualResetEventSlim();
            using var restarted = new ManualResetEventSlim();
            server.Respond = _ =>
            {
                started.Set();
                restarted.Wait(TimeSpan.FromSeconds(30));
                return FakeServer.Json("[1]");
            };

            var request = Task.Run(() => transport.Get<int[]>("path"));
            Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
            transport.Connect(new LcuConnection(2, 2222, "b"));
            Assert.False(server.IsDisposed);
            Assert.True(transport.Send(HttpMethod.Post, "other"));
            restarted.Set();

            Assert.True((await request).IsSuccess);
            Assert.True(server.IsDisposed);
            Assert.False(next.IsDisposed);
            Assert.Equal("POST https://127.0.0.1:2222/other", Assert.Single(next.Requests));
        }

        [Theory]
        [InlineData("\"C:/LeagueClientUx.exe\" \"--remoting-auth-token=a_B-9\" \"--app-port=52011\" --x", 52011, "a_B-9")]
        [InlineData("--app-port=\"52011\" --remoting-auth-token=abc", 52011, "abc")]
        public void WhenTheCommandLineHasTheLogin_ThenItIsRead(string commandLine, int port, string token)
        {
            LcuConnection connection = LeagueProcessLocator.Parse(7, commandLine);

            Assert.Equal(new LcuConnection(7, port, token), connection);
            Assert.DoesNotContain(token, connection.ToString());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("--app-port=52011")]
        [InlineData("--remoting-auth-token=abc")]
        public void WhenTheCommandLineIsIncomplete_ThenThereIsNoConnection(string commandLine)
        {
            Assert.Null(LeagueProcessLocator.Parse(7, commandLine));
        }
    }
}

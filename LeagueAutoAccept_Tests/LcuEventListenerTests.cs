using System;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public sealed class LcuEventListenerTests : IDisposable
    {
        private const string PhaseEvent = """[8,"OnJsonApiEvent_lol-gameflow_v1_gameflow-phase",{"data":"ReadyCheck","eventType":"Update","uri":"/lol-gameflow/v1/gameflow-phase"}]""";

        private static readonly LcuConnection League = new(1, 1234, "secret");

        private readonly FakeEventServer server = new();
        private readonly SemaphoreSlim changes = new(0);
        private readonly LcuEventListener listener;

        public LcuEventListenerTests()
        {
            listener = new LcuEventListener(() => changes.Release(), server.Open, 1);
        }

        public void Dispose()
        {
            listener.Disconnect();
            server.Dispose();
        }

        private async Task AssertChanged() => Assert.True(await changes.WaitAsync(TimeSpan.FromSeconds(10)));

        [Fact]
        public async Task WhenLeagueOpens_ThenTheAppSubscribesAndPollsOnce()
        {
            listener.Connect(League);
            WebSocket socket = await server.Accept();
            Assert.Equal("""[5,"OnJsonApiEvent_lol-gameflow_v1_gameflow-phase"]""", await server.Receive(socket));
            Assert.Equal("""[5,"OnJsonApiEvent_lol-champ-select_v1_session"]""", await server.Receive(socket));
            Assert.Equal("""[5,"OnJsonApiEvent_lol-champ-select_v1_ongoing-pick-order-swap"]""", await server.Receive(socket));
            await AssertChanged();
            Assert.Equal(0, changes.CurrentCount);
        }

        [Fact]
        public async Task WhenSomethingChanges_ThenOnlyThatIsReported()
        {
            listener.Connect(League);
            WebSocket socket = await server.Accept();
            await AssertChanged();

            await server.Send(socket, """[0,"session",1,"League"]""");
            await server.Send(socket, "");
            await server.Send(socket, "not JSON");
            await server.Send(socket, PhaseEvent, parts: 3);
            await AssertChanged();
            // Large messages come in many parts
            await server.Send(socket, PhaseEvent.Replace("ReadyCheck", new string('x', 100_000)), parts: 5);
            await AssertChanged();
            Assert.Equal(0, changes.CurrentCount);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WhenTheConnectionIsLost_ThenTheAppConnectsAgainAndPollsOnce(bool isClosedProperly)
        {
            listener.Connect(League);
            WebSocket socket = await server.Accept();
            await AssertChanged();

            if (isClosedProperly)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
            else
            {
                socket.Abort();
            }

            socket = await server.Accept();
            await AssertChanged();
            await server.Send(socket, PhaseEvent);
            await AssertChanged();
        }

        [Fact]
        public async Task WhenLeagueIsNotReadyYet_ThenTheAppKeepsTrying()
        {
            server.IsReachable = false;
            listener.Connect(League);
            Assert.False(await changes.WaitAsync(50));
            server.IsReachable = true;
            await server.Accept();
            await AssertChanged();
        }

        [Fact]
        public async Task WhenConnectingToLeague_ThenTheLoginIsSentOverASecureConnection()
        {
            using var key = RSA.Create();
            using X509Certificate2 unsafeCertificate = new CertificateRequest("CN=League", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
            // Windows can't use the key of a new certificate directly
            using X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12(unsafeCertificate.Export(X509ContentType.Pfx), null);
            using var league = new TcpListener(IPAddress.Loopback, 0);
            league.Start();
            var real = new LcuEventListener(() => changes.Release());
            try
            {
                real.Connect(new LcuConnection(1, ((IPEndPoint)league.LocalEndpoint).Port, "secret"));

                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                using TcpClient app = await league.AcceptTcpClientAsync(timeout.Token);
                using var stream = new SslStream(app.GetStream());
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, timeout.Token);
                var request = new StringBuilder();
                var buffer = new byte[4096];
                while (request.ToString().Contains("\r\n\r\n") == false)
                {
                    int count = await stream.ReadAsync(buffer, timeout.Token);
                    Assert.NotEqual(0, count);
                    request.Append(Encoding.ASCII.GetString(buffer, 0, count));
                }

                string[] headers = request.ToString().Split("\r\n");
                Assert.Contains("Authorization: Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:secret")), headers);
                Assert.Contains("Sec-WebSocket-Protocol: wamp", headers);

                string webSocketKey = headers.Single(header => header.StartsWith("Sec-WebSocket-Key: ")).Split(' ')[1];
                string answer = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(webSocketKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                    + $"Sec-WebSocket-Protocol: wamp\r\nSec-WebSocket-Accept: {answer}\r\n\r\n"), timeout.Token);
                await AssertChanged();
            }
            finally
            {
                real.Disconnect();
            }
        }

        [Theory]
        [InlineData(true, """[8,"topic",{"data":{},"eventType":"Create","uri":"/lol-champ-select/v1/session"}]""")]
        [InlineData(true, """[8,"topic",{"data":null,"eventType":"Delete","uri":"/lol-champ-select/v1/ongoing-pick-order-swap"}]""")]
        [InlineData(false, """[8,"topic",{"data":{},"eventType":"Update","uri":"/lol-champ-select/v1/session/longer"}]""")]
        [InlineData(false, """[3,"topic",{"uri":"/lol-champ-select/v1/session"}]""")]
        [InlineData(false, """[8,"topic",{"uri":5}]""")]
        [InlineData(false, """[8,"topic",{}]""")]
        [InlineData(false, """[8,"topic",null]""")]
        [InlineData(false, """["8","topic",{"uri":"/lol-champ-select/v1/session"}]""")]
        [InlineData(false, """[8]""")]
        [InlineData(false, """{}""")]
        [InlineData(false, "")]
        public void WhenAMessageArrives_ThenOnlyEventsForTheExactPathsCount(bool expected, string message)
        {
            Assert.Equal(expected, LcuEventListener.IsChange(Encoding.UTF8.GetBytes(message)));
        }
    }
}

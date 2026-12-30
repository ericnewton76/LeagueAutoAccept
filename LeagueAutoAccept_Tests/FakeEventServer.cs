using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Sends events instead of League, over real connections but without the login and the certificate.</summary>
    internal sealed class FakeEventServer : IDisposable
    {
        private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        private readonly Channel<WebSocket> accepted = Channel.CreateUnbounded<WebSocket>();

        /// <summary>The League process of every connection, in order.</summary>
        public ConcurrentQueue<int> ProcessIds { get; } = new();

        public bool IsReachable { get; set; } = true;

        /// <summary>Connects the app.</summary>
        public async Task<WebSocket> Open(LcuConnection connection, CancellationToken stop)
        {
            if (IsReachable == false)
            {
                throw new WebSocketException();
            }

            ProcessIds.Enqueue(connection.ProcessId);
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var app = new TcpClient();
            await app.ConnectAsync((IPEndPoint)listener.LocalEndpoint, stop);
            TcpClient server = await listener.AcceptTcpClientAsync(stop);
            await accepted.Writer.WriteAsync(WebSocket.CreateFromStream(server.GetStream(), new WebSocketCreationOptions { IsServer = true }), stop);
            return WebSocket.CreateFromStream(app.GetStream(), new WebSocketCreationOptions());
        }

        /// <summary>Waits for the app to connect.</summary>
        public async Task<WebSocket> Accept() => await accepted.Reader.ReadAsync(timeout.Token);

        public async Task<string> Receive(WebSocket socket)
        {
            var buffer = new byte[1000];
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, timeout.Token);
            return Encoding.UTF8.GetString(buffer, 0, result.Count);
        }

        /// <param name="parts">How many frames to split the message into.</param>
        public async Task Send(WebSocket socket, string message, int parts = 1)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            byte[][] frames = bytes.Length == 0 ? new[] { bytes } : bytes.Chunk((bytes.Length + parts - 1) / parts).ToArray();
            for (int i = 0; i < frames.Length; i++)
            {
                await socket.SendAsync(frames[i], WebSocketMessageType.Text, i == frames.Length - 1, timeout.Token);
            }
        }

        /// <summary>Waits until the app drops this connection.</summary>
        public static async Task WaitUntilGone(WebSocket socket)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var buffer = new byte[1000];
            try
            {
                while ((await socket.ReceiveAsync(buffer, timeout.Token)).MessageType != WebSocketMessageType.Close)
                {
                }
            }
            catch (WebSocketException)
            {
            }
        }

        public void Dispose() => timeout.Dispose();
    }
}

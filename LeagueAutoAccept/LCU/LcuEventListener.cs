using System;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LeagueAutoAccept.LCU
{
    /// <summary>
    /// Listens to the events of the League client, and reports that something changed but not what. The app also polls,
    /// so without a connection it only reacts later. Never throws, because League can close at any moment.
    /// </summary>
    internal sealed class LcuEventListener
    {
        private const string PhasePath = "/lol-gameflow/v1/gameflow-phase";

        // Not the ready check: it changes about twice a second, and the phase changes at the same moment
        private static readonly string[] Paths =
        {
            PhasePath,
            "/lol-champ-select/v1/session",
            "/lol-champ-select/v1/ongoing-pick-order-swap"
        };

        // The message types of WAMP 1.0
        private const int Subscribe = 5;
        private const int Event = 8;

        private const int ConnectTimeoutMilliseconds = 5000;

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private readonly Action changed;
        private readonly Func<LcuConnection, CancellationToken, Task<WebSocket>> open;
        private readonly int retryDelayMilliseconds;
        private readonly object currentLock = new();
        private CancellationTokenSource current;

        /// <param name="changed">Called from another thread, also after every connect because of what was missed before.</param>
        public LcuEventListener(Action changed)
            : this(changed, Open, 2000)
        {
        }

        internal LcuEventListener(Action changed, Func<LcuConnection, CancellationToken, Task<WebSocket>> open, int retryDelayMilliseconds)
        {
            this.changed = changed;
            this.open = open;
            this.retryDelayMilliseconds = retryDelayMilliseconds;
        }

        /// <summary>Listens to this client from now on, and connects again whenever the connection is lost.</summary>
        public void Connect(LcuConnection connection)
        {
            var next = new CancellationTokenSource();
            Replace(next);
            _ = Task.Run(() => Run(connection, next.Token));
        }

        public void Disconnect() => Replace(null);

        private void Replace(CancellationTokenSource next)
        {
            lock (currentLock)
            {
                current?.Cancel();
                current = next;
            }
        }

        private async Task Run(LcuConnection connection, CancellationToken stop)
        {
            while (stop.IsCancellationRequested == false)
            {
                try
                {
                    await Listen(connection, stop);
                    Log.Info("League closed the event connection.");
                }
                catch (Exception) when (stop.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    // Normal when League closes
                    Log.Info("No event connection to League: {0}", ex.Message);
                }

                try
                {
                    await Task.Delay(retryDelayMilliseconds, stop);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        /// <summary>Returns when League closes the connection.</summary>
        private async Task Listen(LcuConnection connection, CancellationToken stop)
        {
            using WebSocket socket = await open(connection, stop);
            foreach (string path in Paths)
            {
                string topic = "OnJsonApiEvent" + path.Replace('/', '_');
                byte[] message = JsonSerializer.SerializeToUtf8Bytes(new object[] { Subscribe, topic });
                await socket.SendAsync(message, WebSocketMessageType.Text, true, stop);
            }
            Log.Info("Listening to the events of League: {0}", connection);
            // League doesn't send the current state
            changed();

            var buffer = new byte[16 * 1024];
            using var received = new MemoryStream();
            while (true)
            {
                WebSocketReceiveResult part = await socket.ReceiveAsync(buffer, stop);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                received.Write(buffer, 0, part.Count);
                if (part.EndOfMessage)
                {
                    if (IsChange(received.GetBuffer().AsMemory(0, (int)received.Length)))
                    {
                        changed();
                    }
                    received.SetLength(0);
                }
            }
        }

        /// <summary>
        /// Whether this is an event for one of the paths. League also sends a welcome, empty messages, and events for
        /// longer paths that start the same.
        /// </summary>
        internal static bool IsChange(ReadOnlyMemory<byte> message)
        {
            if (message.IsEmpty)
            {
                return false;
            }

            try
            {
                // [8, topic, { uri, eventType, data }]
                using JsonDocument document = JsonDocument.Parse(message);
                JsonElement root = document.RootElement;
                bool isEvent = root.ValueKind == JsonValueKind.Array
                    && root.GetArrayLength() == 3
                    && root[0].ValueKind == JsonValueKind.Number
                    && root[0].TryGetInt32(out int type) && type == Event
                    && root[2].ValueKind == JsonValueKind.Object;
                if (isEvent == false || root[2].TryGetProperty("uri", out JsonElement uri) == false || uri.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                string path = uri.GetString();
                bool isChange = Paths.Contains(path);
                LogEvent(root[2], path, message.Length, isChange);
                return isChange;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static void LogEvent(JsonElement details, string path, int length, bool isUsed)
        {
            if (Log.IsTraceEnabled == false)
            {
                return;
            }

            details.TryGetProperty("eventType", out JsonElement eventType);
            // Only the phase, because the champ select session has data of other players
            string phase = path == PhasePath && details.TryGetProperty("data", out JsonElement data) ? " " + data : "";
            Log.Trace("{0}: {1} {2}{3} ({4} bytes)", isUsed ? "Event" : "Ignored event", eventType, path, phase, length);
        }

        private static async Task<WebSocket> Open(LcuConnection connection, CancellationToken stop)
        {
            var socket = new ClientWebSocket();
            try
            {
                string login = Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + connection.Token));
                socket.Options.SetRequestHeader("Authorization", "Basic " + login);
                socket.Options.AddSubProtocol("wamp");
                // League is on this computer, and the login shouldn't go anywhere else
                socket.Options.Proxy = null;
                // League signs its certificate itself. This only ever connects to this computer.
                socket.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(ConnectTimeoutMilliseconds);
                await socket.ConnectAsync(new Uri($"wss://127.0.0.1:{connection.Port}/"), timeout.Token);
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }
}

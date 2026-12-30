using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace LeagueAutoAccept.LCU
{
    /// <summary>
    /// Sends requests to the League client. A failed request never throws, because League can close at any moment.
    /// Safe to use from any thread, also while the connection changes.
    /// </summary>
    internal sealed class LcuTransport
    {
        internal const int MaximumAttempts = 5;

        private const int RetryDelayMilliseconds = 1000;
        private const string Host = "127.0.0.1";

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

        private readonly Func<HttpMessageHandler> createHandler;
        private readonly Func<bool> isLeagueRunning;
        private readonly Action<int> sleep;
        private readonly TimeSpan timeout;
        private readonly object sessionLock = new();
        private Session session;

        public LcuTransport()
            : this(CreateHandler, LeagueProcessLocator.IsRunning, Thread.Sleep, TimeSpan.FromSeconds(5))
        {
        }

        internal LcuTransport(Func<HttpMessageHandler> createHandler, Func<bool> isLeagueRunning, Action<int> sleep, TimeSpan timeout)
        {
            this.createHandler = createHandler;
            this.isLeagueRunning = isLeagueRunning;
            this.sleep = sleep;
            this.timeout = timeout;
        }

        /// <summary>Sends the next requests to this client. Requests that are under way still finish with the old one.</summary>
        public void Connect(LcuConnection connection)
        {
            var client = new HttpClient(createHandler())
            {
                BaseAddress = new Uri($"https://{Host}:{connection.Port}/"),
                Timeout = timeout
            };
            string login = Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + connection.Token));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", login);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            Replace(new Session(client));
            Log.Info("Connected to League: {0}", connection);
        }

        public void Disconnect() => Replace(null);

        /// <param name="body">Sent as JSON, or null to send nothing.</param>
        /// <returns>Whether League accepted it.</returns>
        public bool Send(HttpMethod method, string path, object body = null) => Execute(method, path, body).IsSuccess;

        /// <returns>The response as it is, which is null unless the request succeeded.</returns>
        public string GetText(string path)
        {
            var response = Execute(HttpMethod.Get, path, null);
            return response.IsSuccess ? response.Content : null;
        }

        public ClientResult<T> Get<T>(string path)
        {
            var response = Execute(HttpMethod.Get, path, null);
            if (response.IsSuccess == false || string.IsNullOrWhiteSpace(response.Content))
            {
                return new ClientResult<T>(false, response.Status, default);
            }

            try
            {
                T value = JsonSerializer.Deserialize<T>(response.Content, Options);
                return new ClientResult<T>(value != null, response.Status, value);
            }
            catch (JsonException ex)
            {
                Log.Warn(ex, "Failed to read the LCU response: {0}", path);
                return new ClientResult<T>(false, response.Status, default);
            }
        }

        /// <summary>For what League can't answer yet while it starts. Gives up early if League closes.</summary>
        public ClientResult<T> GetWithRetry<T>(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                ClientResult<T> result = Get<T>(path);
                if (result.IsSuccess)
                {
                    return result;
                }
                if (attempt == MaximumAttempts || isLeagueRunning() == false)
                {
                    Log.Warn("LCU request did not succeed after {0} attempts: {1} statusCode={2}", attempt, path, result.Status);
                    return result;
                }
                sleep(RetryDelayMilliseconds);
            }
        }

        private (bool IsSuccess, HttpStatusCode? Status, string Content) Execute(HttpMethod method, string path, object body)
        {
            Session current = Acquire();
            if (current == null)
            {
                Log.Warn("Not connected to League: {0} {1}", method, path);
                return (false, null, null);
            }

            try
            {
                Log.Trace("Initiating request {0} {1}", method, path);

                string json = body == null ? null : JsonSerializer.Serialize(body, Options);
                using var request = new HttpRequestMessage(method, path);
                if (json != null)
                {
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                using HttpResponseMessage response = current.Client.Send(request);
                using var reader = new StreamReader(response.Content.ReadAsStream(), Encoding.UTF8);
                string content = reader.ReadToEnd();

                Log.Trace("statusCode={0}, isSuccessful={1}", response.StatusCode, response.IsSuccessStatusCode);
                LcuJsonLog.Write(method, path, json, response.StatusCode, content);
                return (response.IsSuccessStatusCode, response.StatusCode, content);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is IOException)
            {
                Log.Warn(ex, "LCU request failed: {0} {1}", method, path);
                return (false, null, null);
            }
            finally
            {
                Release(current);
            }
        }

        private Session Acquire()
        {
            lock (sessionLock)
            {
                if (session != null)
                {
                    session.Users++;
                }
                return session;
            }
        }

        private void Release(Session used)
        {
            bool isUnused;
            lock (sessionLock)
            {
                used.Users--;
                isUnused = used.Users == 0 && used != session;
            }
            if (isUnused)
            {
                used.Client.Dispose();
            }
        }

        private void Replace(Session next)
        {
            Session previous;
            bool isUnused;
            lock (sessionLock)
            {
                previous = session;
                session = next;
                isUnused = previous != null && previous.Users == 0;
            }
            if (isUnused)
            {
                previous.Client.Dispose();
            }
        }

        private static HttpMessageHandler CreateHandler() => new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            // League is on this computer, and the login shouldn't go anywhere else
            UseProxy = false,
            // League signs its certificate itself
            ServerCertificateCustomValidationCallback = (request, _, _, errors) =>
                errors == System.Net.Security.SslPolicyErrors.None || request.RequestUri.Host == Host
        };

        private sealed class Session
        {
            public Session(HttpClient client)
            {
                Client = client;
            }

            public HttpClient Client { get; }

            /// <summary>The requests that are using the client now. Only changed inside the lock.</summary>
            public int Users;
        }
    }
}

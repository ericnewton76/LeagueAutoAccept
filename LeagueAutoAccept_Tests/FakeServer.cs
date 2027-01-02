using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept;

namespace LeagueAutoAccept_Tests
{
    /// <summary>Answers requests instead of League, and records them as "METHOD url body".</summary>
    internal sealed class FakeServer : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();

        public string Authorization { get; private set; }

        public bool IsDisposed { get; private set; }

        public Func<CancellationToken, HttpResponseMessage> Respond { get; set; } = _ => Json("{}");

        public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        /// <summary>A transport that is connected to this server, and that never really waits to retry.</summary>
        public LcuTransport Connect(Func<bool> isLeagueRunning = null, Action<int> sleep = null, int timeoutMilliseconds = 5000)
        {
            var transport = new LcuTransport(() => this, isLeagueRunning ?? (() => true), sleep ?? (_ => { }), TimeSpan.FromMilliseconds(timeoutMilliseconds));
            transport.Connect(new LcuConnection(1, 1234, "secret"));
            return transport;
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = request.Content == null ? "" : " " + request.Content.ReadAsStringAsync(cancellationToken).Result;
            Requests.Add($"{request.Method} {request.RequestUri}{body}");
            Authorization = request.Headers.Authorization?.ToString();
            return Respond(cancellationToken);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(Send(request, cancellationToken));
        }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }
}

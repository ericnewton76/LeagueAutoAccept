using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace LeagueAutoAccept.LCU
{
    /// <summary>
    /// Dumps full requests and responses to the JsonLog logger at Trace level.
    /// NLog.config discards JsonLog by default; see the comment there to turn it on.
    /// </summary>
    internal static class LcuJsonLog
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();
        private static readonly NLog.ILogger JsonLog = NLog.LogManager.GetLogger("JsonLog");

        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

        // Last response to each GET, so that polling only logs what changed
        private static readonly ConcurrentDictionary<string, string> LastResponses = new();

        public static void Write(HttpMethod method, string path, string body, HttpStatusCode? status, string content)
        {
            if (JsonLog.IsTraceEnabled == false)
            {
                return;
            }

            try
            {
                if (method == HttpMethod.Get)
                {
                    string seen = $"{status} {content}";
                    if (LastResponses.TryGetValue(path, out string previous) && previous == seen)
                    {
                        return;
                    }
                    LastResponses[path] = seen;
                }

                JsonLog.Trace("{0} {1}\nrequest: {2}\nresponse: {3} {4}", method, path, Format(body), status, Format(content));
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to write to JsonLog: {0} {1}", method, path);
            }
        }

        internal static string Format(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "(empty)";
            }

            try
            {
                using var document = JsonDocument.Parse(text);
                return JsonSerializer.Serialize(document, Options);
            }
            catch (JsonException)
            {
                // Not JSON, so log it as it is
                return text;
            }
        }
    }
}

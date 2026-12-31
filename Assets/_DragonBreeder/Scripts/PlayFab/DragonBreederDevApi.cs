#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using PlayFab.ClientModels;
using UnityEngine;

namespace DragonBreeder.Backend
{
    internal static class DragonBreederDevApi
    {
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { UseProxy = false })
        {
            BaseAddress = new Uri("http://127.0.0.1:18080"),
            Timeout = TimeSpan.FromSeconds(8)
        };

        private static string TokenPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../UserSettings/DragonBreederDevApi.token"));
        internal static bool Enabled => File.Exists(TokenPath);
        internal const string Title = "DEV-POSTGRES";
        private static double serverUtc, clockSample;
        internal static double UtcNow => serverUtc > 0
            ? serverUtc + Math.Max(0, Time.realtimeSinceStartupAsDouble - clockSample)
            : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;

        internal sealed class Snapshot
        {
            public bool ok;
            public string playerId;
            public string displayName;
            public int gold;
            public int ruby;
            public Dictionary<string, string> documents;

            public Dictionary<string, UserDataRecord> Records()
            {
                var records = new Dictionary<string, UserDataRecord>();
                if (documents != null)
                    foreach (var pair in documents) records.Add(pair.Key, new UserDataRecord { Value = pair.Value });
                return records;
            }
        }

        internal static IEnumerator ReadSnapshot(Action<Snapshot> complete) =>
            Request<Snapshot>(HttpMethod.Get, "/v1/runtime/player", null, (snapshot, _, _) => complete(snapshot));

        internal static IEnumerator Send(string command, object parameters, Action<DragonBreederCommandResult> complete) =>
            Request<DragonBreederCommandResult>(HttpMethod.Post, "/v1/runtime/command", new { command, args = parameters },
                (result, status, retryAfter) => complete(result ?? new DragonBreederCommandResult
                { code = status == 429 ? "RATE_LIMITED" : "NETWORK_ERROR", retryAfterSeconds = retryAfter }));

        private static IEnumerator Request<T>(HttpMethod method, string route, object body, Action<T, int, double> complete) where T : class
        {
            var request = RequestAsync<T>(method, route, body);
            while (!request.IsCompleted) yield return null;
            if (request.IsFaulted || request.IsCanceled)
            {
                complete(null, 0, 0);
                yield break;
            }
            var reply = request.Result;
            if (reply.utc > 0)
            {
                serverUtc = reply.utc;
                clockSample = Time.realtimeSinceStartupAsDouble;
            }
            complete(reply.value, reply.status, reply.retryAfter);
        }

        private static async Task<(T value, int status, double utc, double retryAfter)> RequestAsync<T>(HttpMethod method, string route, object body) where T : class
        {
            using var request = new HttpRequestMessage(method, route);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", File.ReadAllText(TokenPath).Trim());
            if (body != null) request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            using var response = await Client.SendAsync(request).ConfigureAwait(false);
            int status = (int)response.StatusCode;
            double utc = response.Headers.TryGetValues("X-DragonBreeder-Server-Utc-Ms", out var values) &&
                long.TryParse(values.FirstOrDefault(), out long milliseconds) ? milliseconds / 1000d : 0;
            var retry = response.Headers.RetryAfter;
            double delay = retry?.Delta?.TotalSeconds ?? (retry?.Date - DateTimeOffset.UtcNow)?.TotalSeconds ?? 0;
            if (!response.IsSuccessStatusCode) return (null, status, utc, Math.Max(0, delay));
            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return (JsonConvert.DeserializeObject<T>(json), status, utc, 0);
        }
    }
}
#endif

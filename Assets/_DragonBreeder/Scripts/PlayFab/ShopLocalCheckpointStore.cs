using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DragonBreeder.Backend
{
    // Pure file/format boundary: tests use temporary paths, never the player's storage.
    public static class ShopLocalCheckpointStore
    {
        private static string Digest(JToken payload)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)))).Replace("-", "");
        }
        public static string Encode(string account, string title, bool character, object parameters)
        {
            var payload = JObject.FromObject(parameters);
            var root = new JObject { ["schemaVersion"] = 1, ["account"] = account, ["title"] = title,
                ["character"] = character, ["payload"] = payload, ["sha256"] = Digest(payload) };
            var text = root.ToString(Formatting.None);
            Decode(text, account, title);
            return text;
        }
        public static JObject Decode(string text, string account, string title)
        {
            if (text == null || Encoding.UTF8.GetByteCount(text) > 4 * 1024 * 1024) throw new InvalidDataException("Shop checkpoint size is invalid.");
            var root = JObject.Parse(text);
            if ((int?)root["schemaVersion"] != 1 || (string)root["account"] != account || (string)root["title"] != title ||
                root["character"]?.Type != JTokenType.Boolean || !(root["payload"] is JObject payload) || (string)root["sha256"] != Digest(payload))
                throw new InvalidDataException("Shop checkpoint identity or checksum is invalid.");
            if (!Regex.IsMatch((string)payload["requestId"] ?? "", "^[A-Za-z0-9_-]{8,80}$") ||
                !Currency(payload["expectedGold"]) || !Currency(payload["gold"]) || !Currency(payload["characterTrainingGold"]) ||
                !(payload["documents"] is JArray docs) || docs.Count == 0 || docs.Count > 100)
                throw new InvalidDataException("Shop checkpoint payload is invalid.");
            var keys = new HashSet<string>();
            foreach (var doc in docs) {
                var key = (string)doc["key"];
                if (key == null || !Regex.IsMatch(key, "^DB_(Equipment_[0-9]{3}|Dragons_[0-9]{3}|Resources_v1|Progress_v1|Quest_v1|Research_v1|Nest_v1|LocalLottery_v1|Characters_v1|Profile_v1|Loadout_v1)$") ||
                    !keys.Add(key) || doc["json"]?.Type != JTokenType.String ||
                    doc["before"] != null && doc["before"].Type != JTokenType.Null && doc["before"].Type != JTokenType.String)
                    throw new InvalidDataException("Shop checkpoint document is invalid.");
                var json = (string)doc["json"];
                if (Encoding.UTF8.GetByteCount(json) > 8192 || !(JToken.Parse(json) is JObject))
                    throw new InvalidDataException("Shop checkpoint document data is invalid.");
            }
            return root;
        }
        private static bool Currency(JToken value) => value?.Type == JTokenType.Integer && (long)value >= 0 && (long)value <= int.MaxValue;
        public static object ToParameters(JToken value)
        {
            if (value is JObject obj) return obj.Properties().ToDictionary(p => p.Name, p => ToParameters(p.Value));
            if (value is JArray array) return array.Select(ToParameters).ToArray();
            if (value is JValue scalar) return scalar.Value;
            throw new InvalidDataException("Unsupported checkpoint value.");
        }
        public static void WriteAtomic(string path, string text)
        {
            using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None)) {
                var bytes = Encoding.UTF8.GetBytes(text); stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
            else File.Move(path + ".tmp", path);
        }
    }
}

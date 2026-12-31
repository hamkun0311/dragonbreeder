using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DragonBreeder.Backend
{
    // Display-only, account-scoped cache of server-observed forms. This is never
    // proof of ownership and must never authorize rewards or gameplay actions.
    public sealed class DragonCodexHistory
    {
        private static readonly string[] Species = { "fire", "ice", "thunder", "gold", "wind", "water", "earth", "dark", "silver", "fog", "time" };
        private static readonly string[] Stages = { "baby", "child", "adult" };
        [Serializable] private sealed class Saved { public string[] ids; }
        private readonly HashSet<string> entries = new HashSet<string>(StringComparer.Ordinal);
        private string account;
        public IReadOnlyCollection<string> Entries => entries;
        public static string CacheKey(string accountId) => "DragonBreeder.CodexSeen." + accountId;

        public static string CanonicalSpecies(string species) => species?.Trim().ToLowerInvariant() switch
        {
            "lightning" => "thunder", _ => species?.Trim().ToLowerInvariant()
        };
        public static string FormId(string species, string stage)
        {
            int s = Array.IndexOf(Species, CanonicalSpecies(species)), t = Array.IndexOf(Stages, stage);
            return s < 0 || t < 0 ? null : "DRG_" + (s * 3 + t + 1).ToString("000");
        }
        public static string FormId(DragonBreederDragon dragon)
        {
            if (dragon == null || !long.TryParse(dragon.level, out long level) || level < 1) return null;
            return FormId(dragon.speciesId, level <= 30 ? "baby" : level <= 70 ? "child" : "adult");
        }
        public static string NormalizeRecord(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("DRG_", StringComparison.Ordinal) && id.Length == 7 && int.TryParse(id.Substring(4), out int number) && number >= 1 && number <= 33)
                return "DRG_" + number.ToString("000");
            int split = id.LastIndexOf('_');
            return split > 0 ? FormId(id.Substring(0, split), id.Substring(split + 1)) : null;
        }
        public void Observe(string accountId, IEnumerable<string> serverRecords, IEnumerable<DragonBreederDragon> dragons)
        {
            if (account != accountId)
            {
                entries.Clear(); account = accountId;
                if (!string.IsNullOrEmpty(account)
#if UNITY_EDITOR
                    && !DragonBreeder.Testing.OfflineUiSession.Enabled
#endif
                    )
                {
                    try
                    {
                        var saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(CacheKey(account), "{}"));
                        foreach (var id in saved?.ids ?? Array.Empty<string>()) Add(id);
                    }
                    catch (ArgumentException) { /* An invalid local cache is rebuilt from observed server data. */ }
                }
            }
            if (string.IsNullOrEmpty(account)) return;
            bool changed = false;
            foreach (var id in serverRecords ?? Array.Empty<string>()) changed |= Add(id);
            foreach (var dragon in dragons ?? Enumerable.Empty<DragonBreederDragon>()) changed |= Add(FormId(dragon));
            if (!changed) return;
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return;
#endif
            PlayerPrefs.SetString(CacheKey(account), JsonUtility.ToJson(new Saved { ids = entries.OrderBy(id => id, StringComparer.Ordinal).ToArray() }));
            PlayerPrefs.Save();
        }
        private bool Add(string id)
        {
            string normalized = NormalizeRecord(id);
            return normalized != null && entries.Add(normalized);
        }
    }
}

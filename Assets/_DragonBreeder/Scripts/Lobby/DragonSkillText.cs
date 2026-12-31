using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public static class DragonSkillText
    {
        private static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool loaded;
        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            var csv = Resources.Load<TextAsset>("Data/DragonSkill")?.text;
#if UNITY_EDITOR
            if (System.IO.File.Exists("Data/DragonSkill.csv")) csv = System.IO.File.ReadAllText("Data/DragonSkill.csv");
#endif
            if (string.IsNullOrWhiteSpace(csv)) return;
            foreach (string line in csv.TrimStart('\uFEFF').Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                // These first four CSV fields contain no quoted commas.
                var fields = line.Split(',');
                if (fields.Length > 3) names[fields[0]] = fields[3] == "일반 투사체" ? Element(fields[1]) + " 투사체" : fields[3];
            }
        }
        public static string Canonical(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            id = id.ToUpperInvariant();
            if (!id.EndsWith("_BASIC") && !id.EndsWith("_ACTIVE")) id += "_BASIC";
            return id.Replace("THUNDER_", "LIGHTNING_");
        }
        private static string Element(string id) => id switch {
            "gold" => "황금", "earth" => "대지", "dark" => "어둠", "silver" => "실버", "fog" => "안개", "time" => "시간", _ => id
        };
        public static string Name(string id)
        {
            Load();
            return names.TryGetValue(Canonical(id), out string name) ? name : id ?? "—";
        }
        public static string[] Skills(DragonBreederDragon dragon) =>
            (dragon?.skillIds ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id)).Select(Canonical).Distinct().ToArray();
        public static long EffectivePercent(DragonBreederDragon dragon, string id) => DragonSkillValues.EffectivePercent(dragon, id);
        public static string Effect(DragonBreederDragon dragon, string id) => "효과 " + EffectivePercent(dragon, id).ToString("N0") + "%";
        public static string Effect(DragonBreederDragon dragon)
        {
            var values = Skills(dragon).Select(id => EffectivePercent(dragon, id)).ToArray();
            if (values.Length == 0) return "";
            long min = values.Min(), max = values.Max();
            return "효과 " + min.ToString("N0") + (min == max ? "" : "~" + max.ToString("N0")) + "%";
        }
    }
}

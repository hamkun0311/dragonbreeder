using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace DragonBreeder.Backend
{
    public static class InventoryPagePlanner
    {
        // Application budgets, not a claim about the title's configured PlayFab limits.
        public const int PageBytes = 8192;
        public const int InventoryCapacity = 500;
        public static Dictionary<string, string> Plan(IReadOnlyDictionary<string, string> current, IEnumerable<DragonBreederDataChange> changes)
        {
            var result = current.ToDictionary(p => p.Key, p => p.Value);
            foreach (var change in changes) result[change.key] = change.json;
            foreach (string prefix in new[] { DragonBreederDataKeys.EquipmentPrefix, DragonBreederDataKeys.DragonsPrefix })
            {
                var keys = result.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    var doc = JObject.Parse(result[key]); var items = doc["items"] as JArray;
                    if (items == null) throw new InvalidOperationException("Invalid inventory page: " + key);
                    foreach (var item in items) if (string.IsNullOrEmpty((string)item["instanceId"]) || !seen.Add((string)item["instanceId"])) throw new InvalidOperationException("Duplicate or missing inventory instance ID.");
                    if (Encoding.UTF8.GetByteCount(result[key]) <= PageBytes) continue;
                    var chunks = new List<JArray>(); var chunk = new JArray();
                    foreach (var item in items)
                    {
                        chunk.Add(item.DeepClone()); doc["items"] = chunk;
                        if (Encoding.UTF8.GetByteCount(doc.ToString(Newtonsoft.Json.Formatting.None)) <= PageBytes) continue;
                        chunk.RemoveAt(chunk.Count - 1);
                        if (chunk.Count == 0) throw new InvalidOperationException("One inventory item exceeds the page budget.");
                        chunks.Add(chunk); chunk = new JArray(item.DeepClone()); doc["items"] = chunk;
                        if (Encoding.UTF8.GetByteCount(doc.ToString(Newtonsoft.Json.Formatting.None)) > PageBytes) throw new InvalidOperationException("One inventory item exceeds the page budget.");
                    }
                    chunks.Add(chunk);
                    for (int i = 0; i < chunks.Count; i++)
                    {
                        string target = key;
                        if (i > 0) { int n = 0; while (n < 1000 && result.ContainsKey(prefix + n.ToString("D3"))) n++; if (n == 1000) throw new InvalidOperationException("Inventory page keys exhausted."); target = prefix + n.ToString("D3"); }
                        doc["items"] = chunks[i]; result[target] = doc.ToString(Newtonsoft.Json.Formatting.None);
                    }
                }
            }
            int equipment = result.Where(p => p.Key.StartsWith(DragonBreederDataKeys.EquipmentPrefix, StringComparison.Ordinal)).Sum(p => ((JArray)JObject.Parse(p.Value)["items"]).Count);
            long eggs = 0;
            if (result.TryGetValue(DragonBreederDataKeys.Resources, out string resources))
                foreach (var egg in JObject.Parse(resources)["eggs"] as JArray ?? new JArray()) { long quantity = (long)egg["quantity"]; if (quantity < 0) throw new InvalidOperationException("Invalid egg quantity."); eggs = checked(eggs + quantity); }
            if (equipment + eggs > InventoryCapacity) throw new InvalidOperationException("Equipment and eggs exceed the 500-slot inventory capacity.");
            return result.Where(p => !current.TryGetValue(p.Key, out string old) || old != p.Value).ToDictionary(p => p.Key, p => p.Value);
        }
    }
}

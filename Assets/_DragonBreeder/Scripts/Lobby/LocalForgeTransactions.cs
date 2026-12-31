using System;
using System.Linq;
using System.Collections.Generic;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    internal static class LocalForgeTransactions
    {
        internal static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        internal static readonly int[] Chance = { 100, 75, 50, 25, 1 };
        internal static readonly int[] Slots = { 2, 3, 4, 6, 8 };
        internal static readonly int[] Caps = { 20, 40, 60, 100, int.MaxValue };
        internal static readonly int[] EnchantCost = { 50, 200, 800, 2500, 10000 };
        internal static readonly int[] UpgradeCost = { 50, 250, 1000, 4000 };
        internal static DragonBreederPlayerDataService Service => DragonBreederPlayerDataService.Instance;
        internal static DragonBreederEquipment[] Targets(params string[] ids)
        {
            if (Service?.IsReady != true || ids.Any(string.IsNullOrEmpty) || ids.Distinct().Count() != ids.Length) return null;
            var items = ids.Select(Service.Data.FindEquipment).ToArray();
            if (items.Any(i => i == null || ForgeEnchantPanel.IsProtected(Service.Data, i)) || items.Select(i => i.grade).Distinct().Count() != 1 || Array.IndexOf(Grades, items[0].grade) < 0) return null;
            return items;
        }
        internal static double Probability(string kind, string grade) => Math.Min(100, Chance[Array.IndexOf(Grades, grade)] +
            (Service.Data.Progress?.pity?.FirstOrDefault(p => p.system == kind && p.grade == grade)?.failures ?? 0));
        internal static bool Commit(string kind, DragonBreederEquipment main, string[] removed, bool success, long cost)
        {
            var data = Service.Data; var progress = data.Progress;
            if (progress?.pity == null || data.Gold < cost) return false;
            string grade = kind == "upgrade" && success ? Grades[Array.IndexOf(Grades, main.grade) - 1] : main.grade;
            var pity = progress.pity.FirstOrDefault(p => p.system == kind && p.grade == grade);
            if (pity == null) { pity = new DragonBreederPity { system = kind, grade = grade }; progress.pity = progress.pity.Concat(new[] { pity }).ToArray(); }
            pity.failures = success ? 0 : Math.Min(100, pity.failures + 1);
            var keys = removed.Concat(new[] { main.instanceId }).Select(data.FindEquipmentPageKey).Distinct().ToArray();
            var changes = new List<DragonBreederDataChange>();
            foreach (var key in keys)
            {
                var page = data.Read<DragonBreederEquipmentPage>(key);
                page.items = page.items.Where(i => !removed.Contains(i.instanceId)).Select(i => i.instanceId == main.instanceId ? main : i).ToArray();
                changes.Add(new DragonBreederDataChange { key = key, json = JsonUtility.ToJson(page) });
            }
            changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Progress, json = JsonUtility.ToJson(progress) });
            return Service.ApplyLocalChanges(changes.ToArray(), -cost);
        }
    }
}

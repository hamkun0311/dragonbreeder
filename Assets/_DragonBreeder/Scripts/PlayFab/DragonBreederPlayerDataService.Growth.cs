using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Lobby;
using UnityEngine;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private DragonBreederCommandResult LocalGrowth(string key, string id, int attempts)
        {
            if (!CanUseLocalEconomy) return Fail("LOCAL_RULES_NOT_READY");
            var page = Data.Read<DragonBreederDragonPage>(key); var d = page?.items?.FirstOrDefault(x => x.instanceId == id);
            if (d == null || DragonUsage.InLoadout(id) || DragonUsage.InQuest(id)) return Fail("DRAGON_BUSY");
            if (!DragonGrowthCost.TryGetBaseGold(d.grade, out int basis) ||
                !int.TryParse(d.level, out int level) || level < 1 || !long.TryParse(d.investedGold ?? "0", out long invested) || invested < 0) return Fail("MASTER_DATA_MISSING");
            int cap = NestGrowthRules.LevelCap(d.grade), material = 0;
            if (cap < 1) return Fail("MASTER_DATA_MISSING");
            string kind = "none", grade = "", resource = "";
            var resources = Data.Resources;
            var stacks = (kind == "mineral" ? resources?.minerals : kind == "egg" ? resources?.eggs : null) ?? Array.Empty<DragonBreederResourceStack>();
            var matching = stacks.Where(s => s.grade == grade && (s.resourceId ?? "") == resource).ToArray();
            long stock = matching.Sum(s => (long)s.quantity), total = 0; int maximum = 0;
            while (maximum < 500 && level + maximum < cap) {
                if (!DragonGrowthCost.TryCalculate(basis, level + maximum, out long cost)) break;
                if (cost > int.MaxValue || cost > Data.Gold - total || material > 0 && (maximum + 1L) * material > stock || invested > long.MaxValue - total - cost) break;
                total += cost; maximum++;
            }
            var plan = new DragonGrowthPlan { startLevel = level, maxLevel = cap, maxAttempts = maximum, goldCost = DragonGrowthCost.TryCalculate(basis, level, out long firstCost) ? firstCost : 0, totalGoldCost = total, materialPerAttempt = material, materialKind = kind, materialGrade = grade, materialResourceId = resource, ruleKey = DragonGrowthCost.FormulaVersion + ":equipment-base:" + d.grade + ":" + basis + ":" + cap };
            if (attempts == 0) return new DragonBreederCommandResult { ok = true, growthPlan = plan };
            if (attempts < 1 || attempts > maximum) return Fail("GROWTH_QUOTE_CHANGED");
            var rows = new List<BatchAttemptResult>(); long spent = 0;
            for (int n = 0; n < attempts; n++) { if (!DragonGrowthCost.TryCalculate(basis, level + n, out long cost)) return Fail("COST_OUT_OF_RANGE"); spent += cost; rows.Add(new BatchAttemptResult { attempt = n + 1, succeeded = true, beforeLevel = level + n, afterLevel = level + n + 1, goldSpent = cost, materialSpent = material }); }
            long remaining = attempts * (long)material;
            foreach (var stack in matching) { int taken = (int)Math.Min(stack.quantity, remaining); stack.quantity -= taken; remaining -= taken; }
            d.level = (level + attempts).ToString(); d.investedGold = (invested + spent).ToString();
            bool ok = ApplyLocalChanges(new[] { new DragonBreederDataChange { key = key, json = JsonUtility.ToJson(page) }, new DragonBreederDataChange { key = DragonBreederDataKeys.Resources, json = JsonUtility.ToJson(resources) } }, -spent);
            return new DragonBreederCommandResult { ok = ok, attempted = ok ? attempts : 0, succeeded = ok ? attempts : 0, attemptResults = rows.ToArray(), stoppedBy = "LOCAL_BATCH" };
        }
    }
}

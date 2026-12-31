using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed class LocalEnchantOperations : ForgeEnchantOperations
    {
        private static DragonBreederEquipmentOption[] Union(DragonBreederEquipment[] items, int rank) =>
            items.SelectMany(i => i.options ?? Array.Empty<DragonBreederEquipmentOption>()).GroupBy(o => o.id)
                .Select(g => new DragonBreederEquipmentOption { id = g.Key, value = Math.Min(LocalForgeTransactions.Caps[rank], g.Sum(o => long.Parse(o.value))).ToString() }).ToArray();
        public override void Preview(string main, string material, Action<ForgeEnchantPreview> complete)
        {
            var items = LocalForgeTransactions.Targets(main, material);
            if (items == null) { complete(new ForgeEnchantPreview { notice = LocalForgeTransactions.Service?.IsReady != true ? "계정 데이터를 불러오고 있습니다." : "같은 등급의 잠금·장착되지 않은 장비 두 개를 선택해 주세요." }); return; }
            try {
                int rank = Array.IndexOf(LocalForgeTransactions.Grades, items[0].grade);
                var union = Union(items, rank); long cost = union.Length * (long)LocalForgeTransactions.EnchantCost[rank];
                bool changed = union.Any(o => !items[0].options.Any(p => p.id == o.id && p.value == o.value));
                complete(new ForgeEnchantPreview { hasChance = true, chancePercent = LocalForgeTransactions.Probability("enchant", items[0].grade), hasGoldCost = true, goldCost = cost, canManual = changed && LocalForgeTransactions.Service.CanUseLocalEconomy && LocalForgeTransactions.Service.Data.Gold >= cost, exactOptions = false,
                    notice = LocalForgeTransactions.Service.LocalEconomyStatus,
                    options = union.Select(o => new ForgeEnchantOptionPreview { optionId = o.id, valueText = o.value, possible = true }).ToArray() });
            } catch (Exception) { complete(new ForgeEnchantPreview { notice = "숫자형 옵션 데이터를 확인할 수 없습니다." }); }
        }
        public override void Execute(ForgeEnchantMode mode, string main, string material, Action<ForgeEnchantExecutionResult> complete)
        {
            if (mode != ForgeEnchantMode.Manual) { complete(new ForgeEnchantExecutionResult { message = "해당 실행 방식은 지원하지 않습니다." }); return; }
            Preview(main, material, quote => {
                if (!quote.canManual) { complete(new ForgeEnchantExecutionResult { message = "재료 또는 재화가 변경되었습니다." }); return; }
                var items = LocalForgeTransactions.Targets(main, material); int rank = Array.IndexOf(LocalForgeTransactions.Grades, items[0].grade);
                bool success = UnityEngine.Random.Range(0, 1000000) / 10000d < quote.chancePercent;
                if (success) items[0].options = Union(items, rank).OrderBy(_ => UnityEngine.Random.value).Take(LocalForgeTransactions.Slots[rank]).ToArray();
                bool ok = LocalForgeTransactions.Commit("enchant", items[0], success ? new[] { material } : new[] { main, material }, success, quote.goldCost);
                complete(new ForgeEnchantExecutionResult { ok = ok, attempts = ok ? 1 : 0, successes = ok && success ? 1 : 0, failures = ok && !success ? 1 : 0, targetDestroyed = ok && !success, goldSpent = ok ? quote.goldCost : 0, message = ok ? success ? "인챈트 성공" : "인챈트 실패" : "처리할 수 없습니다." });
            });
        }
    }
}

using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed class LocalUpgradeOperations : ForgeUpgradeOperations
    {
        public override void Preview(string main, string one, string two, Action<ForgeUpgradePreview> complete)
        {
            var items = LocalForgeTransactions.Targets(main, one, two);
            int rank = items == null ? -1 : Array.IndexOf(LocalForgeTransactions.Grades, items[0].grade);
            if (rank < 0 || rank >= 4) { complete(new ForgeUpgradePreview { notice = "동일 등급의 사용 가능한 장비 세 개가 필요합니다." }); return; }
            long cost = LocalForgeTransactions.UpgradeCost[rank];
            complete(new ForgeUpgradePreview { hasChance = true, chancePercent = LocalForgeTransactions.Probability("upgrade", items[0].grade), hasGoldCost = true, goldCost = cost, canManual = LocalForgeTransactions.Service.CanUseLocalEconomy && LocalForgeTransactions.Service.Data.Gold >= cost, notice = LocalForgeTransactions.Service.LocalEconomyStatus });
        }
        public override void Execute(bool automatic, string main, string one, string two, Action<ForgeUpgradeResult> complete)
        {
            if (automatic) { complete(new ForgeUpgradeResult { message = "자동 업그레이드는 지원하지 않습니다." }); return; }
            Preview(main, one, two, quote => {
                if (!quote.canManual) { complete(new ForgeUpgradeResult { message = "대상 또는 재화가 변경되었습니다." }); return; }
                var items = LocalForgeTransactions.Targets(main, one, two);
                bool success = UnityEngine.Random.Range(0, 1000000) / 10000d < quote.chancePercent;
                if (success) items[0].grade = LocalForgeTransactions.Grades[Array.IndexOf(LocalForgeTransactions.Grades, items[0].grade) + 1];
                bool ok = LocalForgeTransactions.Commit("upgrade", items[0], success ? new[] { one, two } : new[] { main, one, two }, success, quote.goldCost);
                complete(new ForgeUpgradeResult { ok = ok, targetDestroyed = ok && !success, message = ok ? success ? "업그레이드 성공" : "업그레이드 실패" : "처리할 수 없습니다." });
            });
        }
    }
}

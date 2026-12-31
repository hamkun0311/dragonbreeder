#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineUpgradeOperations : ForgeUpgradeOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        bool Valid(params string[] ids) { var items = ids.Select(id => S.Equipment.FirstOrDefault(e => e.instanceId == id)).ToArray(); return ids.Distinct().Count() == 3 && items.All(e => !S.Protected(e)) && items.Select(e => e.grade).Distinct().Count() == 1 && S.Rank(items[0].grade) < 4; }
        public override void Preview(string a, string b, string c, Action<ForgeUpgradePreview> done)
        { bool valid = Valid(a, b, c); done(new ForgeUpgradePreview { canManual = valid, canAutomatic = false, hasChance = true, chancePercent = S.Succeed ? 100 : 0, hasGoldCost = true, goldCost = 100, notice = "" }); }
        public override void Execute(bool automatic, string a, string b, string c, Action<ForgeUpgradeResult> done)
            => S.Respond(() => ExecuteNow(automatic, a, b, c, done));
        void ExecuteNow(bool automatic, string a, string b, string c, Action<ForgeUpgradeResult> done)
        {
            if (automatic) { done(new ForgeUpgradeResult { message = "자동 업그레이드는 지원하지 않습니다." }); return; }
            if (!Valid(a, b, c) || !S.Spend(100)) { done(new ForgeUpgradeResult { message = "재화 또는 대상 부족" }); return; }
            var main = S.Equipment.First(e => e.instanceId == a); S.Equipment.RemoveAll(e => e.instanceId == b || e.instanceId == c || !S.Succeed && e.instanceId == a);
            if (S.Succeed) { main.grade = OfflineUiSession.Grades[S.Rank(main.grade) + 1]; main.enhancementLevel = "0"; }
            S.Publish("업그레이드 모의 " + (S.Succeed ? "성공" : "실패")); done(new ForgeUpgradeResult { ok = true, targetDestroyed = !S.Succeed, message = S.Succeed ? "업그레이드에 성공했습니다." : "업그레이드에 실패했습니다." });
        }
    }
}
#endif

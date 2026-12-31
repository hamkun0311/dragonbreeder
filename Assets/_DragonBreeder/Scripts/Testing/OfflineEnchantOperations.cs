#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineEnchantOperations : ForgeEnchantOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        bool Valid(string a, string b) => a != b && !S.Protected(S.Equipment.FirstOrDefault(e => e.instanceId == a)) && !S.Protected(S.Equipment.FirstOrDefault(e => e.instanceId == b)) && S.Equipment.First(e => e.instanceId == a).grade == S.Equipment.First(e => e.instanceId == b).grade;
        public override void Preview(string a, string b, Action<ForgeEnchantPreview> done)
        { bool valid = Valid(a, b); done(new ForgeEnchantPreview { canManual = valid, canAutomatic = false, canGuaranteed = valid, hasChance = true, chancePercent = S.Succeed ? 100 : 0,
            hasGoldCost = true, goldCost = 100, hasRubyCost = true, rubyCost = 1, notice = "", exactOptions = false }); }
        public override void Execute(ForgeEnchantMode mode, string a, string b, Action<ForgeEnchantExecutionResult> done)
            => S.Respond(() => ExecuteNow(mode, a, b, done));
        void ExecuteNow(ForgeEnchantMode mode, string a, string b, Action<ForgeEnchantExecutionResult> done)
        {
            if (mode == ForgeEnchantMode.Automatic) { done(new ForgeEnchantExecutionResult { message = "자동 인챈트는 지원하지 않습니다." }); return; }
            bool guaranteed = mode == ForgeEnchantMode.Guaranteed;
            if (!Valid(a, b) || !S.Spend(guaranteed ? 0 : 100, guaranteed ? 1 : 0)) { done(new ForgeEnchantExecutionResult { message = "재화 또는 대상 부족" }); return; }
            var main = S.Equipment.First(e => e.instanceId == a); var material = S.Equipment.First(e => e.instanceId == b); bool success = guaranteed || S.Succeed;
            if (!guaranteed) S.Equipment.Remove(material);
            if (!success) S.Equipment.Remove(main);
            else main.options = (main.options ?? Array.Empty<DragonBreederEquipmentOption>()).Concat(material.options ?? Array.Empty<DragonBreederEquipmentOption>()).GroupBy(o => o.id).Take(8)
                .Select(g => new DragonBreederEquipmentOption { id = g.Key, value = g.Sum(o => int.TryParse(o.value, out int v) ? v : 0).ToString() }).ToArray();
            S.Publish("인챈트 모의 " + (success ? "성공" : "실패"));
            done(new ForgeEnchantExecutionResult { ok = true, attempts = 1, successes = success ? 1 : 0, failures = success ? 0 : 1, goldSpent = guaranteed ? 0 : 100, rubySpent = guaranteed ? 1 : 0,
                targetDestroyed = !success, message = success ? "인챈트에 성공했습니다." : "인챈트에 실패했습니다.", stopReason = "1회 완료" });
        }
    }
}
#endif

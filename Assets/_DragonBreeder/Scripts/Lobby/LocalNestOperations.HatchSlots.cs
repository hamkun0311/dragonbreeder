using System;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed partial class LocalNestOperations
    {
        public override int UnlockedHatchSlots => State()?.unlockedHatchSlots ?? 1;
        public override bool CanUnlockHatchSlot(int slot) => S?.CanUseLocalEconomy == true && JobsSupported &&
            State() != null && slot > 0 && slot < QuestRules.SlotCount && slot == UnlockedHatchSlots && S.Data.Gold >= QuestRules.UnlockCost(slot);

        public override void UnlockHatchSlot(int slot, Action<NestOperationResult> complete)
        {
            if (!CanUnlockHatchSlot(slot)) { complete(new NestOperationResult { details = "골드 또는 슬롯 해금 순서를 확인해 주세요." }); return; }
            if (DragonBreederPlayerDataService.UsesServerTimedJobs)
            {
                string requestId = Guid.NewGuid().ToString("N");
                S.ExecuteTimedCommand("DB_UnlockHatchSlot", requestId, new { requestId, slot }, result =>
                    complete(new NestOperationResult { ok = result.ok, details = result.ok ? "부화 슬롯을 해금했습니다." : "슬롯을 해금하지 못했습니다." }));
                return;
            }
            var state = State(); state.unlockedHatchSlots++;
            bool ok = S.ApplyLocalChanges(new[] {new DragonBreederDataChange {key = DragonBreederDataKeys.Nest, json = JsonUtility.ToJson(state)}}, -QuestRules.UnlockCost(slot));
            complete(new NestOperationResult {ok = ok, details = ok ? "부화 슬롯을 해금했습니다." : "슬롯을 해금하지 못했습니다."});
        }
    }
}

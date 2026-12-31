#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineSellOperations : ForgeSellOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        bool Valid(ForgeSaleItem[] items) => items != null && items.Length > 0 && items.Select(i => i.Key).Distinct().Count() == items.Length && items.All(i => i.quantity > 0 &&
            (i.kind == ForgeSaleItemType.Equipment ? i.quantity == 1 && !S.Protected(S.Equipment.FirstOrDefault(e => e.instanceId == i.instanceId)) :
            (i.kind == ForgeSaleItemType.Egg ? S.Resources.eggs : S.Resources.minerals).Where(r => r.grade == i.grade && (r.resourceId ?? "") == (i.resourceId ?? "")).Sum(r => (long)r.quantity) >= i.quantity));
        public override void Preview(string[] ids, Action<ForgeSellPreview> done) => PreviewItems(ids.Select(id => new ForgeSaleItem { kind = ForgeSaleItemType.Equipment, instanceId = id, quantity = 1 }).ToArray(), done);
        public override void Execute(string[] ids, Action<ForgeSellResult> done) => ExecuteItems(ids.Select(id => new ForgeSaleItem { kind = ForgeSaleItemType.Equipment, instanceId = id, quantity = 1 }).ToArray(), done);
        public override void PreviewItems(ForgeSaleItem[] items, Action<ForgeSellPreview> done) => done(new ForgeSellPreview { hasGold = true, canSell = Valid(items), totalGold = items?.Sum(i => 100L * i.quantity) ?? 0, notice = "" });
        public override void ExecuteItems(ForgeSaleItem[] items, Action<ForgeSellResult> done)
        {
            if (!Valid(items)) { done(new ForgeSellResult { message = "판매 대상 변경" }); return; }
            foreach (var i in items)
            {
                if (i.kind == ForgeSaleItemType.Equipment) { S.Equipment.RemoveAll(e => e.instanceId == i.instanceId); continue; }
                int remaining = i.quantity;
                foreach (var stack in (i.kind == ForgeSaleItemType.Egg ? S.Resources.eggs : S.Resources.minerals).Where(r => r.grade == i.grade && (r.resourceId ?? "") == (i.resourceId ?? "")))
                { int count = Math.Min(stack.quantity, remaining); stack.quantity -= count; remaining -= count; if (remaining == 0) break; }
            }
            S.AddFunds(items.Sum(i => 100L * i.quantity)); S.Publish("선택 항목 모의 판매 완료"); done(new ForgeSellResult { ok = true, message = "선택한 아이템을 판매했습니다." });
        }
    }
}
#endif

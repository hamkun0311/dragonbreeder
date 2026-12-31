using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable]
    public sealed class ForgeSellPreview
    {
        public bool hasGold, canSell;
        public long totalGold;
        public string notice;
    }

    [Serializable]
    public sealed class ForgeSellResult
    {
        public bool ok;
        public string message;
    }

    // Prices, ownership/protection validation, item removal and gold awards
    // belong to the authoritative sale service, not the selection UI.
    public abstract class ForgeSellOperations : MonoBehaviour
    {
        public abstract void Preview(string[] instanceIds, Action<ForgeSellPreview> complete);
        public abstract void Execute(string[] instanceIds, Action<ForgeSellResult> complete);

        // Preserve equipment-only providers. Stacks must be supported explicitly;
        // never send stack identities to an equipment deletion endpoint.
        public virtual void PreviewItems(ForgeSaleItem[] items, Action<ForgeSellPreview> complete)
        {
            if (Array.Exists(items, item => item.kind != ForgeSaleItemType.Equipment))
            {
                complete?.Invoke(new ForgeSellPreview { notice = "광물·알 판매 금액을 확인할 수 없습니다." });
                return;
            }
            Preview(Array.ConvertAll(items, item => item.instanceId), complete);
        }

        public virtual void ExecuteItems(ForgeSaleItem[] items, Action<ForgeSellResult> complete)
        {
            if (Array.Exists(items, item => item.kind != ForgeSaleItemType.Equipment))
            {
                complete?.Invoke(new ForgeSellResult { message = "광물·알 판매를 처리할 수 없습니다." });
                return;
            }
            Execute(Array.ConvertAll(items, item => item.instanceId), complete);
        }
    }
}

using System;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private int shopCommandsPending;
        public static bool IsDefinitiveShopRejection(string code)
        {
            switch (code) {
                case "SHOP_UNAVAILABLE": case "SHOP_QUOTE_EXPIRED": case "INSUFFICIENT_CURRENCY":
                case "CURRENCY_OUT_OF_RANGE": case "PROFILE_REQUIRED": case "INVALID_REQUEST_ID":
                case "REQUEST_ID_CONFLICT": case "SHOP_NOT_READY": case "INVALID_SHOP_COMMAND":
                case "LOCAL_SAVE_REJECTED": return true;
                default: return false;
            }
        }
        private static bool ShopNeedsReconciliation(string name, DragonBreederCommandResult result)
        {
            if (name != "DB_ShopPurchase" && name != "DB_ShopAcknowledge" && name != "DB_ShopRecover" && name != "DB_UnlockCharacter") return false;
            if (IsDefinitiveShopRejection(result?.code)) return false;
            switch (result?.code)
            {
                case "SHOP_UNAVAILABLE": case "SHOP_QUOTE_EXPIRED": case "INSUFFICIENT_CURRENCY":
                case "CURRENCY_OUT_OF_RANGE": case "PROFILE_REQUIRED": case "INVALID_REQUEST_ID":
                case "REQUEST_ID_CONFLICT": case "SHOP_RECEIPT_NOT_FOUND": case "SHOP_RECEIPT_CONFLICT": case "INVALID_CLASS": return false;
                default: return true;
            }
        }
        public void ShopCommand(string name, string requestId, object parameters, Action<DragonBreederCommandResult> complete)
        {
            if (!IsReady || Data.PlayFabId != PlayFabLoginService.PlayerId)
            { complete?.Invoke(Fail("SHOP_NOT_READY")); return; }
            switch (name)
            {
                case "DB_ShopState": case "DB_ShopPreview": case "DB_ShopPurchase":
                case "DB_ShopRecover": case "DB_ShopAcknowledge": break;
                default: complete?.Invoke(Fail("INVALID_SHOP_COMMAND")); return;
            }
            // State reads do not flush drafts. Authoritative purchase/preview/recovery
            // commands retain the existing currency lock and required pre-command save.
            shopCommandsPending++;
            Enqueue(name, requestId, parameters, result =>
            {
                shopCommandsPending--;
                // SendNext publishes the result while this command still owns
                // its currency lock. Publish again after releasing that lock so
                // local action buttons can become available on success or error.
                DataChanged?.Invoke();
                complete?.Invoke(result);
            });
        }
    }
}

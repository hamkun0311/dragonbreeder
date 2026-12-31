# Shop integration (2026-11-10)

`Data/ShopItem.csv` owns all 19 products. `Data/ShopRewardRules.csv` owns the approved +0 equipment option (one option, value 1), mineral bundle (10), and scroll fragment bundle (10), including S grade. Run `python Backend/PlayFab/build-shop-deployment.py` to prepare the complete deployment file; this does not publish it.

## Implemented server behavior

- Chests: authoritative charge/draw/inventory delivery before showing results; category probabilities 30/25/25/20%, grades 50/33/14/2.8/0.2%; 11 draws replace the last below-A result with A if the guarantee is missing. Equipment selects one of eight slots, then an eligible master item in that slot. The result confirmation records acknowledgment, never a second reward.
- Gold/ruby packs: CSV rewards and first purchase multiplier per product. Starter grants 10,000 gold, 300 ruby, one 11-draw ticket; the ticket is used before rubies when opening the 11-draw product. No automatic starter draw.
- Ruby pass: 300 immediate, purchase-day KST unlock, 20/day for 30 days. Its existing product button claims all unlocked unclaimed days. Active renewal is blocked; expired unclaimed days remain claimable before renewal.
- Ad removal: permanent entitlement and 500 ruby. Ad-free users still consume the existing separate daily limits. Gold/ruby ads reset independently at KST midnight; chest daily limit remains one.
- Shop account state is server-owned `DB_ShopAccount_v1`. All balances, inventory, limits, entitlements, proof consumption and durable purchase receipt are covered by the existing transaction recovery journal. Same request IDs recover the same result.

## Google Play / AdMob: deliberately pending configuration

No SDK, credentials, store products, AdMob unit IDs, signed SSV handler, Google Play verification service, or live settings have been installed or configured. The ordinary client shows the setup notice; Editor OfflineShopOperations provides the temporary simulation. Never turn a client `success` callback into authority.

The future `ShopVerificationGateway.BeginOrRecover` adapter must use the original request ID for both initiation and recovery. It returns a `proofId` only after a trusted backend validates the Google Play purchase or AdMob server-side reward. A confirmed cancellation may return `cancelled`; an unknown result must remain recoverable. The adapter must not acknowledge/consume a Google purchase until the corresponding server reward is confirmed, and it must recover pending store purchases across restart.

The trusted verifier (not Classic CloudScript exposed to clients) creates `DB_ShopProof_<proofId>` in that player's PlayFab **InternalData**:

```json
{
  "schemaVersion": 1,
  "playerId": "<PlayFabId>",
  "requestId": "<original client request ID>",
  "productId": "ruby_80",
  "kind": "google_play",
  "expiresAtUtcMs": 1800000000000
}
```

For ads use `kind: "admob"`. The verifier must bind the store SKU/ad unit, authenticated player, request and product, reject pending/refunded/unverified purchases, and deduplicate the original Google purchase token / AdMob transaction globally before issuing one proof. Repeated verification must return the same binding; it must never overwrite a consumed proof. `consumedBy` is written by the shop transaction. SDK success booleans, arbitrary client receipts and copied proof IDs are insufficient. Only enable the matching runtime flags after the real verifier and adapter exist.

## Local lottery synchronization

Lottery draw/cost and scratch payout retain the local economy behavior. Before exposing a changed result, a flushed, atomically replaced per-title/per-account checkpoint stores the complete local economy snapshot. Confirmation/repeat saves acknowledgment with the wallet and lottery document, waits for that revision, and only then closes/buys again. Navigation sends no new local save. Shop state reads do not flush local drafts; purchase previews and authoritative commands retain their necessary pre-command save.

Restart recovery sends the checkpoint's exact saved request/payload and reloads the authoritative snapshot before enabling local actions. Unknown responses retain the same payload. A corrupt checkpoint blocks recovery instead of deleting or redrawing it. The checkpoint is a client recovery aid, not a new security or distributed-device lock. Existing device fencing limitations remain; mobile OS/device storage loss cannot guarantee delivery. Lifecycle saves and already-submitted request recovery remain enabled.

## Validation

Run `node Backend/PlayFab/shop.cloud.test.js`, `node Backend/PlayFab/shop-complete.test.js`, the related local lottery/recovery server tests, the Unity summary recompile, and the read-only `Tools/Tests/ShopActionSyncReadOnly.cs` and pure `LocalLotteryRegression.cs` evaluations. UI screenshots and Play Mode validation belong to the user. No live account purchase or reward is required for these checks.

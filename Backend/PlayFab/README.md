# DragonBreeder PlayFab backend

## Local lottery transition (2026-11-06, latest)

New lottery previews, draws, GD spending/payouts and acknowledgment now run locally
through the shared local economy service. `DB_CommitLocalState` accepts
`DB_LocalLottery_v1`; `DB_LocalStateRules.localCapabilities.lottery` announces support.
Publish the latest **dragonbreeder.deploy.js** before using the updated client.
Shop tab/menu transitions flush changes, alongside the existing three-second and
pause/exit saves. Other Shop products remain on their existing server path.
Legacy server purchase/recovery handlers remain available for older receipts.
See [implementation, deployment and validation](../../Docs/ShopMenu/20261106_LocalLottery/README.md).

## Production shop provider (2026-11-06)

The Unity runtime provider and Classic CloudScript handlers now support three
lotteries and four ruby-to-gold exchanges from `Data/ShopItem.csv`. Deploy the
complete **`dragonbreeder.deploy.js`**, not the base script alone. New purchases
default to disabled until Title Data `DB_ShopRuntime_v1` has `enabled: true`.
Ads, cash payments and incomplete chest payouts remain unavailable.

See [deployment, recovery and remaining limitations](../../Docs/ShopMenu/20261106_Production/README.md).
This supersedes the earlier CSV-only status below. The existing journal recovers
interrupted writes; it is not a distributed lock or an atomic transaction.
No live revision or real-account purchase was executed during local validation.

## Real PlayerData developer inventory tool (2026-11-04)

Unity menu: **DragonBreeder > 테스트 > 실제 PlayerData 아이템 추가**.
This Editor-only window appends equipment, dragons, eggs, minerals and research
fragments to the currently logged-in account's actual ReadOnly PlayerData.
It never changes the Custom ID, replaces an inventory, grants GD/RB, equips an
item or modifies a saved Lobby scene. Ordinary Player builds do not include the
client entry point. Offline UI sessions are explicitly rejected.

Setup and use:

1. Run `python Backend/PlayFab/generate-developer-inventory-catalog.py` after
   changing equipment, dragon, skill or research catalogs. The generated section
   is embedded in `dragonbreeder.cloud.js`, so the same single file is published.
2. Publish the updated `dragonbreeder.cloud.js` as the title's CloudScript revision.
3. Add Title Data key `DB_DeveloperInventory_v1` with the JSON from
   `developer-inventory.config.example.json`. Set `enabled` to `true` and replace
   its placeholder with the test account's PlayFab ID shown in the window.
   Authorization is checked by the server for `currentPlayerId`; no client-supplied
   target account or administrator secret is accepted. Missing/disabled settings
   or a missing allowlist entry reject the request without granting anything.
4. Enter ordinary Play Mode and log into the Lobby. Save pending local gameplay
   changes first; close Character to commit a pending loadout draft if necessary.
5. Choose type/grade/item/quantity and optional equipment enhancement/options or
   dragon level/skills, add entries to the list, review them, and click
   **현재 계정의 서버 인벤토리에 추가**. Returned changes refresh the real UI.

The server accepts at most 20 entries and `maxItemsPerRequest` total units
(default 100; configurable from 1 to 500). Equipment plus egg quantities still
share the 500-slot cap. Pages are appended without dropping existing fields and
each written page is at most 8,192 UTF-8 bytes. Equipment options and dragon
skills use the generated catalog and existing grade caps. Chosen option values,
levels and invested gold are developer fixtures, not production drop/balance
defaults. Dragon grants persist their observed species/stage in the codex.

Before sending, the window stores the immutable account/title/request ID and
payload in `UserSettings/DragonBreederDeveloperInventory.pending.json`.
Uncertain failures keep that file and retry the same ID after recovery, including
after an Editor restart. A different account/title cannot retry it. Definite
validation/authorization rejections can be returned to the editing list.

The normal recovery journal completes interrupted writes. A separate durable
InternalData receipt `DB_DeveloperGrant_<requestId>` is written before clearing
the journal, preventing an old retry from adding resources again after the
ordinary 32-request receipt cache has rolled over. Those developer receipts are
account data; retain them while grant requests can still be retried. Disable the
Title Data flag when finished testing. Existing single-writer/device-concurrency
limits elsewhere in this README remain unchanged.

Verification: `python Backend/PlayFab/generate-developer-inventory-catalog.py --check`
and `node Backend/PlayFab/dragonbreeder.cloud.test.js`. These tests use an in-memory
server harness and do not grant items to a real account.

## Local Nest, immediate breeding and hatch time skip (2026-11-04)

Growth, fusion and breeding use local transactions and the existing three-second
changed-data synchronization/menu flush. Breeding immediately consumes both
parents, refunds 70% of their invested growth gold and adds the returned Lv.1
child in the same change set. The authored child slot displays this inventory
item on success or failure. D/C/B/A costs remain 50/250/1,000/4,000 GD; parent
species is selected 50:50. No new breeding timer/job is created. Old saved
breeding jobs can be claimed immediately, once, preserving their saved outcome.

Hatching now has six independent slots. Slot 1 starts unlocked. Slots 2–6 unlock
sequentially and permanently for 3,000 / 10,000 / 30,000 / 100,000 / 300,000 GD,
using the same `QuestRules.UnlockCost` table as Quest. `DB_Nest_v1` stores
`unlockedHatchSlots` and each job's zero-based `slot`. Old documents missing those
fields migrate to one unlocked slot and job slot 0. Unlock and start/claim changes
use the existing local change set and changed-data synchronization. Occupied or
locked slots cannot start another job. Ruby completion still addresses one job ID
and preserves all other slots; claiming never removes permanent unlocks.

Hatching consumes one egg and the approved D/C/B/A/S cost of
100/300/1,000/3,000/15,000 GD. It stores one pending reward in `DB_Nest_v1`
and requires explicit claim after completion. Durations are 3 min/15 min/1 h/4 h/12 h.
The eleven species are equally likely; the child retains the egg grade and starts
at Lv.1 with one native skill. These rules are approved on 2026-11-04 and shared
by `NestHatchingRules.cs` and the CloudScript rules response. Old hatch price or
species-weight fields in TitleData do not override this decision.

Claim removes the job and adds its dragon/codex in one local change set;
duplicate claims cannot grant it again. `localCapabilities.nestJobs` is required
before starting hatching or claiming an old job. Immediate breeding does not
require that timed-job capability.

Ruby instant completion costs `ceil(remainingSeconds / 600)` (minimum one ruby
while time remains). Examples: D 1 RB, C 2 RB, B 6 RB, A 24 RB, S 72 RB at the
full duration. No separate `nest.hatching` or time-skip TitleData setup is needed:
`DB_LocalStateRules` returns approved values even when `DB_Master_v1` is absent.
The ruby quote uses the approved fixed rule even when a cached rules response
omits `localCapabilities.nestRubySkip`. An explicit false still disables skipping.
The button requires an active selected job, enough RB and no pending operation or
loadout edit. Missing costs render blank; known hatch GD/RB amounts are numeric
only, with separate authored button captions. The server command below remains
the sole authority for charging and completing the job; an unavailable endpoint
must report an error without changing the local job or ruby balance.

`DB_SkipNestHatching` first waits for local changes to flush, then calculates the
remaining cost using server time and the approved 600-second unit, bounds it by the displayed quote,
and journals the RB deduction plus job completion together. It never accepts a
client ruby balance, rerolls a reward, or grants a dragon. Already ready jobs cost
nothing; interrupted writes recover through the existing transaction journal.
Claim remains a separate action; no success/failure effect plays for buying time.
Publish the updated CloudScript and restart ordinary Play/login to load its
capabilities before using live ruby skipping. This repository edit does not publish or modify a live account.

## Local dragon growth cost (2026-11-05)

Normal local growth uses `floor(A + 5*L + 0.5*L*L)` at the current level L >= 1.
The user approved the equipment enhancement base as A: D/C/B/A/S =
20/50/100/200/500 GD, shared through `Data/EquipmentGrade.csv` and
`EquipmentEnhancementPrices`. At Lv.1 the cost is 25/55/105/205/505 GD.
Only gold is spent; no egg/mineral is consumed. Quotes, actual deductions,
maximum affordability and invested gold use the same calculator. Missing
`DB_Master_v1.dragonGrowth` no longer disables ordinary local growth. The rules
endpoint returns the same approved defaults. Existing level caps remain
15/30/50/70/100. Transcendence remains separate.

The equipment enhancement step increment is not used by dragon growth; its
existing quadratic level curve is retained. Offline UI tests use these same
prices. Legacy server growth commands retain their historical configured formula
for compatibility; the normal game uses local growth plus local-state commit.

## Approved CSV enhancement prices (2026-10-30)

`Data/EquipmentGrade.csv` now defines `enhancementBaseGold` and
`enhancementGoldPerLevel`. D/C/B/A/S base prices are 20/50/100/200/500 GD;
increments are 10/25/50/100/250 GD (50% of base per current enhancement level).
The Forge UI, local execution and Editor offline fixtures use the same CSV.
Enhancement no longer loads prices from `DB_Master_v1`. Other configured-price
systems retain their own settings. The Editor generates
`Resources/Data/EquipmentGrade.csv` on reload and before a player build; edit
the source under `Data`, not the generated copy. Legacy server enhancement
endpoints still use their old master configuration and are no longer the normal
client enhancement path. This change requires a new client, not a server price
update. Earlier master-price instructions below are historical for that path.

## 500-slot inventory storage and UI (2026-10-30)

`InventoryPagePlanner` normalizes oversized equipment and dragon pages before
applying local changes. Each page uses an application budget of 8,192 UTF-8
bytes; existing page keys remain stable unless overflow requires new `_NNN`
keys. Equipment plus individual egg quantities share the 500-slot capacity;
dragons, minerals and scroll fragments are not counted in that limit. An
oversized individual item or a capacity violation rejects the local mutation.
Legacy oversized pages are split on the next local mutation, not on login.

Sync drops acknowledged unchanged pages, retains edits made while a request is
in flight, and permits a currency-only batch. The server checks UTF-8 document
bytes and a 2 MiB application request budget. Oversized transaction write sets
are staged in 6,000-byte `DB_TransactionPayload_NNN` InternalData parts; only
after all parts succeed is their pointer journaled. Payload parts are reused by
later transactions and are not user inventory. Recovery supports the previous
inline journal format too. These application budgets do not establish the
title's actual total storage/key/API limits, which still require staging-title
validation. The existing single-writer concurrency restriction remains.

General equipment/dragon selection uses a visible-row pool with the authored
grid metrics. The existing paged sale view restores its grid layout. No saved
scene/prefab layout is rebuilt. Unsupported grid directions retain the prior
rendering path.

Run `python Backend/PlayFab/inventory-scale.test.py` for local paging, capacity,
Unicode, unchanged-page, and server recovery checks. It requires .NET 9, Node,
and the project's imported Newtonsoft package. In a running Editor Play session,
`DragonBreeder.Editor.InventoryVirtualGridVerification.Run()` checks 500 rows'
index range using temporary UI objects only. The verification does not access
or mutate account data.

## Local enhancement migration (2026-10-30, partial implementation)

Local fixed-rule actions (manual enchantment/upgrade) do not require configured
enhancement/growth prices to show option previews or execute. A missing
`DB_Master_v1` returns an empty schema-v1 rule set; individual configurable-price
actions remain disabled until their own settings exist. The client also accepts
the older deployed `MASTER_DATA_MISSING` reply as an empty optional rule set.
Network/function errors still block execution, and the revised server explicitly
rejects unsupported schemas. A completed rule load notifies existing panels to
refresh; stale preview error text is cleared on a subsequent successful preview.

The client now calculates equipment enhancement locally after successfully
calling `DB_LocalStateRules` to load the configured master data. Publish the new
CloudScript revision before using this client. `DB_CommitLocalState` persists
changed documents and the GD delta through the existing recovery journal; it
does not roll enhancement outcomes again. Legacy enhancement endpoints remain
for compatibility and the Editor-only offline test harness.

Only changed data is submitted after three seconds, on menu close, or on
pause/quit when execution is available. Pending requests retain their original
ID and payload for retries. Acknowledgment never replaces newer local gameplay
with an older server response. The client does not upload Ruby balances.

Local providers now also handle normal dragon growth, manual enchantment and
upgrade, fusion, normal quest claims/recall/unlock/assignment, and configured
research. They are attached at runtime only when no existing provider is present.
Editor offline providers remain separate fixtures. Hatching requires the Nest
configuration above. No live title configuration is changed.

Additional explicit master configuration (no sample prices are installed):

- `questHourlyGold`: grade keys mapped to nonnegative integer hourly rates for
  newly assigned dragons. Existing slots retain their stored hourly rates.
- `research`: scroll IDs mapped to `{ initialEffect, steps: [{ fragments, gold,
  effect }] }`. Each step describes the next level. Levels persist separately in
  `DB_Research_v1`; opaque existing `Progress.research` requires an explicit
  migration before research is enabled. Ads remain disabled without a verifier.

The quest document now includes `lastAccrualUtc`. Existing documents establish
their first local timestamp without inventing an unknown offline duration.
Elapsed production uses fractional seconds and the twelve-hour cap. It preserves
stored accrued rewards when a dragon is recalled or replaced.

The legacy journal's concurrency limitations below remain. Conflicting saves
are retained and reported, not silently overwritten. The server trusts local
gameplay outcomes by design; structural checks do not prevent cheating.

This implementation uses Classic CloudScript and legacy GD/RB virtual currency.
The Unity client reads one combined snapshot after login, caches `DB_` read-only
documents, and applies only the documents and balances returned by a command.
Scene changes do not trigger another read. It never sends a desired currency or
inventory balance to the server.

## Publish and configure

1. In PlayFab title `1EBC10`, upload `dragonbreeder.cloud.js` as a Classic
   CloudScript revision and make that revision live. The Unity client calls
   `ExecuteCloudScript`, so a draft revision is insufficient.
2. Confirm legacy virtual currencies `GD` and `RB` exist. Both are treated as
   signed 32-bit nonnegative balances (`0` through `2,147,483,647`). No Secret
   Key belongs in Unity assets, PlayerPrefs, or a shipped build.
3. Review the title's client API access policy. In particular, deny direct
   client calls that can change GD/RB or server-owned state, including Client
   AddUserVirtualCurrency, SubtractUserVirtualCurrency and UpdateUserData if
   they are enabled. Keep login, display-name creation, combined-info reads,
   and ExecuteCloudScript available. Test a staging title before applying a
   policy to production.
4. Before testing enhancement, create TitleData key `DB_Master_v1` with the
   actual approved design prices. Shape:

   ```json
   {
     "schemaVersion": 1,
     "enhancementGold": {
       "D": { "base": 0, "perLevel": 0 },
       "C": { "base": 0, "perLevel": 0 },
       "B": { "base": 0, "perLevel": 0 },
       "A": { "base": 0, "perLevel": 0 },
       "S": { "base": 0, "perLevel": 0 }
     }
   }
   ```

   The zeros above describe the required JSON shape only; do not publish them
   as prices. Without this key, enhancement returns `MASTER_DATA_MISSING`.
5. Use a fresh staging account to test nickname creation, the selected class,
   one fire baby dragon, Title-to-Lobby loading, retries, and balances. The
   original Title and Lobby scene files are unchanged. Lobby was added to the
   Editor Build Settings because scene loading by name requires it.

Run local tests with `node Backend/PlayFab/dragonbreeder.cloud.test.js`, then
compile in Unity. Local tests use a mocked PlayFab server; they do not prove
that the live title is configured or that its API responses match every mock.

The equipment and dragon pickers preview loadout changes immediately. Closing a
picker sends one `DB_SetLoadoutSlots` command containing the changed slots and
the loadout version the player opened. The server checks ownership, equipment
type/slot/class, duplicates, and concurrent loadout edits before applying it.
If the save fails, the client restores the server loadout; a concurrent edit
also triggers a fresh snapshot. This command requires publishing the updated
CloudScript file above. Existing seeded `arrows` and `head` equipment values
are accepted and normalized to `Arrow` and `Helmet` when equipped.

## Current document layout

| Store | Key | Content |
| --- | --- | --- |
| ReadOnlyData | `DB_Profile_v1` | schema version, creation time, active class |
| ReadOnlyData | `DB_Characters_v1` | owned class records and mastery |
| ReadOnlyData | `DB_Equipment_000` onward | paged equipment instances; empty until awarded |
| ReadOnlyData | `DB_Dragons_000` onward | paged dragon instances, including starter fire dragon |
| ReadOnlyData | `DB_Resources_v1` | eggs, minerals, scroll fragments |
| ReadOnlyData | `DB_Loadout_v1` | class-specific equipment and up to three dragon IDs |
| ReadOnlyData | `DB_Progress_v1` | region, research, codex, pity counters |
| ReadOnlyData | `DB_Quest_v1` | dispatch slots |
| ReadOnlyData | `DB_Nest_v1` | local hatching jobs and legacy breeding jobs, completion times and pending rewards; written with the same local-state commit journal |
| InternalData | `DB_Transaction_v1` | one pending command plus recent request receipts |
| Legacy virtual currency | `GD`, `RB` | balances; never duplicated in PlayerData |
| TitleData | `DB_Master_v1` | server-controlled enhancement prices |

Instance IDs identify equipment and dragons; type definitions and prices belong
in title master data. The initial profile awards the chosen class and exactly
one fire baby dragon. It does not grant unapproved starter currency.

## Commands and recovery

`DB_CreateProfile` takes a class ID and unique request ID. Before calling it,
the client sends the nickname followed by `#` through PlayFab's display-name
API; PlayFab returns the final suffix. `DB_SetActiveClass` verifies ownership.
`DB_EnhanceEquipmentChunk` accepts an explicit batch of 1–500 attempts on one equipment
instance, spending GD and minerals on the server. Further command types must
use the same transaction path and server-side validation; the client must not
submit a resulting inventory or balance.

## Batch enhancement and normal dragon growth (2026-10-25)

Publish the updated `dragonbreeder.cloud.js` before using the new client. No live
CloudScript revision or TitleData is changed by the local implementation/tests.

- Automatic enhancement estimates an affordable count from local confirmed gold,
  matching-grade mineral stock, rising level costs and level/option caps. It uses
  the all-success cost path conservatively; failures may leave resources unused.
  The server recalculates every actual attempt and can stop earlier. There is no
  automatic follow-up batch. The old implicit default remains 20 for compatibility.
- Every committed attempt returns `attempt`, `succeeded`, `beforeLevel`,
  `afterLevel`, `goldSpent` and `materialSpent` in `attemptResults`. The client applies
  returned state once and shows these rows in the existing scrollable result dialog.
  It never awards anything while displaying a row or invents missing round results.
- Both batch APIs cap requests at 500 to bound work and receipt size. The transaction
  journal preserves pending outcomes through interrupted writes. Only the newest
  completed transaction retains detailed rows; older duplicate IDs still cannot
  execute again and request a snapshot refresh.
- Enchantment and item upgrade automatic buttons are hidden at runtime and their
  legacy automatic controller entry points are rejected. Serialized fields/enum
  numbers remain for compatibility. Dragon fusion remains a single operation.

Normal growth uses `DB_PreviewDragonGrowth` followed by `DB_GrowDragonBatch`.
The preview returns the affordable count and total price. Execution sends only
the dragon reference, expected level, quoted rule key and requested count; the
server validates ownership, equipment/dispatch use, current balance, materials and
cap again. A changed level or cost rule rejects the stale request. Material stock
is grouped by kind + grade + resourceId, and unrelated stacks are untouched.

Legacy server-only growth commands require per-grade rules under
`DB_Master_v1.dragonGrowth`; ordinary local growth uses the approved shared
equipment base and does not require this configuration. There
are deliberately no production price defaults. Each rule has:

| Field | Meaning |
| --- | --- |
| `base`, `perLevel` | Nonnegative integer GD cost: `base + currentLevel * perLevel` |
| `maxLevel` | Normal growth cap; no higher than D15 / C30 / B50 / A70 / S100 |
| `materialKind` | `none`, `mineral`, or `egg` |
| `materialPerAttempt` | 0 for `none`; positive integer for a consumed material |
| `materialGrade`, `materialResourceId` | Exact material group; use an explicit empty resourceId for grade-only resources |

Missing/invalid rules disable execution. Normal growth advances one level per
successful committed step; S transcendence beyond 100 is a separate, unimplemented
operation and is not inferred from this rule. Offline UI tests use a marked 100-GD
fixture and the normal grade caps, with no live requests or persistent rewards.

The journal records a prepared command, expected GD balance, document writes,
and phases. A retry with the same request ID resumes the pending command.
`DB_RecoverPending` resumes it on next login or after an uncertain client
response. The client queues commands on one device and pauses the queue while
it reloads/reconciles. Recently completed duplicate IDs return
`reloadRequired`, which causes a new combined snapshot.

## Limits to address before production economy launch

The journal and PlayFab virtual currency are separate API writes. PlayFab does
not provide a single atomic transaction spanning them. Recovery detects many
partial failures, but a second device or server worker can race between reads
and writes. The client queue only serializes one client process; it is not an
account-wide lock. A mismatched GD balance blocks recovery with
`CURRENCY_RECONCILIATION_REQUIRED` for manual investigation. Do not operate
multiple balance-changing writers for the same account until an account-wide
serialized command executor or a version-checked durable store is added.

Only the most recent 32 request IDs are retained in the compact receipt list.
A very old repeated ID can be accepted again. Long-lived exactly-once reward
or purchase operations therefore need a durable per-operation ledger (or
Economy v2) before release. The same applies to strong atomicity across
currency and document writes. Keep all GD/RB changes behind one server
service; never mix direct client VC calls with these commands.

The current backend implements profile creation, class selection, and
equipment enhancement chunks. Reward grants, fusion, egg hatching, quest
claims, hunting autosave, master item definitions, and full production
inventory/quest schemas still need server commands and test coverage. A
30-second hunt save is not enabled here. Do not call it for unchanged state;
use explicit important-event saves and batch only changed fields once that
feature is implemented. Check PlayFab document size/total title limits with
real 500-instance payloads before choosing final page sizes.

## Nest UI authoring and selection changes (2026-11-05)

- Editable hatch cards: `Canvas_Lobby/NestScreen/Panel_Hatch/HatchSlots/Slot_1` through `Slot_6`.
- Editable result: `Canvas_Lobby/NestScreen/HatchResultIllustration`, closed at runtime start.
  It displays the claimed dragon via the Collection catalog's baby entry. All 33 supplied
  illustrations are now assigned in `CollectionCatalog.asset`; the large thumbnail
  and pending art notice remain a fallback if a future entry has no artwork.
- Forge/Nest tab changes clear registered non-hatch inputs and the breeding child
  preview. A newly selected parent also clears the previous child. Persisted hatch
  jobs, permanent unlocks, selected hatch slot and unconsumed egg choice survive.
- Breed/fusion option percentages use the Lv.1 effect as 100%. Green additions
  represent actual success-time changes/new skills; candidate overflow remains
  explicit. Breed children start at Lv.1 and retain the higher parental value per option
  (see the newer inheritance rule below). Fusion retains the main level and uses
  the resulting grade's rate.

## Breeding per-option value inheritance (2026-11-05)

`DragonBreederDragon.skillValues` stores `{ id, basePercent }` records only for
owned skills. `basePercent` is an invariant integer string containing that skill's
Lv.1 value. Missing records preserve legacy behavior (base 100%). Current effect
is the stored base plus `(level-1) * grade increment`. Growth therefore preserves
inherited differences instead of resetting all skills to one level-derived value.

Breeding canonicalizes the parents' union, randomly selects unique skill types
up to the actual child grade cap, and stores the maximum of the two parents'
current per-skill effects for each selected skill. Values are never added together.
A child remains Lv.1. Only selected skills get stored values; duplicates and
unselected metadata cannot reappear later. Preview, result, growth and selection
popup use the same per-option reader. Legacy children/jobs are not rerolled or
retroactively reconstructed. Existing parent consumption, 70% refund, species
selection, probabilities and grade caps remain unchanged.

The existing opaque local-state commit persists the new array in dragon pages;
no new server mutation endpoint or live account data migration is needed.

## Fusion per-option values and same-grade inputs (2026-11-05, latest)

Fusion requires two different eligible dragons of the same grade. Success selects
unique options randomly from their canonical union up to D2/C4/B6/A8/S11 and
retains the larger current effect for each selected option, including options
owned only by the material. The main dragon keeps its level and grade.

Skill records now optionally include `baseLevel`: `basePercent` is the effect at
that reference level, and current effect adds only
`max(0, level - max(1, baseLevel)) * grade increment`. Missing/zero `baseLevel`
retains the legacy Lv.1 interpretation above. New breeding records use 1; fusion
records use the main dragon's current level. This avoids both resetting a material
option to 100% and adding the main dragon's past growth to the inherited value.
The existing opaque commit preserves this additional field without a server
deployment. Existing stored outcomes are not rerolled.

## Adult codex rewards and direct quest assignment (2026-11-05)

Publish this CloudScript revision for live automatic codex rewards, then log in
again to load `localCapabilities.codexAdultRewards`. The client
queues `DB_ReconcileCodexRewards` after local changes flush, retaining the request
ID across uncertain retries. The handler accepts only a request ID as authority;
client form lists, amounts and display caches do not qualify a reward. It reads
persisted progress and valid adult inventory, normalizes thunder/lightning and
DRG IDs, then grants 5 RB per unpaid species (11 species, 55 RB total).

`DB_CodexRewards_v1` is a separate read-only receipt with `paidAdultForms`. It is
excluded from local-state commit permissions. The existing currency/document
journal recovers both interrupted RB grants and receipt writes without paying
again. Full RB balances leave rewards unpaid until room is available. Existing
discovered adults without a receipt are included; babies/children never qualify.
The client preserves discovered forms in progress before later consumption, and
paid receipts also preserve adult discovery across devices. No live account
data or server revision is modified by editing this repository.

Collection's authored `UnpaidAdultRuby` image is shown on adult cards without a
paid receipt, including undiscovered cards, and hidden after server confirmation.
Quest slot taps open the existing dragon picker directly. Confirming selection
assigns through the provider immediately, with eligibility/quote validation and
without clearing accumulated gold/time. The local provider uses the shared
grade/level production formula. Individual claims and unlock confirmations stay
separate. Quest speech is fixed; operation feedback uses the existing dialog,
and the aggregate gold total is removed.

## ShopItem.csv 상품 데이터

- 원본: `Data/ShopItem.csv`. ID는 기존 상점의 안정적인 키이며, `ShopCatalog.asset`의 같은 ID에서 Sprite만 가져옵니다.
- Unity Editor는 변경된 CSV를 `Assets/_DragonBreeder/Resources/Data/ShopItem.csv`에 복사하고 `Backend/PlayFab/shop-items.generated.json`을 생성합니다. 빌드 직전에도 검증합니다. 생성 파일을 직접 수정하지 마세요.
- CSV의 빈 `dailyLimit`/`accountPurchaseLimit`는 무제한, 0은 비활성입니다. Cash 가격은 KRW입니다. `rewardRuby`는 즉시 지급량, `dailyRuby`는 패스 일별 수령량, `totalRuby`는 전체 기본 지급 가능량입니다. 첫 구매 배율은 기본 재화 보상에 적용합니다.
- `chestElevenTicketCount`는 이용권 개수이며 `drawCount`(즉시 추첨 수)와 다릅니다. 지급/수령 권한은 서버에서 검증해야 합니다.
- 생성 JSON에는 `schemaVersion`, `valid`, 원본의 정규화된 SHA-256 `version`, 상품 정의가 들어갑니다. enum은 C# 선언 순서의 정수로 직렬화됩니다. 클라이언트가 전달하는 가격이나 이 JSON을 운영 보상의 근거로 신뢰하면 안 됩니다. 서버에 관리자가 배포한 동일 정의를 사용해야 합니다.
- 현재 JSON 생성은 데이터 준비 단계입니다. 기존 `dragonbreeder.cloud.js`에는 운영 상점 구매 핸들러가 없으며 이 JSON을 자동으로 읽지 않습니다. 운영용 `ShopOperations`, 서버 거래/영수증 복구, 광고 검증/IAP 연결은 별도 구현·배포가 필요합니다. Editor 모의 구매는 실제 계정/저장된 씬에 연결하지 않습니다.


## 2026-11-08 로컬 카탈로그 검증

`dragonbreeder.deploy.js`를 갱신했다. `DB_CommitLocalState`는 새 장비/드래곤과 부화 작업의 보상 ID를 Equipment_Master.csv/Dragon_Master.csv에서 생성한 카탈로그와 대조한다. 알 수 없는 유형·등급·장비 슬롯은 재화 차감/쓰기 전에 거절한다. 변경 없는 기존 미등록 항목은 보존하며, 이 검증을 보상 전체 재계산이나 완성된 기기 권한 검증으로 취급하지 않는다. 별도 실서버 게시가 필요하며 이번 작업에서 자동 게시하거나 실계정 지급을 실행하지 않았다.

### Character training (2026-11-09)

The generated catalog now carries the approved training rules from GameBalance.csv and EquipmentGrade.csv: linear 1% of initial stats per upgrade and D-grade quadratic dragon growth costs (mastery stage + 1). Regenerate with generate-developer-inventory-catalog.py, then build-shop-deployment.py, and publish the complete dragonbreeder.deploy.js revision to enable live clients. This workspace has prepared the bundle but has not published it.

Clients require the matching characterTraining capability/rules before spending. Character drafts accumulate locally and commit on panel exit/menu transition. DB_CommitLocalState validates immutable ownership/other fields, increasing mastery stages and exact cumulative characterTrainingGold; existing transaction recovery prevents repeat deductions. This does not complete the separate device fencing or overall local economy authority work. Editor-only offline acknowledgments never reach PlayFab.
### Data update throttling recovery (2026-11-09)

CloudScript returns RATE_LIMITED plus retryAfterSeconds when an underlying PlayFab API reports HTTP 429. The Unity client also recognizes revision-15 automatic API logs, keeps the exact request/payload pending, and shares a monotonic cooldown across CloudScript calls. Fallback backoff is 3/6/12/24/48/60 seconds; longer server hints take precedence. No journal deletion or new transaction ID is required. The loading overlay still dismisses after ten realtime seconds while recovery may continue.

The generic journal now uses two internal writes for a normal no-currency transaction and three for a normal currency transaction. The currency checkpoint is retained; document application is idempotent and no longer needs its own checkpoint. Existing prepared/currency_applied/data_applied journals remain compatible. Large payload parts and durable shop/developer receipts still require additional writes. Publish the regenerated complete dragonbreeder.deploy.js to apply this server change. Production publication has not been performed.
### Final character snapshots (2026-11-09, supersedes sequential character save notes)

Publish the regenerated dragonbreeder.deploy.js with DB_SaveCharacterState together with the updated client. Character exit/menu transitions submit final selected class, each owned class loadout and mastery plus already-pending local documents in one request; intermediate equip/unequip/class-switch operations are not sent. A no-currency snapshot validates previous state, ownership, slots, class compatibility and immutable fields, then uses one UpdateUserReadOnlyData call without a transaction journal. Reads for validation still occur. Returning to the original local state sends nothing; retrying an already-written final snapshot adds no write.

Gold-changing snapshots use the same request but preserve the existing currency journal/recovery because currency and player data are separate stores. Previous transaction recovery is compatible. Failed saves retain local state and exact payload/request identity. Existing 429 backoff, explicit save triggers and authored UI remain. Old DB_SetActiveClass/DB_SetLoadoutSlots handlers remain for compatibility; the character screen no longer sequences them. This does not complete cross-device fencing or overall local economy authority. No production publication was performed.
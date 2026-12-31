# Dragon Breeder UI editing rules

## Forge result feedback (2026-10-30)

- Enhancement success uses an approximately 0.5-second multicolor UI burst; failure uses a short dim and shake (default 0.35 seconds). Trigger only on confirmed outcomes; automatic enhancement uses the final confirmed attempt. Never delay or repeat transactions for effects.
- Authoring entry: `Canvas_Lobby/ForgeResultFeedback`, connected to `Assets/_DragonBreeder/Resources/UI/ForgeResultFeedback.prefab`. Preserve the scene/prefab's manual effect settings. `SuccessBurst` and `FailureDim` are editable children; runtime starts them closed. Effects use independent presentation randomness and restore the shaken transform on completion/interruption/restart.

## Planning documents and sale prices (2026-10-30)

- The current planning documents are `Data/DragonBreeder_Integrated_GDD_v3.7.md` and `Data/DragonBreeder_UI_Design_v1.21_Updated.md`. When an authorized change or a user decision affects game rules or UI behavior, inspect both documents and update the relevant sections or add a clearly prioritized dated amendment. Preserve historical decisions and do not invent undecided rules.
- `Data/GradeSellPrice.csv` is the latest approved source for the equipment and dragon grade-based sale prices and growth-count formulas it defines; it supersedes older planning text that treats those prices as undecided. Do not infer egg or mineral prices from that file.
- The user requested local-first Forge, Nest, Quest and Research with changed-data synchronization every three seconds, on menu transitions and on pause/exit where possible, PlayFab currency retained, and device takeover fencing. This is a requested design, not a completed implementation. Apply the latest user instructions over older server-only wording when implementing it; preserve separate Shop, advertising and payment authority requirements. Mobile background/termination delivery is not guaranteed.
- Google Play account linking is planned for later. A different device requires an editable warning about losing unsynced progress and user confirmation before transferring authority; once transferred, reject writes from the prior device. Actual cross-device login requires the later account-linking implementation.

## Hierarchy authoring requirement (2026-10-25)

- All user-visible UI added from now on must be editable without entering Play Mode. This includes confirmations, processing/waiting screens, success/failure/results, quantity pickers, loading overlays and other dynamically created UI. Do not leave the only layout definition in runtime C#.
- Provide a saved scene instance under the relevant Canvas or a connected, editable prefab/template with a clear Hierarchy authoring entry point. Repeated/data-driven cells use editable templates; do not save fake player data or hundreds of preview cells just to expose their layout.
- Runtime must prefer the authored scene instance and preserve its manual layout/scene overrides. A fallback instantiation may be used when no authored instance exists; never create a duplicate over the user's saved UI.
- Scene-visible authoring previews must start closed in Play Mode. Test that authored positions, sizes, anchors, fonts, sprites and close button geometry are used at runtime, and that stopping Play Mode preserves the saved edits.
- Lobby operations share `Canvas_Lobby/SharedOperationDialog`, connected to `Assets/_DragonBreeder/Resources/UI/OperationDialogEditable.prefab`. Its six editable states are `01_Confirmation`, `02_Quantity`, `03_Processing`, `04_MessageResult`, `05_Success`, and `06_Failure`. Use `DragonBreeder > UI > 공용 패널 편집` to select/show a state in the loaded Lobby Hierarchy; never rebuild the existing instance or discard its overrides.
- This authoring requirement supersedes earlier runtime-only presentation restrictions when they would prevent manual UI editing. It does not authorize layout rebuilds, restoring recovery snapshots, saving temporary test providers, or fabricating transaction results. Keep gameplay text/data bindings dynamic while making their visual templates editable.

The user's saved `Assets/Scenes/Lobby_Scene.unity` and existing UI prefabs are the source of truth. The user adjusts their positions in Unity. Preserve those edits in every task.

- Before editing the lobby UI, inspect the loaded Unity scene and its dirty state. If it is loaded, edit that instance. Never reopen an older on-disk copy over unsaved Editor changes. Do not treat Play Mode changes as saved edits.
- Save a copy of the current scene and any prefab you will modify before changing them. Snapshots in `Docs/CharacterMenu/` are for recovery; never restore one unless the user specifically requests that version.
- Change only the requested objects and serialized properties. Preserve all other `RectTransform` values, anchors, sibling order, active states, and sprite references. Check the scene diff after saving.
- Do not call `CharacterScreenBuilder.Build`, `CharacterScreenBuilder.RefreshSceneReferences`, `CharacterScreenBuilder.PreparePreview`, `CharacterScreenBuilder.RestorePreview`, `EquipmentSelectionPopupBuilder.Build`, or `EquipmentSelectionPopupBuilder.RefineExistingLayout` on the existing lobby UI. These legacy routines can rebuild or discard manual layout changes.
- For UI previews, use Play Mode on the current scene and exit without saving preview-only objects. Verify the saved scene remains unchanged after testing.

## Latest Forge UI decisions (2026-10-21)

- The user manually revised the enchant UI after its initial implementation. The current saved `Lobby_Scene.unity`, including `ForgeScreen/Panel_Enchant`, is the latest layout baseline. Preserve it over generated layouts, verification screenshots, and recovery snapshots.
- For enhancement, enchantment, upgrade, and sale actions, show failure-risk and consumption notices in a final confirmation panel before execution. The user plans to add that panel later. Do not add or rebuild it now, or restore earlier warning-panel layouts over the user's current UI.

## Latest Quest UI decisions (2026-10-24)

- The user's current saved `Lobby_Scene.unity` and `Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab` are the latest Quest UI baseline. Preserve their manual layout, gold icon positions, and revised background images; do not reinstall or rebuild the screen from `QuestScreenInstaller` defaults.
- Quest has no bulk normal claim or bulk ad claim. Keep only per-slot normal/ad claims; do not recreate `ClaimAll` or `AdAll` buttons or expose bulk actions through stale bindings.
- The main accumulated gold total and each slot card show the amount as numbers only, with the existing adjacent gold icon. Do not prepend `골드`/`누적 골드` or append `G` in those amount labels at runtime.
- The baseline copy in `Docs/QuestMenu/20261024_Revision/` is for recovery only. Never restore it unless the user requests that version. The current scene and prefab always take precedence over snapshots.

## Latest Research UI and close button decisions (2026-10-24)

- The user manually revised `Assets/_DragonBreeder/Prefabs/Laboratory/ResearchScrollCard.prefab`. Preserve the current prefab UI and scene instance overrides; do not rebuild it from installer defaults or older snapshots.
- Research card name, level and normal fragment count use black TMP component colors. Insufficient fragments retain a dark red warning. Never change the shared font/material face color to recolor these cards; other menus share it.
- Research material and gold amount labels use numbers only: fragments retain the numeric owned/required format, and gold shows the numeric cost. Do not add currency names or a `G` suffix. Unknown server values remain `—`.
- The user adjusted close button positions across menus. Current loaded/saved lobby values are the baseline for every close button, including menus and popups. Do not reset their RectTransforms to installer or screenshot coordinates.
- `Docs/LaboratoryMenu/20261024_NumericCosts/` records the current loaded scene, card prefab and close button positions for recovery/reference only. Never restore these snapshots unless the user requests that version.

## Latest Collection UI decisions (2026-10-24)

- Collection uses 33 species/stage entries from `Data/Dragon_Master.csv`, a four-column vertical scroll list, and only number/name under each thumbnail. Do not add level, grade badges or grade shine to collection cards.
- Discovered entries open a full-screen illustration viewer; missing illustrations show a thumbnail and preparation notice. Closing the viewer restores the list position. Undiscovered entries use silhouettes/`???` and cannot open illustrations.
- Assign future illustration sprites in `Assets/_DragonBreeder/Prefabs/Collection/CollectionCatalog.asset`. Never invent illustrations or rebuild existing menus to add them.
- Discovery uses server codex records and observed server inventory. The account-scoped local cache is display-only; it cannot grant rewards or validate ownership. Cross-device permanence needs server acquisition handlers to persist codex entries.
- Preserve current menu close positions and existing scene/prefab layouts when changing Collection. Its installer creates new objects and must not be used to rebuild the user's saved UI.

## Latest Shop UI decisions (2026-10-24)

- Shop uses the supplied `Art/UI/Shop` background/salesclerk, existing parchment/buttons/icons, and four categories: Chest, Lottery, Currency, Special. Product cards use a vertical scroll list. Gold/ruby header shortcuts are additive children; preserve existing header geometry.
- Current `Lobby_Scene.unity` and `Prefabs/Shop` assets are the layout baseline. Never rerun `ShopScreenInstaller.Install` to rebuild the user's existing Shop UI.
- Opening Shop hides prior screen content with runtime CanvasGroups while preserving active states, selection and scroll. Closing restores those values; Collection must ignore its own Escape handler while Shop is open.
- Shop prices/limits/entitlements, ad completion, IAP receipts, draws and rewards require an authoritative `ShopOperations` provider. No production provider or SDK is attached yet; keep purchase buttons disabled until it is supplied. Never attach `ShopProbeOperations` to a saved scene or grant client-side test rewards.
- `ShopCatalog.asset` contains presentation defaults for 19 products. Live price/availability overrides must come from the provider. Ruby pass is 300 immediate + 20 × 30 days = 900; gold/ruby ads are independent three-per-day limits and remain limited with ad removal.
- Chest results use returned rewards only; 11 draws require at least one A/S. Lottery coating must have a CanvasRenderer, hide the prize until scratched, and automatically reveal at 60%. Instant reveal eligibility comes from the server.
- Purchase confirmation reuses the shared OperationDialog prefab without modifying it. Uncertain transactions use status recovery with the original request ID; acknowledgment marks results seen and must never award them again.
- Lottery uses `Art/UI/Shop/Lotto/Lotto.png` / `Lotto_0` for the ticket and its product icons. The prize and silver coating share the blank lower-right field: original texture pixels `(136, 42, 131, 43)` measured from the bottom left. Anchors account for the sprite's cropped rect; preserve their alignment when changing ticket size/imports. Keep the border and dragon illustration uncovered, with 60% of this field revealing the returned prize.

## Offline UI testing (2026-10-24)

- Use `DragonBreeder > 테스트 > 오프라인 UI 테스트` and its start button. The Editor-only `OfflineUiSession` creates temporary providers and data during Play Mode; never attach these providers to saved scenes or prefabs.
- Offline mode intercepts player commands, skips PlayFab login/snapshot/profile API requests, and supplies local Forge master prices. Every hook is guarded by `UNITY_EDITOR`; ordinary Play and player builds retain the server path.
- Test data lives only in memory. Codex observation must neither read nor write PlayerPrefs while offline testing. Do not change real Custom IDs, saved profiles, balances, or server settings to test the UI.
- The test window controls forced success/failure, cancelled ads, zero/refilled currencies, materials, lottery rank, daily ad reset and time advancement. Sample costs, probabilities and shortened jobs are UI fixtures, not production balance rules.
- Stop Play Mode to clear the session; ordinary Play must not silently remain offline. Preserve the previous Play Mode start scene when starting/stopping the test.

## Latest Forge processing/result decisions (2026-10-24)

- Enhancement, enchantment and upgrade share `Art/UI/Forge/Animation/upgrade.png`: 20 fixed 128×128 frames, read left-to-right and top-to-bottom, looped at 18 fps (1.5× the original 12 fps) with unscaled time while the operation response is pending.
- Keep the existing final confirmation. During execution, show the animation in the shared dialog instead of the confirmation details; preserve the shared dialog prefab and create the animation Image at runtime.
- Stop the animation immediately when a response arrives; do not impose a production minimum wait or repeat the operation for animation purposes. Valid outcomes display only success/failure, while unknown/error responses remain explicit and must not fabricate an outcome.
- Forge and Nest restore the standard portrait five real-time seconds after any confirmed success or failure. A newer outcome replaces the portrait and restarts the timer. An unknown response does not change the portrait.
- Offline UI tests expose simulated response delay (default 1.5 seconds) to inspect waiting animations. This is Editor-only and does not delay live server responses.
- Enhancement, enchantment and upgrade results all use `성공`/`실패` as the title, hide duplicate completion/body text, and show equipment in the same large grade-framed slot. Success uses returned equipment and its updated grade. Failure uses the retained target or a pre-operation snapshot if destroyed; never reconstruct destroyed equipment in inventory. Create this view only at runtime; keep other menus and the shared prefab unchanged.

## Mineral sale quantity (2026-10-25)

- Clicking a mineral sale cell opens the shared dialog's quantity picker. Unselected stacks start at 1; selected stacks reopen their chosen amount. Support minus/plus, integer input, Max and explicit deselection via 0. Cancelling leaves selections unchanged.
- Quantity selection only edits the sale list. Keep the separate final sale confirmation and authoritative price preview; pass the chosen `ForgeSaleItem.quantity` to the provider. Do not sell or grant gold when the picker closes.
- Preserve partial quantities across filters, scrolling and select-all. Stock decreases clamp pending/selected amounts; stock increases must not increase quantities silently. Reject invalid/out-of-range input and stale hidden/empty inventory contexts.
- Group mineral stock by kind + grade + resourceId. The offline provider deducts partial quantities across matching stacks and leaves unrelated resources untouched. Equipment and egg selection retain their existing behavior.
- Quantity controls are created at runtime from existing dialog/button/font assets. Do not rebuild or change saved sale UI, inventory cell prefabs or the shared dialog prefab to add them.

## Shared UI icon slots (2026-10-25)

- `Assets/_DragonBreeder/Resources/UI/UiIconCatalog.asset` is the central sprite assignment asset. Preserve user-assigned sprites and fallback labels; do not rerun the catalog creation script over it. Keep `UiIconKey` serialized numeric values stable when adding keys.
- Initial application covers the mineral quantity picker and Forge sale summary/actions. `UiIconSlot` supports icon buttons, icon + numeric labels, and existing Images without changing authored parent layouts or shared fonts/materials. Other menus can bind the same keys as they are revised.
- Missing artwork uses a concise fallback label; assigning a Sprite replaces it at runtime. Quantity confirm/cancel use icons, owned/selected amounts use icons + numbers, and sale cards omit repeated resource-kind labels. Preserve meaningful errors, invalid quantity notices, product names, and final transaction confirmation details.
- All bindings are runtime presentation. Do not save preview-generated icon children or rebuild existing prefabs. Quantity bindings on shared confirmation buttons must be cleared when closing the picker so other dialogs retain their original labels.

## Forge option previews and final confirmation (2026-10-25)

- Enhancement, enchantment and upgrade show success probability and required gold in the shared final confirmation. Keep their former chance/gold boxes, labels and icons hidden on the main action panels; preserve the hidden objects' geometry for manual editing.
- `ForgeScreen/Panel_Enhance/EnhancementResultOptions` is an authored eight-slot list cloned from the user's current enchant option list. Keep it editable in the Hierarchy and preserve its manual layout; never regenerate it from installer defaults.
- Current option names/values use black TMP component colors. Highlight additions with green rich text (`#16813D`); never recolor shared font/material assets. Enhancement only previews the success-time increment of options already owned, respecting level/option caps; it does not invent new option types.
- Enchantment highlights newly inherited/candidate option types and material contributions in green. Provider-confirmed results and uncertain material candidates must remain distinct in their wording; never display an uncertain candidate as a guaranteed result.


## PixelFX workflow (2026-11-03)

For pixel VFX, sprite animations, recoloring or sprite-sheet export, read `.agents/skills/pixelfx/SKILL.md` and use the pinned `Tools/PixelFX/vendor` with `Tools/PixelFX/export.mjs`. This applies to local and cloud tasks. Do not fetch latest, use Patch Pixel fonts, overwrite authored UI, or wire demonstration effects to gameplay outcomes without a requested integration. Keep `vendor-lock.json` and third-party notices. Cloud needs Node >=18; Unity verification requires an available Unity Editor.


## Forge PixelFX result presentation (2026-11-03)

Enhancement now prefers authored SuccessPixelFX and FailurePixelFX under Canvas_Lobby/ForgeResultFeedback (connected prefab). Preserve their editable Images, sprite frames and geometry, plus previous SuccessBurst/FailureDim settings. Success uses an expanding gold halo and rising colored stars; failure uses a shrinking broken blue-gray halo and descending fragments with existing dim/shake. Durations and confirmed-outcome-only/final-attempt timing remain unchanged. Custom sources are Tools/PixelFX/effects/forge-triumph.js and forge-fading-hope.js.


## Menu-owned UI authoring (2026-11-08, latest priority)

- The user requires menu-owned Hierarchy UI: share behavior, not a single mutable visual instance across menus. `Canvas_Lobby/MenuUI` holds menu dialogs, pickers, loading, feedback and independent list templates. Preserve the original menu bodies and all manual overrides; never rerun a migration/installer to rebuild them.
- Runtime must bind data/select authored states/advance animations only. Never force TMP colors/fonts, static layout or grade/selection colors from C# constants. Edit real Graphic objects under `VisualStates` and captions under `TabTextTemplates`. Keep content, balances, probabilities and transactional authority dynamic.
- This supersedes older single-SharedOperationDialog and runtime-only quantity/result construction requirements. Existing legacy objects may remain as compatibility sources; use the registry's actual menu references for editing.
- Do not perform screenshots, visual reviews, or Play Mode UI verification for UI changes; the user performs them. Compile and perform narrowly relevant functional/serialized-reference checks only.


## Existing menu hierarchy consolidation (2026-11-08, latest priority)

- The user rejected a separate MenuUI hierarchy and unnecessary duplicates. MenuUiRegistry is now a component on Canvas_Lobby; its entries point to the existing CharacterScreen, ForgeScreen, NestScreen, QuestScreen, ResearchScreen, CollectionScreen and ShopScreen. Keep each menu's dialogs, pickers, results and necessary templates directly beneath that existing screen. Do not recreate MenuUI or add another parallel authoring structure.
- Modify/reuse existing objects. Do not add unused menu feedback copies, unused dialog states/screens, duplicate original sources or empty template groups. Only global startup loading and currency feedback remain directly under Canvas_Lobby.
- Preserve current loaded scene edits and authored styles. When moving UI, retain its world bounds and preserve unrelated serialized properties. Continue to avoid screenshots, visual reviews and Play Mode UI verification.

- Visual state draw order (2026-11-08): keep each existing VisualStates group as its parent's first child so replacement backgrounds draw behind content icons/text. Preserve all other siblings' relative order and authored properties. Save this order; do not add runtime reordering or duplicate graphics.

- Loadout sync overlay (2026-11-08): CharacterLoadoutLoading remains authored under CharacterScreen but temporarily moves to the root Canvas during exit synchronization. Hide on response or ten realtime seconds and restore its exact authored parent/order/layout. A timeout only dismisses presentation; do not cancel, duplicate or fabricate a transaction.
- Legacy quest documents with dispatchSlots require QuestRules.Normalize before local actions; preserve existing production, unlocks and assignments and do not grant untracked retroactive gold. Catalog display aliases are thunder -> lightning and MagicBook/MagicOrb -> BOOK/ORB keys. Preserve actual owned records.

- Canonical dragon species (2026-11-09, latest): use thunder, with legacy lightning -> thunder aliases. This supersedes the earlier reverse alias. Keep DRG_007/008/009, existing LIGHTNING_BASIC/LIGHTNING_ACTIVE skill IDs and research IDs stable. Names/element bindings follow Dragon_Master.csv; preserve art assignments and authored layouts.

- Character base stats (2026-11-09): all four classes start with attack 100 and HP 1000, sourced from the separate CHARACTER_BASE_ATTACK/CHARACTER_BASE_HP GameBalance.csv keys. Display base values without inventing mastery progression or final battle totals. Unowned card labels show 5000 only, with the authored UnlockGoldIcon visible only when unlocking is available; preserve owned/current action labels and all icon styling.

- Character training request (2026-11-09): upgrades accumulate locally per owned class, synchronize on character screen close/menu transitions, and reuse the existing response/10-second loading presentation. Production gain/cost rules are still awaiting the user; do not copy test fixture numbers into GameBalance.csv or activate without deployed server support. Preserve class ownership and other fields; only validated mastery deltas may use the local character document path.

- Character training approved rules (2026-11-09, latest): supersedes the pending-rules note. Each upgrade adds 1% of the initial stat linearly (attack +1, HP +10). Use the shared D-grade dragon growth cost, mastery stage n corresponding to dragon level n+1; current first costs 25/32/39/48/57. GameBalance.csv owns percent/reference grade; EquipmentGrade.csv owns the growth basis. Preserve authored UI, defer training drafts until close/menu transition, and require matching deployed server capability. Do not publish automatically.
- Automatic sync removal (2026-11-09, latest): the user removed the periodic three-second upload rule. Fresh local changes flush only at existing menu/close/lifecycle boundaries or before queued authoritative commands. Preserve retries for already-submitted snapshots, exact request IDs, recovery and 429 backoff; do not let save completion trigger another fresh upload with an empty command queue. This supersedes earlier three-second sync notes.
- Final character snapshots (2026-11-09, latest): replace sequential class/slot save commands with one DB_SaveCharacterState request containing final profile/loadout/mastery and already-pending local data. No-currency snapshots use one ReadOnly write and no transaction journal, with server validation and same-target retry acknowledgment. Currency-changing snapshots retain existing journal/recovery. Preserve no-op suppression, menu/lifecycle triggers, draft retention on failure, 429 backoff and authored UI. Legacy API handlers remain for compatibility; do not restore the old sequential character screen save path.
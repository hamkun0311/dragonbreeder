# PixelFX in Dragon Breeder

Pinned upstream: pixelfx 0.3.0, commit a84159688af3ca37a4be05a0d422b94451b2e24e.
The complete effect library, tools, core and docs are vendored. Gallery (including Patch Pixel) is excluded. MIT credits are in ../../THIRD_PARTY_NOTICES.md; distribute that notice with builds containing these assets.

## Local and cloud

Commit `.agents/skills/pixelfx`, `AGENTS.md`, `Tools/PixelFX`, `THIRD_PARTY_NOTICES.md`, new scripts and exported Assets including `.meta` files to the actual source repository. This folder currently has no Git metadata; no remote upload has been performed. Codex discovers the repository skill on subsequent turns. AGENTS.md requires this workflow for pixel VFX tasks, rather than loading the whole library into every unrelated task.

Cloud setup: provide Node >=18, then run `node Tools/PixelFX/export.mjs --verify`. No npm install, network, API key, browser, font or FFmpeg is required for PNG+JSON. A cloud task can render assets without Unity; Unity import/play verification requires a licensed Editor. This does not configure a remote cloud environment/account automatically.

```sh
node Tools/PixelFX/vendor/tools/list.mjs frost
node Tools/PixelFX/export.mjs fire/torch
node Tools/PixelFX/export.mjs 'ice/*' --seed 4
node Tools/PixelFX/export.mjs fire/torch --opts '{"palette":["#102030","#204070","#4080b0","#80c0ff","#ffffff"]}'
node Tools/PixelFX/vendor/tools/check.mjs fire/torch
```

PNG+JSON go to `Assets/_DragonBreeder/Art/PixelFX/<id>/`; previews to `Tools/PixelFX/records/<id>/contact.png`. Re-export intentionally replaces that effect's PNG+JSON. Import preserves existing prefab transforms/render settings and refreshes only frames/durations/loop, saving a sibling `*.before-pixelfx-import~` recovery copy before modification. Import changes texture sampling/slicing as documented. Keep manual effect variations under distinct IDs.

Unity menus: `DragonBreeder > PixelFX > Render and import`, `Import selected JSON`, `Import all`, `Select torch prefab`. The render window supports the entire library; advanced options use the CLI. Generated prefabs are editable outside Play Mode. Add a prefab as a world SpriteRenderer effect; UI placement requires an explicitly authored UI integration. This setup does not replace existing Forge feedback.

Batch import: `Unity -batchmode -projectPath <project> -executeMethod DragonBreeder.EditorTools.PixelFxImporter.ImportAll -quit` (close interactive Editor first).

JSON frames are untrimmed top-left pixel rectangles. Import flips Y, normalizes the pixel origin to Unity's bottom-left pivot, uses Point/uncompressed/no mipmaps and retains per-frame milliseconds and loop. The runtime player supports scaled/unscaled time and clears a completed one-shot. Upstream baked glow uses alpha/color; it is not a separate additive render pass. Optional actor/hit-stop metadata is not applied automatically to gameplay.

For custom effects read `vendor/docs/AUTHORING.md`, create `effects/<name>.js` using ESM and import core from `../vendor/src/core/index.js`. Export with `node Tools/PixelFX/export.mjs --file Tools/PixelFX/effects/<name>.js`. Do not edit vendor: hashes are verified on every project export. Optional upstream GIF/MP4 previews require FFmpeg; use `vendor/tools/render.mjs` and `vendor/tools/act.mjs` directly for those tools.

Updates are deliberate: review a new upstream commit/license, replace the vendored subset, regenerate vendor-lock hashes, review skill changes, re-render and verify Unity. Never track a floating branch or add Patch Pixel fonts.

Verification: `node Tools/PixelFX/test-export.mjs` checks catalog completeness, vendor integrity, invalid inputs, deterministic seeded PNGs, metadata and font exclusion. `Docs/PixelFX/Verification/playback.txt` records the actual Unity Play Mode run; `torch-unity.png` is the camera capture. Create/select the saved demo with `DragonBreeder > PixelFX > Create torch demo scene`, open it and press Play. The demo does not run login or gameplay transactions.

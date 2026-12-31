# Green orc sprite set

Revised chibi green orc matching the attached knight's chunky pixel-art style: oversized head, compact body, bold black outline and flat 18-color shading. Generated with built-in image_gen and finished with Pixelart MCP at 64x64 native cells, then enlarged 2x using nearest-neighbor sampling. All pixels have binary alpha; original character assets are unchanged.

| Animation | Sheet | Frames | FPS | Playback |
| --- | --- | --- | --- | --- |
| move | orc_move.png | 8 | 10 | Loop |
| attack | orc_attack.png | 8 | 12 | Once, return to ready pose |
| die | orc_die.png | 8 | 8 | Once, hold the final fallen pose |

Each PNG is 1024x128, with eight 128x128 RGBA cells, left to right. Unity sprites use the existing character convention: 100 pixels per unit, centered pivot, Point filtering, no mipmaps or compression. The adjacent `.anim` clips animate a SpriteRenderer's sprite; no scene, prefab, controller or gameplay registration has been changed. Aseprite-style JSON preserves frame timing and PixelFX provenance.

The creation prompt and normalized 3-row source sheet are in `Tools/PixelFX/effects/orc/`. The custom modules use the pinned `Tools/PixelFX/export.mjs` renderer for frame/timing exports. Character one-shots intentionally hold their last pose rather than following disappearing particle-effect endpoints. Final single-row sheets pack the source PNG directly with Pixelart MCP, preserving its straight RGBA alpha without an extra compositing pass.

GIF previews are in `Tools/PixelFX/records/orc/`.

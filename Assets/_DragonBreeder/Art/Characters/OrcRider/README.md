# Orc wolf rider

Cute green orc warrior riding a compact gray wolf, with brown saddle, reins and a hand axe. The rider and mount form one sprite. Matches the approved chibi orc style: large heads, small bodies, bold stepped outlines, limited 20-color palette and binary alpha. Native 64x64 cells are enlarged exactly 2x with nearest-neighbor sampling.

| Animation | Frames | FPS | Playback |
| --- | --- | --- | --- |
| move | 8 | 10 | Loop, wolf gallop with seated rider bounce |
| attack | 8 | 12 | Once, coordinated wolf lunge and mounted axe chop |
| die | 8 | 8 | Once, both collapse and hold the final fallen pose |

Each PNG is 1024x128 with eight 128x128 cells. Unity slicing and SpriteRenderer `.anim` clips are included, using centered pivots, 100 pixels per unit, Point filtering and no compression or mipmaps. JSON files preserve frame timing and pinned PixelFX provenance. Character clips retain their final pose instead of disappearing like particle effects.

Created with built-in image_gen and finished using Pixelart MCP. Sources and prompt: `Tools/PixelFX/effects/orc-rider/`. GIF previews: `Tools/PixelFX/records/orc-rider/`. No scene, account data, character registration, movement/collision or combat behavior is changed.

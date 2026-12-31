# Orc berserker

Cute green orc in iron plate armor and an open-face iron helmet, wielding a large two-handed broadsword. Matches the approved chibi orc pixel style: oversized head, compact body, bold stepped outlines, limited 20-color palette and binary alpha. Native 64x64 cells are enlarged exactly 2x with nearest-neighbor sampling.

| Animation | Frames | FPS | Playback |
| --- | --- | --- | --- |
| move | 8 | 10 | Loop, heavy armored walk |
| attack | 8 | 12 | Once, two-handed overhead chop and recovery |
| die | 8 | 8 | Once, collapse and hold the final fallen pose |

Each PNG is 1024x128 with eight 128x128 cells. Unity slicing and SpriteRenderer `.anim` clips are included, using centered pivots, 100 pixels per unit, Point filtering and no compression or mipmaps. JSON files contain frame timing and pinned PixelFX provenance. Character clips hold their last pose rather than disappearing like particle effects.

Created with built-in image_gen and finished using Pixelart MCP. Sources and generation prompt: `Tools/PixelFX/effects/orc-berserker/`. GIF previews: `Tools/PixelFX/records/orc-berserker/`. No scene, account data, character registration, combat behavior or existing character assets are changed.

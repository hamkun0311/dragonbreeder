# Female orc axe thrower

Cute green female orc with a teal hair ribbon, braid and hand axe, matching the approved knight and green orc pixel-art style. Built-in image_gen concept, finished with Pixelart MCP using a limited 20-color palette and binary transparency. Native 64x64 cells are enlarged exactly 2x with nearest-neighbor sampling.

| Animation | Frames | FPS | Playback |
| --- | --- | --- | --- |
| move | 8 | 10 | Loop |
| attack | 8 | 12 | Once: wind up, release axe to the right, recover and rearm |
| die | 8 | 8 | Once, hold the final fallen pose |

Each PNG is 1024x128 with eight 128x128 cells. Unity slicing and SpriteRenderer `.anim` clips are included, using 100 pixels per unit and centered pivots like the existing character sprites. Point filtering, no compression or mipmaps. Aseprite-style JSON includes frame timing and pinned PixelFX provenance.

Sources and generation prompt: `Tools/PixelFX/effects/orc-axe-thrower/`. GIF previews: `Tools/PixelFX/records/orc-axe-thrower/`. The thrown axe drawn in the attack frames is presentation only; no projectile, combat behavior, account data or scene integration is created.

# Orc shaman boss on a black wolf

Cute green orc shaman boss inspired by Warcraft's Thrall: dark braids, iron shoulder armor with brass trim, blue/turquoise shaman cloth and a short cyan-rune warhammer. Mounted on a predominantly charcoal-black wolf. Rider and mount form one sprite, matching the project's approved cute pixel-art style with large heads, small bodies, bold stepped outlines, a limited 24-color palette and binary alpha. Native 64x64 cells are enlarged exactly 2x with nearest-neighbor sampling.

| Animation | Frames | FPS | Playback |
| --- | --- | --- | --- |
| move | 8 | 10 | Loop, mounted black-wolf run |
| attack | 8 | 12 | Once, mounted rune-hammer lightning cast |
| die | 8 | 8 | Once, both collapse and hold the fallen pose |

Each PNG is 1024x128 with eight 128x128 cells. Unity slicing and SpriteRenderer `.anim` clips are included, with centered pivots, 100 pixels per unit, Point filtering, no compression or mipmaps. JSON includes timing and pinned PixelFX provenance. Character one-shots retain their final pose instead of disappearing.

Created with built-in image_gen and finished using Pixelart MCP. Sources and prompt: `Tools/PixelFX/effects/orc-boss/`. GIF previews: `Tools/PixelFX/records/orc-boss/`. Lightning is drawn presentation within the attack frames; no damage, projectile, boss registration, account data or scene integration is created.

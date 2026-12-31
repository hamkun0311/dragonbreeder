# FRZZ

Cute pixel-art adaptation of the supplied FRZZ dragon reference, preserving its blue body, pale belly/muzzle, brown horns, dark navy crest, orange wing membranes, small white claws and friendly round eyes. No species, elemental affinity or gameplay statistics are assigned. The character follows the project's chunky chibi style with large head, small plump body, bold stepped outlines, a limited 22-color palette and binary alpha. Native 64x64 cells are enlarged exactly 2x with nearest-neighbor sampling.

`frzz.png` is a standalone 128x128 ready pose.

| Animation | Frames | FPS | Playback |
| --- | --- | --- | --- |
| move | 8 | 10 | Loop, grounded walk with wing/tail sway |
| attack | 8 | 12 | Once, forepaw swipe and recovery; no elemental effect |
| die | 8 | 8 | Once, wings fold and final fainted pose holds |

Each animation PNG is 1024x128 with eight 128x128 cells. Unity slicing and SpriteRenderer `.anim` clips are included, using centered pivots, 100 pixels per unit, Point filtering and no compression or mipmaps. JSON includes frame timing and pinned PixelFX provenance. Character clips retain their final pose rather than disappearing.

Created with built-in image_gen and finished using Pixelart MCP. Reference, sources and prompt: `Tools/PixelFX/effects/frzz/`. GIF previews: `Tools/PixelFX/records/frzz/`. No existing character assets, scene, account data, character registration or combat behavior is changed.

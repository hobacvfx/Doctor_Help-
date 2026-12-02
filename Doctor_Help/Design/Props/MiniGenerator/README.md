# Mini generator, side view — 2026-12-02

Shading revision: added modest upper-left cel-shaded lighting to the iron frame, copper rotor, flywheel and small fittings while retaining the scribbly outlines and transparent background. The production PNG is updated in place; its meta/GUID and prefab are unchanged. MiniGenerator_BeforeShading.png is the previous 512×384 version. MiniGenerator_Shaded_Source.png, ShadingPrompt.txt and ShadingValidation.txt retain the edited source, exact built-in imagegen prompt and native import checks.

New standalone Victorian basement prop, drawn with built-in image_gen. Prompt.txt retains the exact prompt; MiniGenerator_Source.png retains the generated source. Approved medicine art controls sketchy outlines/cel shading, and existing generators/basement informed the subject and palette. This is an additional asset, not a replacement.

Production asset: Assets/Art/Props/MiniGenerator/MiniGenerator_Side.png, RGBA 512×384, both dimensions divisible by four, small transparent margin. Unity export preparation only resampled/padded the drawing. Sprite Single, PPU 256, bottom-center pivot, no mipmaps, Android/iPhone ASTC 6×6 with max size 512.

MiniGenerator_Side.prefab contains a SpriteRenderer, sorting order 5, scale 0.8 (approximately 1.6 world units wide). It has no generator gameplay components and has not been placed in a scene. Native Unity import/prefab validation is recorded in Validation.txt; no gameplay or device test is claimed.

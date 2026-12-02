# Crop transparent padding — 2026-12-01

Only four dining-room alpha PNGs and their import pivots were updated. The background is unchanged. Input files were read fresh from the project, including the user's already resized 520x508 table; no earlier artwork was restored.

- DiningRoom_Table.png: 504x480
- DiningRoom_ChairLeft.png: 196x340
- DiningRoom_ChairRight.png: 236x400
- DiningRoom_ForegroundCounter.png: 1524x404

Each dimension is divisible by four. Crop bounds use visible alpha >8/255 plus at least four pixels of margin, then round dimensions outward. This ignores the generated near-invisible alpha flecks in otherwise empty canvas. Pixel bytes retained inside each crop are exactly identical to the current input. PNGs and metadata before trimming are backed up in Previous/. CropManifest.json records offsets, input sizes, hashes and pivot mapping.

Custom importer pivots preserve the original pixel coordinate system, including pivots outside the new crop. Native Unity 6000.3.9f1 import validated these pivots and local pixel-coordinate equivalence for arbitrary existing instance transforms. GUIDs, PPU, ASTC6x6 Android/iOS and no-mipmap settings are preserved. The scene and prefab were not changed; the open main Unity scene had unsaved user edits and was left open/unsaved. No Play Mode, gameplay service or player save was loaded. One-time trimming/check scripts were removed after successful export.

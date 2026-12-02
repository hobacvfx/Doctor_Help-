# Victorian dining room

Scene: `Assets/Scenes/DiningRoom_Cutscene.unity` (added to Build Settings). This is a new cutscene environment/staging scene, not yet connected to DailyGameLoop or the existing Endday cutscene. Story, actors, dialogue and animations have not been authored.

Reusable prefab and art: `Assets/2D_Assets/House_Prop/DiningRoom/`.

- `DiningRoom_Background.png`: compact room, left Victorian kitchen dresser and picture. Dining table/chairs are no longer baked into the background.
- `DiningRoom_Table.png`: isolated strictly edge-on table, with both plates and both candles in the same PNG. The tabletop shows only its horizontal front edge; plates are also viewed edge-on.
- `DiningRoom_ChairLeft.png` / `DiningRoom_ChairRight.png`: complete independent chair PNGs with transparent slat/leg gaps.
- `DiningRoom_ForegroundCounter.png`: edge-on foreground wood fascia with a cast-iron cooking cauldron and copper pan on the left, utensil crock/ladle, kettle and jar on the right. Central upper space stays transparent.
- `DiningRoom.prefab`: five independently movable SpriteRenderers. All PNG source canvases are 1536x1024. Prefab transforms fit each separated object to the existing furniture footprint/floor; keep those transforms when using the complete room. Room world scale matches the existing bedroom's combined transforms. Sorting: background 0, chairs 2, actors 5, table 10, foreground 30, dialogue 40.
- `DiningRoom_Unlit.mat`: built-in Sprites/Default (same shader as the existing WalterSprite material). No runtime dependence on electricity or room lights.

Textures use PPU 100, no mipmaps, max 2048, Android and iPhone/iOS ASTC 6x6 overrides. Default/PC compression remains the importer default.

Scene contains a fixed perspective Main Camera (38-degree vertical FOV), EventSystem, an authored transparent Black Cover on Cutscene Canvas, FPS Canvas / Safe Area / FPS at sorting 500, and editable staging points (`Diner Left`, `Diner Right`, `Player Stop`, `Entrance Left`, `Entrance Right`). NPC root points follow the existing Endday floor +3.9 convention; Player Stop uses floor +3.61. They are setup guides for future actor choreography. Revision 2 widens the portrait framing (camera z -65) so the side kitchen props and cauldron are visible.

Generated using built-in image_gen; prompts and original composition are retained in this folder. Scene/prefab/material/import settings were created using native Unity APIs in an isolated authoring project. Native Edit Mode and Play Mode checks passed: prefab reload, texture overrides, room scale, foreground occlusion with a temporary actor probe, and FPS sampling. No gameplay service/profile or player save was loaded. Temporary probe is absent from the saved scene. See Validation.txt and the Unity render previews. No Android device test or narrative cutscene test has been performed.

Revision 2 prompts, native assembled previews and validation are in `Revision2/`. `Revision2/Previous/` preserves the prior PNGs, prefab and scene before replacement. The new native checks verify five layers, true alpha in empty source space, horizontal table/counter edges, sorting, foreground occlusion, portrait visibility of side props, mobile overrides and FPS in Play Mode. Separated alpha sprites use Tight meshes. One-time migration/test Editor scripts were removed after verification.

Revision 3 trim (2026-12-01) supersedes the padded-canvas dimensions above: table 504x480, left chair 196x340, right chair 236x400, foreground 1524x404. Four-pixel minimum border around visible alpha (>8/255), rounded outward to multiples of four. Pixel colors/alpha inside each crop are unchanged. Importer custom pivots retain the previous coordinate origin (some intentionally lie outside the cropped rectangle); do not reset those pivots to Center without compensating instance placement. Native Unity import confirms pivot preservation and identical local pixel coordinates. PNG/meta GUIDs and PPU/mobile settings are preserved. Existing scene/prefab files and the user's unsaved open scene were not written. Current pre-trim source backups and crop manifest: `Revision3_Trim/`. This trim does not redraw the user's current table/background edits.

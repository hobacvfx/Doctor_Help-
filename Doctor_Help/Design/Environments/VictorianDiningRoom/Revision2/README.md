# Dining room revision 2

Updated in place: `Assets/Scenes/DiningRoom_Cutscene.unity` and `Assets/2D_Assets/House_Prop/DiningRoom/DiningRoom.prefab`. Existing scene, prefab and original texture GUIDs were preserved. No DailyGameLoop or narrative changes.

Five layers: empty dining background, left chair, right chair, table with both plates/candles, foreground kitchen counter with side cooking props. Table and foreground top edges are drawn edge-on with no top-facing plane. The plates are thin edge-on rims. All four isolated PNGs have alpha transparency and retain full 1536x1024 source canvases. The prefab contains the placement/scale needed to align the extracted artwork; source PNGs can be moved independently through their corresponding SpriteRenderers.

Native Unity 6000.3.9f1 API authoring, asset import and scene/prefab reload checks passed. Play Mode verified five layers and FPS. Pixel checks verified horizontal edges, alpha, and foreground occlusion of a temporary actor probe. The camera is wider to keep the cauldron and right utensil cluster visible in portrait. Player save/services were never loaded. No Android device or narrative test was performed. Temporary Editor setup/check script was removed after successful export; Previous/ contains the original assets.

`DiningRoom_Updated.png` is the full-room native Unity assembly; `DiningRoom_PlayMode_Portrait.png` is the saved scene camera framing. Prompts.md records the built-in image_gen edits.

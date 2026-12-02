# Dinner design demo — 2026-12-01

This deliverable is a native Unity visual prototype, not an implemented dinner gameplay system. The original `Assets/Scenes/DiningRoom.unity`, its camera/layout, anchors and room prefab are preserved. A separate `Assets/Scenes/DiningRoom_DesignDemo.unity` copies the authored room and adds the UI. The existing Player_avatar under Player_Pos faces right in the demo; the existing Lv0 receptionist under Wife_Pos is the visual wife placeholder. No profile-based actor spawning was added.

## Implementation handoff — updated timing

Authoritative implementation prompt and asset manifest: `Design/DinnerImplementationHandoff/`. Latest confirmed rule: End day in Dinner is the only official day completion; both Hunger and Health decay at next-day start, never on dinner entry. Earlier timing in archived preview/validation reports is historical and superseded.

## Squirrel food art revision — 2026-12-01

Replaced `Assets/Art/Items/Dinner/Squirrel.png` with a small scorched roast portion, removing head, tail, ribs and whole-animal appearance. Built-in image_gen edit; prompt and former art archived in `SquirrelGentle/`. Final sprite 256×64, true alpha, dimensions divisible by four. Existing GUID/import settings retained, so all prefab references update. Eleven other item PNGs unchanged. Current native Edit Mode captures in `SquirrelGentle/` and top-level previews; no scene, prefab or runtime changes.

## UI revision 3 — 2026-12-01

Current previews: `Revision3/` and the top-level PNGs. Pantry now has two rows of 88×88 cells, five visible columns, and horizontal overflow. Starting inventory shows two items and eight empty frames. Empty slots show no art or quantity. The four plate/body targets are 44×44, half the prior width/height, with border, icon padding and corner X reduced proportionally. Meal targets stay aligned with the plates. Status and item art remain unchanged. Native Edit Mode checks/renders are recorded in `Revision3/Validation.txt`.

## UI revision 2 — 2026-12-01

This revision supersedes the original preview images and status styling below. Current captures are in `Revision2/` and the top-level preview PNGs. The previous Play Mode capture is archived in `Revision2/Before/`. This revision was checked with native Edit Mode renders and native Button events; no new Play Mode or Android-device run was performed. The inventory now uses the actual Office medicine popup proportions: 512×250 panel, thin ClipboardPanel border (sliced multiplier 2), 88×88 PaperSlot cells with item art and quantity only. Buy supply / End day share the footer. The four receiving targets use the actual GivenMedicineSlot square frame (multiplier 6), with no plus/MEAL/MED labels. Actor labels You/Wife were removed.

All eight statuses now have individual rough pencil circular icons, rendered at 30×30 with white 18px names beside them. Sprite files are 96×96, transparent, no mipmaps, Android/iOS ASTC4×4, at `Assets/Art/UI/DinnerStatus/`. Built-in image_gen prompts are saved in `Revision2/ArtPrompts.md`. No status bar or stretched label background remains. The 12 approved item PNGs and original room scene are byte-identical to before this revision; hash checks are recorded in `Revision2/`.

## Editable assets

- `Assets/Art/Items/Dinner/`: 12 transparent item icons, each long edge <=256px with both dimensions divisible by four, cropped with a small border. Nine side-view foods plus three health supplies. Antibiotic reuses the approved medical illustration; eleven new drawings use built-in image_gen. Prompts: ArtPrompts.md. Native imports use ASTC6x6 on Android/iOS and no mipmaps.
- `Assets/Resources/DinnerSupplies/`: 12 individual card/item prefabs. Each has the existing ClinicShopItem data component (stable ID, display name, description, price=10, icon) plus editable Image/Text/Button children. Effects and initial quantities are specified in `Assets/Data/Dinner/DinnerDesignCatalog.json`; no new runtime component/schema was added. Static preview Text values are not a dynamic data binder.
- `Assets/Resources/UI/Dinner/DinnerInterfaceDemo.prefab`: assembled UI, including the standard nested Headbar, separate head status badges, two plate food targets, two body medicine targets, inventory and supply shop.
- `DinnerInventoryPopup.prefab`: horizontal pantry, close top-right, Buy supply left and End day right on the same bottom row. Initial content is one burnt squirrel and one potato. With only two starting items, the row naturally fits without scrolling.
- `DinnerInventoryFilledPreview.prefab`: all 12 designs populated to preview horizontal overflow. This is an authoring sample, not the starting inventory.
- `DinnerSupplyShopPopup.prefab`: modal, vertically scrolling 12-item shop with image, description, price and Buy button on each nested item prefab.
- `DinnerFoodSlot.prefab` / `DinnerMedicineSlot.prefab`: separate reusable drop-target visual designs. Current demo shows both medicine targets because starting Health=7 (<8). These are visual targets; no drag/drop consumption handler was added.
- `DinnerInterfacePlatedPreview.prefab`: filled meal-slot visual variant (burnt squirrel for the player, potato for the wife), without consumption or profile changes. The default demo scene retains empty meal targets and the two starter inventory items.
- `Status/`: eight individual Hunger/Health status prefabs. `DinnerStatusGallery.prefab` presents all eight for inspection. There are no visible numeric Hunger/Health bars in the main HUD.

## Prototype interactions and limits

Native built-in Button events open/close the pantry and shop. The pantry and store use native ScrollRect/RectMask2D. End day and per-item Buy buttons have no gameplay transaction bound. FoodPlaced_Preview is only a filled-slot composition; it does not consume inventory or change stats. HUD currency numbers are design values, not reads of the player's save. Status badges and plate/body targets are placed for the authored camera; future runtime binding must follow actors/Health.

No C# gameplay scripts were added or changed in the main project. No day-flow change, stat decay, new save schema, dinner resume, purchases, consumption, daily limits or upgrade-driven wife selection was implemented. These rules are recorded in the existing AGENTS.md for the implementation step. The real game's normal bootstrap remains in force; use Editor scene/prefab view to inspect the design rather than expecting a connected dinner flow when pressing Play in the main project.

## Agreed rules

Both characters start at Hunger=7 / Health=7; stats clamp to 0..10. All 12 supplies cost 10. Food increases the internal Hunger value, while player-facing descriptions deliberately say `Reduces Hunger by ...`. Medicine has a separate body slot only while Health<8. Hunger decreases by 1.25 + elapsedDays*0.05 and Health by 1 + elapsedDays*0.05, once at the start of the next day after pressing End day (supersedes the earlier dinner-entry rule). Dinner entry does not decay stats. Quitting during dinner must resume that same dinner. All old end-of-day hooks/settlement/ads move after End day; report remains presentation of a cached clinic result. End day may be used without feeding either person. The receptionist is also the wife and uses the player's upgraded receptionist visual; appearance upgrades must preserve her stats. Health 7..<8 is included in Mild Fever to cover the initial gap in the supplied ranges. Consequences at stat 0 and the elapsed-day convention are documented for implementation in `Design/DinnerImplementationHandoff/CLAUDE_CODE_PROMPT.md` (first day 1→2 transition uses elapsedDays=1); no runtime changes are implemented here.

## Verification

Native Unity 6000.3.9f1 Edit Mode renders and isolated Play Mode prototype checks passed; see Validation.txt. Verified 12 editable item prefabs, sprite dimensions, all prices 10, starting stock, native scroll configuration, eight state designs, visible medicine targets for Health 7, no End day transition, no profile/game services, and opening/closing/reopening the visual UI. Captures are provided at 360x640, 540x960 and 720x1280; title/footer layout was visually checked and adjusted. Real player saves were not loaded. No Android device test or full narrative/gameplay flow test was performed. One-time authoring/check scripts were kept outside the main Assets folder and removed after export.

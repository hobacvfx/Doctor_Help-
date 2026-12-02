# Dinner ending — 2026-12-01

Update 2026-12-02: food placement is now a refundable reservation until End day. Plate art is a world sprite and remains visible through the three-second eating segment while the UI is hidden. Medicine remains immediate. Current drag/drop and validation details are in `../InteractionFixes/README.md`.

End day captures the selected food IDs and summed catalog HungerGain before the existing atomic day checkpoint clears Dinner. After a successful checkpoint the view hides every room canvas except the black/narration canvas, disables input, and starts Eat on each fed actor in the same frame. Eat transitions to Chew via the existing Spine actor. The room stays visible for three seconds before fading to black. No-food evenings fade immediately.

The existing narration card displays one of four Inspector-editable English lines: no food; total <=1; total >1 and <2; total >=2. Food nutritional values determine the line, independently of the stat cap. Medicine does not contribute. Narration fades in/holds/fades out using the entrance timing, then the existing advertisement and Preparation transition run.

DiningRoom now references Player_avatar_Dinner and Receptionist_Dinner. The wife still binds the player's equipped receptionist visual. Neither Spine events nor the ending presentation consume items or change stats.

Validation uses Unity 6000.3.9f1 in Library/DinnerSpineAuthoring with runtime bootstraps disabled and a separate preview save path. Native Play Mode checks cover zero food, player only, wife only, both eating simultaneously, exact totals 1 and 2, 1.25 intermediate total, three-second visibility, UI restoration after errors, presentation retry without replay, and Lv2 wife reaching Chew. Flow checks inject a failed checkpoint and double End day while presentation waits, verifying settlement once and navigation after narration. See Validation.txt. No real save is read or changed. Android device testing remains outstanding.

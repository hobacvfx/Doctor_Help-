# Dinner drag/drop and purchase feedback — 2026-12-02

Filled pantry cells drag in every direction. Empty cells and the scrollbar retain horizontal scrolling. Pantry item drags and plated-food drags share one pointer owner; wrong targets, dropping outside, pause/focus changes, and End day cancellation do not duplicate stock.

Food drop reserves one unit in `DinnerEvening.playerPreparedFoodId` / `wifePreparedFoodId`, without changing stats. Returning it to the pantry restores one unit and the empty plate target. The draft and available stock autosave together, including resume. End day adds the reserved meal's stats to the candidate before morning decay; a failed checkpoint keeps the draft and original stats. Old save fields `playerFoodId` / `wifeFoodId` remain already-consumed meals; they are not re-applied or refunded.

Each plate has a scene-authored SpriteRenderer under the table, linked to its DinnerConsumeSlot. Occupied plates hide their square frame and render food in the world. An invisible 64×44 UI image remains the drag target. This keeps meals visible when the ending hides UI canvases. Existing table/chair/actor positions are untouched.

Medicine still consumes on drop. The last medicine ID is saved for each person and its icon stays in the body slot, including when that dose raises Health past the visibility threshold. This does not apply the medicine again on resume or End day.

Successful purchases instantiate an Inspector-authored icon + `+1` template in DinnerSupplyShopPopup, above its scrolling list. It rises for 1 second, then fades for 0.5 seconds and is destroyed. Feedback does not intercept input. Closing the shop cancels its feedback. Failed purchases produce no reward effect.

Native validation: Unity 6000.3.9f1 in the isolated Library/DinnerSpineAuthoring project, 540×960 Game view, separate preview saves and no production bootstrap. Tests cover reservation/refund, JSON resume, save failure/retry and morning decay, horizontal/diagonal/vertical dragging, EventSystem raycast drops and returns, medicine at full Health, purchase quantity and 1+0.5-second effect timing, and the prepared-food ending. See Validation.txt and the retained probe source. Android touch/device testing is not covered.

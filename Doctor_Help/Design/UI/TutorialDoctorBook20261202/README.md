# Dinner status preview and Doctor Book tutorial — 2026-12-02

DinnerHud previews the current Hunger/Health plus the selected, reserved food's gains, clamped to 0–10. Both badge icon and name use that predicted value. Returning the food restores the real current-stat display. Preview does not mutate/save stats or include tomorrow's decay; the existing End day checkpoint still applies the meal.

TutorialOverlay's serialized reviewMaskColor and default now use black at alpha 0.90. The Doctor Book sequence is OpenDoctorBook → ExplainDiscoveredSymptoms (new stable ID 16) → ReviewSymptoms (existing ID 11) → CloseDoctorBook → existing medicine tutorial. The new target is the existing CURRENT PATIENT card, containing the discovered symptom list. The following target remains the Parasite Infestation disease row.

English copy is authored in FirstRunTutorial.asset. Each explanation blocks underlying input, hides the guiding hand and waits for its own Next click. TutorialOverlay tracks the action as well as review mode so confirmation cannot carry across consecutive explanation steps.

Validation.txt records native Unity 6000.3.9f1 Play Mode checks in the isolated DinnerSpineAuthoring project with separate preview save data. Tests exercise both spouses' predictive badges, unchanged real stats, reverting after refund, production book/overlay prefabs and plan data, distinct focus targets, 90% alpha, independent Next confirmations, input blocking and the existing close-book continuation. A Canvas fixture hosts the book prefab as Office does; no real player save or completion preference is changed. This is component/sequence validation, not a full Office tutorial or Android device run.

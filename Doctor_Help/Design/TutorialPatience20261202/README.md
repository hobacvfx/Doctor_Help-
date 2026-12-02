# First tutorial patient: no patience walkout — 2026-12-02

PatientSpawnPoint marks only the consultation selected by FirstRunTutorial.ChooseFirstPatient with IgnoresPatienceTimeout after initialization. The timer may reach zero, but PatientExaminationProfile.OutOfPatience stays false, so the spawn point does not emit a walkout request. DailyGameLoop also rejects a timeout request for that patient. Protection lasts for the consultation even when the tutorial completes, stops, or no longer exists. Initialize resets the flag for reused NPCs. No profile/save fields change.

Native Unity 6000.3.9f1 Edit Mode validation in the isolated DinnerSpineAuthoring project covers zero patience with protection, protection without an active tutorial, no timeout event, initialization reset, and normal-patient timeout/event delivery (6 checks). No player profile/save is loaded. This validation does not run the entire Office tutorial or departure animation on a device.

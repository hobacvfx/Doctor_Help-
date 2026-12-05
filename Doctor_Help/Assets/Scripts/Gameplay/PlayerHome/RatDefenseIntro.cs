using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    // Day 5 rat cutscene and plant defense tutorial (design 2026-12-04). Rats spawn from day 5
    // (BasementDefenseSettings.defenseStartDay); this plays once, the first time Player_Home reveals Preparation on
    // day 5, before any wave. It is not part of the day: no day change or checkpoint.
    //  1. Rat: as on day 2 (RatWireCutscene): one rat 2/3 along the pipe, the camera follows it to the generator,
    //     it bites the wire, 1 s later fade out.
    //  2. Basement: fade in on the generator, the player walks in and says his lines, the HUD fades in. One free
    //     plant (RatEater) is put in storage.
    //  3. Tutorial: plant first, then repair — shelf button (Add protection) → + in the Protection popup → Equip the
    //     free plant (top card of the shop) → close the popup → Repair. Then the player is free and the rat waves
    //     start (the first one a full wave interval later).
    // Quitting before the end replays it on the next launch (still day 5); the gift is never doubled. Completion is a
    // PlayerPrefs key, cleared with the other tutorials on profile reset.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class RatDefenseIntro : MonoBehaviour
    {
        internal const string CompletedKey = "DoctorHelp.RatDefenseTutorial.Completed";

        private enum Stage { Idle, Cutscene, PanToShelf, Shelf, AddPlant, Equip, ClosePopup, PanToGenerator, Repair, Done }

        [Header("Scene")]
        [SerializeField] private PlayerHomeMovement player;
        [SerializeField] private PlayerHomeCameraFollow cameraFollow;
        [SerializeField] private PlayerHomeCrowd crowd;
        [Tooltip("Root canvas of the scene HUD (NeighborhoodHUD): hidden in the cutscene, faded in at the basement.")]
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private TutorialOverlay overlay;
        [Tooltip("Basement defense view: shelves, protection popups, Repair button, generator model.")]
        [SerializeField] private BasementDefenseView basementDefense;

        [Header("Places (drag to adjust)")]
        [Tooltip("Basement: the player starts here (out of frame) and walks in.")]
        [SerializeField] private Transform basementEntry;
        [Tooltip("Basement: fallback stop when the generator cannot be measured (he normally stops beside it).")]
        [SerializeField] private Transform basementStand;

        [Header("Rules")]
        [Tooltip("Clinic day the cutscene plays on (rats start this day).")]
        [SerializeField, Min(1)] private int introDay = 5;
        [Tooltip("Plant kind given for free and equipped in the tutorial (BasementPlantProfile ID).")]
        [SerializeField] private string giftPlantId = "RatEater_1";

        [Header("Rat scene")]
        [SerializeField, Range(0f, .99f)] private float ratStartFraction = 2f / 3f;
        [SerializeField, Min(0f)] private float afterBreakSeconds = 1f;
        [SerializeField, Min(1f)] private float ratSceneTimeout = 25f;

        [Header("Timing")]
        [SerializeField, Min(.5f)] private float walkInTimeout = 6f;
        [SerializeField, Min(0f)] private float lineHoldSeconds = 1.5f;
        [SerializeField, Min(0f)] private float hudFadeSeconds = .5f;
        [Tooltip("Camera pans between the shelf and the generator.")]
        [SerializeField, Min(.01f)] private float panSeconds = .8f;

        [Header("Lines")]
        [Tooltip("Player lines in the basement, one bubble each.")]
        [SerializeField, TextArea(2, 4)] private string playerLines =
            "The rats are back!\nA plant on the shelf will stop them.";
        [SerializeField] private int bubbleSortingOrder = 40;

        [Header("Tutorial steps")]
        [SerializeField] private TutorialStep shelfStep = new TutorialStep
        {
            Action = TutorialAction.AddProtection,
            Instruction = "Rats bite the generator wires. Put a plant on this shelf to stop them.",
            Padding = 8
        };
        [SerializeField] private TutorialStep addStep = new TutorialStep
        {
            Action = TutorialAction.OpenPlantShop,
            Instruction = "Tap + to choose a plant.",
            Padding = 8
        };
        [SerializeField] private TutorialStep equipStep = new TutorialStep
        {
            Action = TutorialAction.EquipPlant,
            Instruction = "Here is a free Rat Eater. Equip it!",
            Padding = 8
        };
        [SerializeField] private TutorialStep closeStep = new TutorialStep
        {
            Action = TutorialAction.ClosePlantPopup,
            Instruction = "The Rat Eater eats rats that run past it.",
            Padding = 8
        };
        [SerializeField] private TutorialStep repairStep = new TutorialStep
        {
            Action = TutorialAction.RepairGenerator,
            Instruction = "Now tap Repair to fix the wires. Repairs are free.",
            Padding = 8
        };

        private PlayerProfileService profile;
        private DailyGameLoop loop;
        private Stage stage;
        private bool blockingWorld, lockedPlayer, walking, holdingWaves, preview;
        private CanvasGroup hud;
        private BasementPlantSlot shelf;
        private readonly PlayerCutsceneBubble playerBubble = new PlayerCutsceneBubble();

        internal bool IsPending { get; private set; }
        internal bool IsRunning => stage != Stage.Idle && stage != Stage.Done;

        public bool IsConfigured => player != null && cameraFollow != null && crowd != null && hudCanvas != null &&
            overlay != null && basementDefense != null && basementDefense.RepairButton != null &&
            basementDefense.Protection != null && basementDefense.Protection.ProtectionPopup != null &&
            basementDefense.Protection.ShopPopup != null && basementEntry != null && basementStand != null;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
#if UNITY_EDITOR
            preview = TutorialPreviewSession.IsActive;
#endif
            if (hudCanvas != null && !hudCanvas.TryGetComponent(out hud)) hud = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            IsPending = ShouldPlay();
            if (!IsPending) return;
            crowd.Suppressed = true; // Decided before any visitor spawns.
            SetWavesHeld(true);      // No wave may start before the tutorial is done.
        }

        private bool ShouldPlay()
        {
            if (!IsConfigured)
            {
                Debug.LogError("Rat defense intro references are incomplete; it is skipped.", this);
                return false;
            }
            if (profile == null || !profile.IsLoaded || profile.CurrentDay != introDay || loop == null || loop.SkipOnboarding)
                return false;
            return preview || PlayerPrefs.GetInt(CompletedKey) == 0;
        }

        // Called instead of the plain reveal of Preparation; returns with the player in the basement and the HUD back.
        internal async Task PlayAsync(SceneTransitionFade fade, CancellationToken token)
        {
            IsPending = false;
            stage = Stage.Cutscene;
            SetWorldBlocked(true);
            SetHud(0f);
            SetWavesHeld(true);
            player.BeginAutomaticWalk();
            walking = true;
            try
            {
                await RatWireCutscene.PlayRatAsync(fade, cameraFollow, ratStartFraction, afterBreakSeconds, ratSceneTimeout, token);
                await BasementAsync(fade, token);
            }
            catch
            {
                Finish(completed: false);
                throw;
            }
            SetWorldBlocked(false); // From here the tutorial overlay blocks the rest of the scene.
            SetPlayerLocked(true);
            BeginPlantTutorial();
        }

        private async Task BasementAsync(SceneTransitionFade fade, CancellationToken token)
        {
            await RatWireCutscene.WalkInToGeneratorAsync(fade, cameraFollow, player, basementDefense,
                basementEntry, basementStand, walkInTimeout, token);
            await SpeakPlayerAsync(token);
            player.EndAutomaticWalk();
            walking = false;

            float elapsed = 0f;
            while (elapsed < hudFadeSeconds)
            {
                SetHud(elapsed / hudFadeSeconds);
                await Awaitable.NextFrameAsync(token);
                elapsed += Time.unscaledDeltaTime;
            }
            SetHud(1f);
        }

        private async Task SpeakPlayerAsync(CancellationToken token)
        {
            var lines = RatWireCutscene.Lines(playerLines);
            var speaker = player.GetComponentInChildren<NpcDialogue>(true);
            if (lines.Length == 0) return;
            if (speaker == null) { Debug.LogWarning("Rat defense intro: the player has no dialogue for his lines.", this); return; }
            var upgrades = basementDefense.GeneratorUpgrades;
            if (player.TryGetComponent(out PlayerHomeCharacterAnimation animation) && upgrades != null &&
                upgrades.TryGetGeneratorBounds(out var generator))
                animation.SetFacing(generator.center.x > player.transform.position.x);
            playerBubble.Mount(player.transform, "Rat Defense Intro Bubble", 0f, bubbleSortingOrder, anchorToHead: true);
            await Awaitable.NextFrameAsync(token);
            foreach (var line in lines)
            {
                speaker.SpeakFor(line.Trim(), lineHoldSeconds);
                while (speaker.IsShowing) await Awaitable.NextFrameAsync(token);
            }
            playerBubble.Restore();
        }

        // Gives the free plant and points at the first empty shelf. Without a usable shelf or gift (e.g. every shelf
        // already planted in an old save), the plant part is skipped and only the repair is taught.
        private void BeginPlantTutorial()
        {
            var service = BasementDefenseService.Instance;
            shelf = null;
            if (service != null)
                foreach (var slot in basementDefense.Slots)
                    if (slot != null && slot.ProtectionButton != null && service.ShelfPlant(slot.SlotId).Kind == null)
                    { shelf = slot; break; }
            if (shelf != null && service.GrantTutorialPlant(giftPlantId) <= 0)
            {
                Debug.LogWarning($"Rat defense intro: the free '{giftPlantId}' could not be given; the plant step is skipped.", this);
                shelf = null;
            }
            if (shelf == null) { PanToGenerator(); return; }
            overlay.Block();
            cameraFollow.BeginTutorialFocus(new Vector2(shelf.ProtectionButton.transform.position.x,
                shelf.ProtectionButton.transform.position.y), panSeconds);
            stage = Stage.PanToShelf;
        }

        private void PanToGenerator()
        {
            overlay.Block();
            cameraFollow.BeginTutorialFocus(RatWireCutscene.GeneratorFocus(basementDefense, basementStand.position), panSeconds);
            stage = Stage.PanToGenerator;
        }

        private void LateUpdate()
        {
            var service = BasementDefenseService.Instance;
            var flow = basementDefense != null ? basementDefense.Protection : null;
            switch (stage)
            {
                case Stage.PanToShelf:
                    overlay.Block();
                    if (cameraFollow.TutorialFocusComplete) stage = Stage.Shelf;
                    break;
                case Stage.Shelf:
                    if (flow.ProtectionPopup.IsOpen && flow.ProtectionPopup.SlotId == shelf.SlotId) { stage = Stage.AddPlant; break; }
                    if (RatWireCutscene.TryButtonRect(shelf.ProtectionButton, out var shelfRect)) overlay.Present(shelfRect, shelfStep);
                    else overlay.Block();
                    break;
                case Stage.AddPlant:
                    if (HasShelfPlant(service)) { stage = Stage.ClosePopup; break; }
                    if (!flow.ProtectionPopup.IsOpen) { stage = Stage.Shelf; break; }
                    if (flow.ShopPopup.IsOpen) { stage = Stage.Equip; break; }
                    PresentUi(flow.ProtectionPopup.AddButton, addStep);
                    break;
                case Stage.Equip:
                    if (HasShelfPlant(service)) { stage = Stage.ClosePopup; break; }
                    if (!flow.ShopPopup.IsOpen) { stage = Stage.AddPlant; break; }
                    PresentUi(flow.ShopPopup.RevealFirstCard(), equipStep);
                    break;
                case Stage.ClosePopup:
                    if (!flow.ProtectionPopup.IsOpen && !flow.ShopPopup.IsOpen) { PanToGenerator(); break; }
                    PresentUi(flow.ShopPopup.IsOpen ? null : flow.ProtectionPopup.CloseButton, closeStep);
                    break;
                case Stage.PanToGenerator:
                    overlay.Block();
                    if (cameraFollow.TutorialFocusComplete) stage = Stage.Repair;
                    break;
                case Stage.Repair:
                    if (service == null || service.Simulation == null || !service.Simulation.GeneratorBroken)
                    {
                        Finish(completed: true);
                        break;
                    }
                    if (RatWireCutscene.TryButtonRect(basementDefense.RepairButton, out var repairRect)) overlay.Present(repairRect, repairStep);
                    else overlay.Block();
                    break;
            }
        }

        private bool HasShelfPlant(BasementDefenseService service) =>
            service != null && shelf != null && service.ShelfPlant(shelf.SlotId).Kind != null;

        private void PresentUi(UnityEngine.UI.Button button, TutorialStep step)
        {
            // Popups animate in: wait until the button is shown and usable.
            if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                overlay.Present(RatWireCutscene.ScreenRect((RectTransform)button.transform), step, handScale: .65f);
            else overlay.Block();
        }

        private void Finish(bool completed)
        {
            if (stage == Stage.Done || stage == Stage.Idle) return;
            stage = Stage.Done;
            playerBubble.Restore();
            if (overlay != null) overlay.gameObject.SetActive(false);
            if (walking && player != null) player.EndAutomaticWalk();
            walking = false;
            SetPlayerLocked(false);
            SetWorldBlocked(false);
            SetWavesHeld(false);
            if (cameraFollow != null) cameraFollow.EndTutorialFocus();
            if (crowd != null) crowd.Suppressed = false;
            SetHud(1f);
            if (completed && !preview)
            {
                PlayerPrefs.SetInt(CompletedKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void OnDisable()
        {
            Finish(completed: false);
            SetWavesHeld(false); // Also when it was pending but never played (e.g. the scene closed first).
        }

        private void SetHud(float alpha)
        {
            if (hud == null) return;
            hud.alpha = alpha;
            hud.blocksRaycasts = hud.interactable = alpha >= 1f;
        }

        private void SetWorldBlocked(bool blocked)
        {
            if (blocked == blockingWorld) return;
            blockingWorld = blocked;
            DeskActionButton.WorldBlockers = Mathf.Max(0, DeskActionButton.WorldBlockers + (blocked ? 1 : -1));
        }

        private void SetPlayerLocked(bool locked)
        {
            if (locked == lockedPlayer || player == null) return;
            lockedPlayer = locked;
            player.SetTutorialLocked(locked);
        }

        private void SetWavesHeld(bool held)
        {
            if (held == holdingWaves) return;
            holdingWaves = held;
            var service = BasementDefenseService.Instance;
            if (service != null) service.HoldWaves = held;
        }
    }
}

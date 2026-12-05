using UnityEngine;

namespace DoctorHelp
{
    // Main quest tutorial in Player_Home (design 2026-12-04), two parts, each once per profile:
    //  Day 1, right after the opening cutscene has faded into Preparation: the player is locked, the Main Objective
    //  is explained (Next), then the gold needle (Next), then the player is free.
    //  Day 2, once the power-outage cutscene and mini generator tutorial are over: the reward of the completed
    //  quest is focused with a tapping finger; everything else is blocked until it is claimed.
    // It waits for Preparation to be idle (no intro, scene load or other tutorial on the shared overlay), so it never
    // overlaps another tutorial. The flags live in the profile; quitting before the end replays the part (same day).
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class MainQuestTutorial : MonoBehaviour
    {
        private const int ObjectiveDay = 1, ClaimDay = 2;
        private enum Stage { Idle, Objective, Needle, Claim }

        [Header("Scene")]
        [SerializeField] private PlayerHomeMovement player;
        [SerializeField] private Camera sceneCamera;
        [Tooltip("Shared with the clean and mini generator tutorials.")]
        [SerializeField] private TutorialOverlay overlay;
        [Tooltip("Owns the gold needle (FirstDayGuide, created under it at runtime).")]
        [SerializeField] private NeighborhoodView neighborhood;
        [SerializeField] private FirstDayIntro firstDayIntro;
        [SerializeField] private PowerOutageIntro powerOutageIntro;
        [Tooltip("HUD rectangles framed by the day 1 objective step (Main Objective heading and quest text).")]
        [SerializeField] private RectTransform[] objectiveArea = new RectTransform[0];
        [Tooltip("Reward text of the main quest in the HUD.")]
        [SerializeField] private MainQuestRewardText reward;

        [Header("Steps")]
        [SerializeField] private TutorialStep objectiveStep = new TutorialStep
        {
            Action = TutorialAction.ExplainMainObjective,
            Instruction = "This is your main objective. Complete it to get a reward.",
            Padding = 8
        };
        [SerializeField] private TutorialStep needleStep = new TutorialStep
        {
            Action = TutorialAction.ExplainQuestNeedle,
            Instruction = "This needle points to your quest location.",
            Padding = 16
        };
        [SerializeField] private TutorialStep claimStep = new TutorialStep
        {
            Action = TutorialAction.ClaimMainQuestReward,
            Instruction = "Claim your reward.",
            Padding = 8
        };
        [SerializeField, Min(.1f)] private float claimHandScale = .65f;
        [Tooltip("The needle step is skipped if the needle cannot be shown within this time.")]
        [SerializeField, Min(.5f)] private float needleTimeout = 3f;

        private PlayerProfileService profile;
        private DailyGameLoop loop;
        private Stage stage;
        private bool lockedPlayer, blockingWorld;
        private float needleWaited;
        private FirstDayGuide guide;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
        }

        public bool IsConfigured => player != null && sceneCamera != null && overlay != null && neighborhood != null &&
            objectiveArea != null && objectiveArea.Length > 0 && reward != null;

        private void LateUpdate()
        {
            if (stage == Stage.Idle)
            {
                TryBegin();
                return;
            }
            // Only the tutorial's own steps can move the day on; anything else (profile reset, scene change) stops it.
            if (!CanRun())
            {
                Stop();
                return;
            }
            switch (stage)
            {
                case Stage.Objective:
                    if (!TryGetObjectiveRect(out var area)) { overlay.Block(); break; }
                    overlay.Present(area, objectiveStep, showHand: false);
                    if (overlay.ReviewConfirmed) BeginNeedle();
                    break;
                case Stage.Needle:
                    if (guide != null && guide.TryGetArrowScreenRect(sceneCamera, out var needle))
                    {
                        // The caption and Next go above the player, not over his face.
                        overlay.Present(needle, needleStep, captionAvoidanceArea: PlayerScreenRect(needle), showHand: false);
                        if (overlay.ReviewConfirmed) Complete(claimPart: false);
                        break;
                    }
                    overlay.Block();
                    needleWaited += Time.unscaledDeltaTime;
                    if (needleWaited >= needleTimeout)
                    {
                        Debug.LogWarning("Main quest tutorial: the quest needle is not shown; its explanation is skipped.", this);
                        Complete(claimPart: false);
                    }
                    break;
                case Stage.Claim:
                    // The tap went through the opening to the reward: claiming starts the coin flight.
                    if (profile.MainQuestRewardAnimating || !profile.MainObjectiveReady) { Complete(claimPart: true); break; }
                    if (reward.TryGetScreenBounds(out var bounds))
                        overlay.Present(bounds, claimStep, handScale: claimHandScale);
                    else overlay.Block();
                    break;
            }
        }

        private bool CanRun() => profile != null && profile.IsLoaded && loop != null && !loop.SkipOnboarding &&
            ClinicShopPopup.CanInteract(loop);

        private void TryBegin()
        {
            if (!IsConfigured || !CanRun() || overlay.gameObject.activeSelf || player.IsRiding || player.IsActionLocked ||
                player.IsTutorialLocked || player.IsWalkingAutomatically) return;
            if (profile.CurrentDay == ObjectiveDay && !profile.MainQuestTutorialSeen)
            {
                if (firstDayIntro != null && firstDayIntro.IsPending) return;
                Lock();
                stage = Stage.Objective;
            }
            else if (profile.CurrentDay == ClaimDay && !profile.MainQuestClaimTutorialSeen)
            {
                if (powerOutageIntro != null && (powerOutageIntro.IsPending || powerOutageIntro.IsRunning)) return;
                if (profile.MainQuestRewardAnimating) return;
                if (!profile.MainObjectiveReady)
                {
                    // Nothing to claim (the reward was already taken): there is nothing to teach.
                    profile.MarkMainQuestTutorialSeen(claimPart: true);
                    return;
                }
                Lock();
                stage = Stage.Claim;
            }
        }

        private void BeginNeedle()
        {
            stage = Stage.Needle;
            needleWaited = 0f;
            guide = neighborhood.GetComponentInChildren<FirstDayGuide>();
            if (guide != null) guide.ShowDuringTutorial = true;
        }

        private void Complete(bool claimPart)
        {
            profile.MarkMainQuestTutorialSeen(claimPart);
            Stop();
        }

        private void Lock()
        {
            lockedPlayer = true;
            player.SetTutorialLocked(true);
            blockingWorld = true;
            DeskActionButton.WorldBlockers++;
        }

        private void Stop()
        {
            stage = Stage.Idle;
            if (guide != null) guide.ShowDuringTutorial = false;
            guide = null;
            if (overlay != null) overlay.gameObject.SetActive(false);
            if (lockedPlayer && player != null) player.SetTutorialLocked(false);
            lockedPlayer = false;
            if (blockingWorld) DeskActionButton.WorldBlockers = Mathf.Max(0, DeskActionButton.WorldBlockers - 1);
            blockingWorld = false;
        }

        private void OnDisable()
        {
            if (stage != Stage.Idle) Stop();
        }

        private SpriteRenderer[] playerArt;

        // Screen rectangle covering the player art and the needle.
        private Rect PlayerScreenRect(Rect needle)
        {
            if (playerArt == null) playerArt = player.GetComponentsInChildren<SpriteRenderer>(true);
            var rect = needle;
            foreach (var art in playerArt)
            {
                if (art == null || !art.enabled || !art.gameObject.activeInHierarchy || art.sprite == null) continue;
                var bounds = art.bounds;
                Vector3 min = sceneCamera.WorldToScreenPoint(bounds.min), max = sceneCamera.WorldToScreenPoint(bounds.max);
                if (min.z <= 0f || max.z <= 0f) continue;
                rect = Rect.MinMaxRect(Mathf.Min(rect.xMin, min.x, max.x), Mathf.Min(rect.yMin, min.y, max.y),
                    Mathf.Max(rect.xMax, min.x, max.x), Mathf.Max(rect.yMax, min.y, max.y));
            }
            return rect;
        }

        // Union of the objective rectangles on screen; the HUD canvas may be overlay or camera space.
        private bool TryGetObjectiveRect(out Rect rect)
        {
            rect = default;
            bool any = false;
            var corners = new Vector3[4];
            foreach (var area in objectiveArea)
            {
                if (area == null || !area.gameObject.activeInHierarchy) continue;
                var canvas = area.GetComponentInParent<Canvas>();
                var root = canvas != null ? canvas.rootCanvas : null;
                var camera = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                area.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    rect = any ? Rect.MinMaxRect(Mathf.Min(rect.xMin, screen.x), Mathf.Min(rect.yMin, screen.y),
                        Mathf.Max(rect.xMax, screen.x), Mathf.Max(rect.yMax, screen.y)) : new Rect(screen, Vector2.zero);
                    any = true;
                }
            }
            return any && rect.width > 0f && rect.height > 0f;
        }
    }
}

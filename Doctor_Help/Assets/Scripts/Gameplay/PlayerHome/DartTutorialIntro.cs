using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    // Day 4 dart booth cutscene and Dart tutorial (design 2026-12-03). While it is due, Preparation of day 4 opens in
    // the Street instead of Player_Home (PreparationState entry scene); the day itself is untouched. Plays once per
    // profile (dartTutorialSeen, saved when the last explanation is closed); quitting earlier replays it next launch.
    //  1. Fade in on the dart booth with no walker on stage; the Street merchant calls the player over, line by line.
    //  2. The player walks in from the right, stops at the booth and says "Let me play!".
    //  3. The Dart minigame opens in tutorial mode: dart count (Next) → one balloon (Next) → a finger drags from the
    //     Throw Dart button to the middle of the screen until the first dart is thrown → once it lands, the wind
    //     (Next). The throw is a normal one: it uses one of the day's darts and pays out as usual.
    // Afterwards the minigame stays open as usual and the player is free in the Street.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class DartTutorialIntro : MonoBehaviour
    {
        internal const string SceneName = "Street";
        private const int IntroDay = 4;

        private enum Stage { Idle, Cutscene, OpeningGame, Count, Balloon, Aim, Landing, Wind, Done }

        [Header("Scene")]
        [SerializeField] private PlayerHomeMovement player;
        [SerializeField] private PlayerHomeCameraFollow cameraFollow;
        [SerializeField] private PlayerHomeCrowd crowd;
        [Tooltip("Root canvas of the scene HUD (NeighborhoodHUD): hidden during the cutscene.")]
        [SerializeField] private Canvas hudCanvas;
        [Tooltip("Black cover of this cutscene: black from the first frame, faded in and out by the intro.")]
        [SerializeField] private SceneTransitionFade fade;
        [SerializeField] private TutorialOverlay overlay;
        [SerializeField] private DartMinigameEntrance dartBooth;
        [Tooltip("The Street merchant at the dart booth, who calls the player over.")]
        [SerializeField] private NpcDialogue merchant;

        [Header("Places (drag to adjust)")]
        [Tooltip("Camera centre while the cutscene plays (the dart booth).")]
        [SerializeField] private Transform cameraSpot;
        [Tooltip("The player starts here, out of frame, and walks in.")]
        [SerializeField] private Transform playerStart;
        [Tooltip("Where the player stops at the booth.")]
        [SerializeField] private Transform playerStop;

        [Header("Timing")]
        [SerializeField, Min(0f)] private float startPause = .5f;
        [Tooltip("Each line stays this long once fully typed.")]
        [SerializeField, Min(0f)] private float lineHoldSeconds = 1.5f;
        [SerializeField, Min(.5f)] private float walkInTimeout = 8f;
        [Tooltip("Pause after the player's line, before the minigame opens.")]
        [SerializeField, Min(0f)] private float openPause = .3f;

        [Header("Player bubble")]
        [SerializeField] private int bubbleSortingOrder = 40;
        [Tooltip("Raises the player's bubble above his head, in world units.")]
        [SerializeField, Min(0f)] private float playerBubbleLift = 3f;
        [Tooltip("Moves the player's bubble right (in the avatar's units) so its tail sits over his head.")]
        [SerializeField] private float playerBubbleShift = 2.4f;

        [Header("Lines")]
        [Tooltip("Merchant lines: every line is its own turn, shown after the previous one.")]
        [SerializeField, TextArea(2, 4)] private string merchantLines = "Come here! Come here!\nPlay a game and win prizes!";
        [SerializeField, TextArea(1, 3)] private string playerLine = "Let me play!";

        [Header("Tutorial steps")]
        [Tooltip("{0} is replaced by the darts left today.")]
        [SerializeField] private TutorialStep countStep = new TutorialStep
        {
            Action = TutorialAction.ExplainDartCount,
            Instruction = "You have {0} throws.",
            Padding = 14
        };
        [SerializeField] private TutorialStep balloonStep = new TutorialStep
        {
            Action = TutorialAction.ExplainDartBalloon,
            Instruction = "Throw darts to pop the balloons.",
            Padding = 10
        };
        [SerializeField] private TutorialStep aimStep = new TutorialStep
        {
            Action = TutorialAction.AimDart,
            Instruction = "Drag to aim and release to throw.",
            Padding = 10
        };
        [SerializeField] private TutorialStep windStep = new TutorialStep
        {
            Action = TutorialAction.ExplainDartWind,
            Instruction = "The wind will push your dart off course. Take the wind into account when you throw.",
            Padding = 0
        };
        [Tooltip("Wind step: the focus is the middle of the screen, this fraction of its width and height.")]
        [SerializeField] private Vector2 windFocus = new Vector2(.8f, .45f);

        private PlayerProfileService profile;
        private DailyGameLoop loop;
        private CanvasGroup hud;
        private Stage stage;
        private bool blockingWorld, walking;
        private DartMinigame game;
        private TutorialStep shownCount;
        private readonly PlayerCutsceneBubble playerBubble = new PlayerCutsceneBubble();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        internal bool IsPending { get; private set; }

        public bool IsConfigured => player != null && cameraFollow != null && crowd != null && hudCanvas != null &&
            fade != null && fade.IsConfigured && overlay != null && dartBooth != null && merchant != null &&
            cameraSpot != null && playerStart != null && playerStop != null;

        // Read by the day flow to open Preparation in the Street (no scene object needed).
        internal static bool IsDue(PlayerProfileService profile, DailyGameLoop loop) =>
            profile != null && profile.IsLoaded && profile.CurrentDay == IntroDay && !profile.DartTutorialSeen &&
            !profile.HasPendingDinner && loop != null && !loop.SkipOnboarding;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
            if (!IsDue(profile, loop)) return;
            if (!IsConfigured)
            {
                Debug.LogError("Dart tutorial intro references are incomplete; it is skipped.", this);
                return;
            }
            IsPending = true;
            // Black from the first frame and nobody else on stage.
            fade.CoverNow();
            crowd.Suppressed = true;
            if (!hudCanvas.TryGetComponent(out hud)) hud = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            SetHud(0f);
            SetWorldBlocked(true);
        }

        private async void Start()
        {
            if (!IsPending) return;
            IsPending = false;
            stage = Stage.Cutscene;
            try
            {
                // The day flow places the player at the Street entrance once the scene has loaded: wait for it.
                while (loop != null && loop.IsTransitioning) await Awaitable.NextFrameAsync(lifetime.Token);
                await Awaitable.NextFrameAsync(lifetime.Token);
                await CutsceneAsync(lifetime.Token);
                SetHud(1f); // The minigame hides the HUD canvas itself and brings it back when closed.
                stage = Stage.OpeningGame;
                dartBooth.OpenNow();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(completed: false);
            }
        }

        private async Task CutsceneAsync(CancellationToken token)
        {
            player.BeginAutomaticWalk(); // Ignores the player's input; walks only where this script sends it.
            walking = true;
            player.PlaceAtEntrance(playerStart.position);
            cameraFollow.BeginTutorialFocus(cameraSpot.position, .01f);
            await Awaitable.NextFrameAsync(token); // The camera settles in LateUpdate before the reveal.
            await fade.RevealAsync(token);
            await WaitAsync(startPause, token);

            foreach (var line in Lines(merchantLines))
            {
                merchant.SpeakFor(line, lineHoldSeconds);
                while (merchant.IsShowing) await Awaitable.NextFrameAsync(token);
            }

            float target = playerStop.position.x;
            player.SetAutomaticDestination(target);
            float until = Time.unscaledTime + walkInTimeout;
            while (Mathf.Abs(player.Position.x - target) > .05f && Time.unscaledTime < until)
                await Awaitable.NextFrameAsync(token);
            player.SetAutomaticDestination(null);
            var animation = player.GetComponent<PlayerHomeCharacterAnimation>();
            if (animation != null) animation.SetFacing(merchant.transform.position.x > player.transform.position.x);
            await Awaitable.NextFrameAsync(token); // The art flips in LateUpdate.

            var husband = player.GetComponentInChildren<NpcDialogue>(true);
            if (husband == null) Debug.LogWarning("Dart tutorial intro: the player has no dialogue for his line.", this);
            else if (!string.IsNullOrWhiteSpace(playerLine))
            {
                playerBubble.Mount(player.transform, "Dart Intro Bubble", playerBubbleShift, bubbleSortingOrder);
                var text = playerLine.Trim();
                husband.SpeakFor(text, lineHoldSeconds, worldLift: playerBubbleLift);
                while (husband.IsShowing) await Awaitable.NextFrameAsync(token);
                playerBubble.Restore();
            }
            await WaitAsync(openPause, token);
        }

        private void LateUpdate()
        {
            if (stage < Stage.OpeningGame || stage == Stage.Done) return;
            var current = DartMinigame.Current;
            if (stage == Stage.OpeningGame)
            {
                if (current == null || !current.IsStarted) return;
                game = current;
                game.DartThrown += OnDartThrown;
                stage = game.DartsRemaining > 0 && game.FirstAvailableBalloon != null ? Stage.Count : Stage.Wind;
            }
            // Closed by something else before the end: give up quietly, it plays again next launch.
            if (game == null || current != game) { Finish(completed: false); return; }

            var camera = game.GameCamera;
            switch (stage)
            {
                case Stage.Count:
                    var count = game.DartCountArea;
                    if (count == null) { stage = Stage.Balloon; break; }
                    overlay.Present(ScreenRect(count), CountStep(game.DartsRemaining));
                    if (overlay.ReviewConfirmed) stage = Stage.Balloon;
                    break;
                case Stage.Balloon:
                    var balloon = game.FirstAvailableBalloon;
                    if (balloon == null || !TryScreenRect(balloon.VisualBounds, camera, out var balloonRect))
                    { stage = Stage.Aim; break; }
                    overlay.Present(balloonRect, balloonStep, showHand: false);
                    if (overlay.ReviewConfirmed) stage = Stage.Aim;
                    break;
                case Stage.Aim:
                    var throwButton = game.ThrowButton;
                    if (game.DartsRemaining <= 0 || throwButton == null) { stage = Stage.Wind; break; }
                    if (!throwButton.isActiveAndEnabled) { overlay.Block(); break; }
                    var safe = ScreenSafeArea.Current;
                    overlay.Present(ScreenRect((RectTransform)throwButton.transform), aimStep, dragTo: safe.center);
                    break;
                case Stage.Landing:
                    overlay.Block(); // Transparent: the landing stays visible, taps wait.
                    if (!game.DartInFlight) stage = Stage.Wind;
                    break;
                case Stage.Wind:
                    var screen = new Rect(0, 0, Screen.width, Screen.height);
                    var size = Vector2.Scale(screen.size, windFocus);
                    overlay.Present(new Rect(screen.center - size * .5f, size), windStep, showHand: false);
                    if (overlay.ReviewConfirmed) Finish(completed: true);
                    break;
            }
        }

        private TutorialStep CountStep(int darts)
        {
            if (shownCount == null)
                shownCount = new TutorialStep
                {
                    Action = countStep.Action, Padding = countStep.Padding, HandOffset = countStep.HandOffset
                };
            string text = countStep.Instruction ?? string.Empty;
            shownCount.Instruction = text.Contains("{0}") ? string.Format(text, darts) : text;
            return shownCount;
        }

        private void OnDartThrown()
        {
            if (stage == Stage.Aim) stage = Stage.Landing;
        }

        private void Finish(bool completed)
        {
            if (stage == Stage.Done) return;
            stage = Stage.Done;
            IsPending = false;
            if (game != null) game.DartThrown -= OnDartThrown;
            game = null;
            if (overlay != null) overlay.gameObject.SetActive(false);
            playerBubble.Restore();
            if (walking && player != null)
            {
                player.SetAutomaticDestination(null);
                player.EndAutomaticWalk();
            }
            walking = false;
            if (cameraFollow != null) cameraFollow.SnapToTarget();
            if (crowd != null) crowd.Suppressed = false;
            if (fade != null) fade.Clear();
            SetHud(1f);
            SetWorldBlocked(false);
            if (completed && profile != null) profile.MarkDartTutorialSeen();
        }

        private void OnDisable()
        {
            lifetime.Cancel();
            if (IsPending || stage != Stage.Idle) Finish(completed: false);
        }

        private void OnDestroy() => lifetime.Dispose();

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

        private static string[] Lines(string text) => string.IsNullOrWhiteSpace(text)
            ? Array.Empty<string>()
            : text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n').Split('\n');

        private static async Task WaitAsync(float seconds, CancellationToken token)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) await Awaitable.NextFrameAsync(token);
        }

        private static bool TryScreenRect(Bounds bounds, Camera camera, out Rect rect)
        {
            rect = default;
            if (camera == null) return false;
            Vector2 min = camera.WorldToScreenPoint(bounds.min);
            Vector2 max = camera.WorldToScreenPoint(bounds.max);
            rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            return rect.width > 0 && rect.height > 0;
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}

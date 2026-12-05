using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    // Power-outage cutscene, Repair and mini generator tutorial (design 2026-12-02, cutscene redone 2026-12-04).
    // Plays once, the first time Player_Home reveals Preparation on day 2 (right after End day of day 1). It is not
    // part of the day: the day counter and checkpoints are untouched, and day 2 Preparation goes on in the basement.
    //  1. Rat: fade in on the water pipe, the generator running. One ordinary rat, already 2/3 of the way, runs the
    //     rest of the pipe under the normal rules with the camera following it, and bites the generator wire.
    //     1 s after the wire snaps: fade out (RatWireCutscene).
    //  2. Reception: fade in, no visitor or Ghost on stage, the floor 1 lamps flicker and go dark, the receptionist
    //     (wife) says her lines, the player runs out of frame to the left, fade out.
    //  3. Basement: fade in on the generator, the player walks in from the right to beside it and says his lines,
    //     the HUD fades in.
    //  4. Tutorial: Repair (tapping hand, repairs are free) → the camera pans to the mini generator while the player
    //     walks to the basement stand → Use with its
    //     explanation → minigame: two fingers tap the buttons (Next) → the round → Claim. Then the minigame closes and
    //     the player is free, in the basement.
    // Quitting before the reward replays it on the next launch (still day 2); the replay starts with intact wiring.
    // Completion is a PlayerPrefs key like the other tutorials, cleared with them on profile reset.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class PowerOutageIntro : MonoBehaviour
    {
        internal const string CompletedKey = "DoctorHelp.PowerOutageTutorial.Completed";
        private const int IntroDay = 2;

        private enum Stage { Idle, Cutscene, Repair, PanToMiniGenerator, UseGenerator, ExplainTaps, Play, Claim, Closing, Done }

        [Header("Scene")]
        [SerializeField] private PlayerHomeMovement player;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private PlayerHomeCameraFollow cameraFollow;
        [SerializeField] private PlayerHomeCrowd crowd;
        [SerializeField] private HomePowerLights homeLights;
        [Tooltip("Lamps that flicker and go dark (Light_Tang_1). They must be listed in HomePowerLights.")]
        [SerializeField] private Renderer[] outageLights = Array.Empty<Renderer>();
        [Tooltip("Root canvas of the scene HUD (NeighborhoodHUD): hidden in the cutscene, faded in at the basement.")]
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private TutorialOverlay overlay;
        [Tooltip("Basement defense view: its Repair button and generator model.")]
        [SerializeField] private BasementDefenseView basementDefense;
        [SerializeField] private MiniGeneratorEntrance miniGenerator;
        [Tooltip("The mini generator art; the camera pans to it after the repair.")]
        [SerializeField] private Renderer miniGeneratorArt;
        [Tooltip("VFX_Click, played where a tutorial finger taps a minigame button.")]
        [SerializeField] private ParticleSystem clickEffect;
        [SerializeField, Min(.01f)] private float clickEffectScale = 1f;
        [SerializeField] private int clickEffectSortingOrder = 50;

        [Header("Places (drag to adjust)")]
        [Tooltip("Where the player stands at reception when the cutscene opens.")]
        [SerializeField] private Transform receptionSpot;
        [Tooltip("Basement: the player starts here (out of frame) and walks in.")]
        [SerializeField] private Transform basementEntry;
        [Tooltip("Basement: where the player stands by the mini generator (he first walks in beside the generator).")]
        [SerializeField] private Transform basementStand;

        [Header("Rat scene")]
        [Tooltip("How far along the pipe the rat already is when the scene fades in (2/3: only the end is filmed).")]
        [SerializeField, Range(0f, .99f)] private float ratStartFraction = 2f / 3f;
        [Tooltip("Fade out this long after the wire snaps.")]
        [SerializeField, Min(0f)] private float afterBreakSeconds = 1f;
        [Tooltip("Safety: leave the rat scene after this long even if the wire is still intact.")]
        [SerializeField, Min(1f)] private float ratSceneTimeout = 25f;

        [Header("Timing")]
        [Tooltip("Pause in the dark before the receptionist speaks.")]
        [SerializeField, Min(0f)] private float darkPause = .6f;
        [Tooltip("Each line stays this long once fully typed.")]
        [SerializeField, Min(0f)] private float lineHoldSeconds = 1.5f;
        [Tooltip("Fade out at the latest this long after the player starts running, even if still in frame.")]
        [SerializeField, Min(.5f)] private float exitTimeout = 4f;
        [SerializeField, Min(.5f)] private float walkInTimeout = 6f;
        [SerializeField, Min(0f)] private float hudFadeSeconds = .5f;
        [Tooltip("Camera pan from the generator to the mini generator after the repair.")]
        [SerializeField, Min(.01f)] private float panSeconds = 1f;
        [Tooltip("After Claim: time for the electricity icons to land before the minigame closes.")]
        [SerializeField, Min(0f)] private float closeDelaySeconds = 1.5f;

        [Header("Lines")]
        [Tooltip("Receptionist lines: every line is its own turn, shown after the previous one.")]
        [SerializeField, TextArea(2, 4)] private string receptionistLines =
            "Look like we ran out of power.\nCan you check the mini generator?";
        [Tooltip("Player lines in the basement, one bubble each.")]
        [SerializeField, TextArea(2, 4)] private string playerLines = "There's a rat chewing the wires.\nLet's fix this.";
        [SerializeField] private int bubbleSortingOrder = 40;

        [Header("Tutorial steps")]
        [SerializeField] private TutorialStep repairStep = new TutorialStep
        {
            Action = TutorialAction.RepairGenerator,
            Instruction = "Tap Repair to fix the wires. Repairs are free.",
            Padding = 8
        };
        [SerializeField] private TutorialStep useStep = new TutorialStep
        {
            Action = TutorialAction.UseMiniGenerator,
            Instruction = "Use the Mini Generator when you need electricity right away.",
            Padding = 8
        };
        [Tooltip("Shown when the minigame opens: two fingers tap the buttons, Next starts the play.")]
        [SerializeField] private TutorialStep tapsStep = new TutorialStep
        {
            Action = TutorialAction.ExplainMiniGeneratorTaps,
            Instruction = "Tap rapidly on both buttons to gain electricity",
            Padding = 12
        };
        [Tooltip("While the round is played: the two fingers keep tapping, no caption.")]
        [SerializeField] private TutorialStep playStep = new TutorialStep
        {
            Action = TutorialAction.PlayMiniGenerator,
            Padding = 12
        };
        [SerializeField] private TutorialStep claimStep = new TutorialStep
        {
            Action = TutorialAction.ClaimMiniGeneratorReward,
            Instruction = "Claim your electricity!",
            Padding = 8
        };
        [Tooltip("Same step when the round gave +0: the popup is the 'too slow' notice and its button closes it.")]
        [SerializeField] private TutorialStep closeStep = new TutorialStep
        {
            Action = TutorialAction.ClaimMiniGeneratorReward,
            Instruction = "Too slow this time. Close the notice.",
            Padding = 8
        };

        private PlayerProfileService profile;
        private DailyGameLoop loop;
        private Stage stage;
        private bool blockingWorld, lockedPlayer, walking, holdingWaves, preview;
        private MiniGeneratorMinigame game;
        private float closeAt, walkUntil;
        private CanvasGroup hud;
        private readonly PlayerCutsceneBubble playerBubble = new PlayerCutsceneBubble();

        internal bool IsPending { get; private set; }
        // From the cutscene until the mini generator tutorial ends (PlayAsync returns earlier, at the basement).
        internal bool IsRunning => stage != Stage.Idle && stage != Stage.Done;

        public bool IsConfigured => player != null && sceneCamera != null && cameraFollow != null && crowd != null &&
            homeLights != null && hudCanvas != null && overlay != null && basementDefense != null &&
            basementDefense.RepairButton != null && miniGenerator != null && miniGenerator.ActionButton != null &&
            miniGeneratorArt != null && receptionSpot != null && basementEntry != null && basementStand != null;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
#if UNITY_EDITOR
            preview = TutorialPreviewSession.IsActive;
#endif
            // The HUD prefab has no CanvasGroup of its own; the fade needs one.
            if (hudCanvas != null && !hudCanvas.TryGetComponent(out hud)) hud = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            IsPending = ShouldPlay();
            // Decided before any visitor spawns, so nobody but the receptionist is ever on stage.
            if (IsPending) crowd.Suppressed = true;
        }

        private bool ShouldPlay()
        {
            if (!IsConfigured)
            {
                Debug.LogError("Power-outage intro references are incomplete; it is skipped.", this);
                return false;
            }
            if (profile == null || !profile.IsLoaded || profile.CurrentDay != IntroDay || loop == null || loop.SkipOnboarding)
                return false;
            return preview || PlayerPrefs.GetInt(CompletedKey) == 0;
        }

        // Called instead of the plain reveal of Preparation. Returns once the player stands in the basement with the
        // HUD back; the tutorial then runs on its own and Preparation (day 2) is already in place behind it.
        internal async Task PlayAsync(SceneTransitionFade fade, CancellationToken token)
        {
            IsPending = false;
            stage = Stage.Cutscene;
            SetWorldBlocked(true);
            SetHud(0f);
            SetWavesHeld(true);
            player.BeginAutomaticWalk(); // Ignores the player's input from the first frame on stage.
            walking = true;
            try
            {
                await RatWireCutscene.PlayRatAsync(fade, cameraFollow, ratStartFraction, afterBreakSeconds, ratSceneTimeout, token);
                await ReceptionAsync(fade, token);
                await BasementAsync(fade, token);
            }
            catch
            {
                Finish(completed: false);
                throw;
            }
            SetWorldBlocked(false); // From here the tutorial overlay is what blocks the rest of the scene.
            SetPlayerLocked(true);
            stage = Stage.Repair;
        }

        private async Task ReceptionAsync(SceneTransitionFade fade, CancellationToken token)
        {
            player.PlaceAtEntrance(receptionSpot.position);
            cameraFollow.SnapToTarget();
            await Awaitable.NextFrameAsync(token);
            await fade.RevealAsync(token);

            homeLights.BeginOutage(outageLights);
            while (!homeLights.OutageDark) await Awaitable.NextFrameAsync(token);
            await RatWireCutscene.WaitAsync(darkPause, token);

            var receptionist = crowd.CurrentReceptionist;
            var dialogue = receptionist != null ? receptionist.GetComponent<NpcDialogue>() : null;
            if (dialogue == null) Debug.LogWarning("Power-outage intro: no receptionist dialogue to speak the lines.", this);
            else
                foreach (var line in RatWireCutscene.Lines(receptionistLines))
                {
                    dialogue.SpeakFor(line, lineHoldSeconds);
                    while (dialogue.IsShowing) await Awaitable.NextFrameAsync(token);
                }

            // The camera stays while the player runs out of frame to the left.
            cameraFollow.BeginTutorialFocus(sceneCamera.transform.position, .01f);
            player.SetAutomaticDestination(FrameEdgeX(left: true) - 4f);
            float until = Time.unscaledTime + exitTimeout;
            // The art is wider than the body collider: wait until the whole figure has left the frame.
            while (player.HitBounds.max.x > FrameEdgeX(left: true) - 1.5f && Time.unscaledTime < until)
                await Awaitable.NextFrameAsync(token);
            await fade.CoverAsync(token);
            player.SetAutomaticDestination(null);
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

        // "There's a rat chewing the wires." / "Let's fix this." over the player's head, facing the generator.
        private async Task SpeakPlayerAsync(CancellationToken token)
        {
            var lines = RatWireCutscene.Lines(playerLines);
            var speaker = player.GetComponentInChildren<NpcDialogue>(true);
            if (lines.Length == 0) return;
            if (speaker == null) { Debug.LogWarning("Power-outage intro: the player has no dialogue for his lines.", this); return; }
            var upgrades = basementDefense.GeneratorUpgrades;
            if (player.TryGetComponent(out PlayerHomeCharacterAnimation animation) && upgrades != null &&
                upgrades.TryGetGeneratorBounds(out var generator))
                animation.SetFacing(generator.center.x > player.transform.position.x);
            playerBubble.Mount(player.transform, "Power Outage Intro Bubble", 0f, bubbleSortingOrder, anchorToHead: true);
            await Awaitable.NextFrameAsync(token); // The art flips in LateUpdate.
            foreach (var line in lines)
            {
                speaker.SpeakFor(line.Trim(), lineHoldSeconds);
                while (speaker.IsShowing) await Awaitable.NextFrameAsync(token);
            }
            playerBubble.Restore();
        }

        private void LateUpdate()
        {
            switch (stage)
            {
                case Stage.Repair:
                    var service = BasementDefenseService.Instance;
                    if (service == null || service.Simulation == null || !service.Simulation.GeneratorBroken)
                    {
                        // Repaired (or nothing to repair): pan to the mini generator before pointing at Use.
                        overlay.Block();
                        cameraFollow.BeginTutorialFocus(miniGeneratorArt.bounds.center, panSeconds);
                        // The player walks over with the camera, to stand beside the mini generator.
                        SetPlayerLocked(false);
                        player.BeginAutomaticWalk();
                        player.SetAutomaticDestination(basementStand.position.x);
                        walking = true;
                        walkUntil = Time.unscaledTime + walkInTimeout;
                        stage = Stage.PanToMiniGenerator;
                        break;
                    }
                    if (RatWireCutscene.TryButtonRect(basementDefense.RepairButton, out var repairRect))
                        overlay.Present(repairRect, repairStep);
                    else overlay.Block();
                    break;
                case Stage.PanToMiniGenerator:
                    overlay.Block();
                    if (!cameraFollow.TutorialFocusComplete) break;
                    if (Mathf.Abs(player.Position.x - basementStand.position.x) > .05f && Time.unscaledTime < walkUntil) break;
                    player.EndAutomaticWalk();
                    walking = false;
                    SetPlayerLocked(true);
                    stage = Stage.UseGenerator;
                    break;
                case Stage.UseGenerator:
                    if (MiniGeneratorMinigame.Current != null) { BeginMinigame(MiniGeneratorMinigame.Current); break; }
                    if (RatWireCutscene.TryButtonRect(miniGenerator.ActionButton, out var useRect))
                        overlay.Present(useRect, useStep);
                    else overlay.Block();
                    break;
                case Stage.ExplainTaps:
                case Stage.Play:
                case Stage.Claim:
                    if (game == null || !game.isActiveAndEnabled) { LeaveMinigame(); break; }
                    UpdateMinigameStep();
                    break;
                case Stage.Closing:
                    if (Time.unscaledTime < closeAt) break;
                    if (game != null) game.Close();
                    Finish(completed: true);
                    break;
            }
        }

        private void BeginMinigame(MiniGeneratorMinigame current)
        {
            game = current;
            game.RewardClaimed += OnRewardClaimed;
            stage = Stage.ExplainTaps;
        }

        // The minigame was closed by something else before the reward: point at Use again.
        private void LeaveMinigame()
        {
            if (game != null) game.RewardClaimed -= OnRewardClaimed;
            game = null;
            stage = Stage.UseGenerator;
        }

        private void UpdateMinigameStep()
        {
            var camera = game.GameCamera;
            switch (stage)
            {
                // The explanation blocks the buttons until Next (the overlay takes every tap while it waits for Next),
                // so the round cannot start before the player has read it. Present first: it resets Next.
                case Stage.ExplainTaps:
                    PresentTaps(camera, tapsStep);
                    if (overlay.ReviewConfirmed) stage = Stage.Play;
                    break;
                case Stage.Play:
                    if (game.Phase == MiniGeneratorPhase.Reward) { stage = Stage.Claim; break; }
                    PresentTaps(camera, playStep);
                    break;
                case Stage.Claim:
                    var claim = game.ClaimButton;
                    if (claim != null && claim.isActiveAndEnabled && claim.IsInteractable())
                    {
                        // The caption goes above the whole reward popup, not over its amount.
                        var panel = game.RewardPanel;
                        overlay.Present(RatWireCutscene.ScreenRect((RectTransform)claim.transform), game.NoGain ? closeStep : claimStep,
                            captionAvoidanceArea: panel != null ? RatWireCutscene.ScreenRect(panel) : (Rect?)null, handScale: .65f);
                    }
                    else overlay.Block();
                    break;
            }
        }

        private void OnRewardClaimed()
        {
            if (stage != Stage.Claim && stage != Stage.Play) return;
            stage = Stage.Closing;
            closeAt = Time.unscaledTime + closeDelaySeconds;
            overlay.gameObject.SetActive(false);
        }

        // Two fingers tap the two machine buttons in turn, with VFX_Click on each touch.
        private void PresentTaps(Camera camera, TutorialStep step)
        {
            if (!RatWireCutscene.TryScreenRect(game.LeftButtonArea.bounds, camera, out var left) ||
                !RatWireCutscene.TryScreenRect(game.RightButtonArea.bounds, camera, out var right)) { overlay.Block(); return; }
            var both = Rect.MinMaxRect(Mathf.Min(left.xMin, right.xMin), Mathf.Min(left.yMin, right.yMin),
                Mathf.Max(left.xMax, right.xMax), Mathf.Max(left.yMax, right.yMax));
            int touched = overlay.PresentAlternateTaps(both, step, left.center, right.center);
            if ((touched & 1) != 0) PlayClick(left.center);
            if ((touched & 2) != 0) PlayClick(right.center);
        }

        private void PlayClick(Vector2 screen)
        {
            if (clickEffect == null || game == null) return;
            var camera = game.GameCamera;
            float depth = game.LeftButtonArea.transform.position.z - camera.transform.position.z;
            var position = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            var effect = Instantiate(clickEffect, position, clickEffect.transform.rotation, game.transform);
            effect.transform.localScale = clickEffect.transform.localScale * clickEffectScale;
            foreach (var system in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                main.useUnscaledTime = true;
                main.loop = false;
            }
            var root = effect.main;
            root.stopAction = ParticleSystemStopAction.Destroy;
            foreach (var renderer in effect.GetComponentsInChildren<ParticleSystemRenderer>(true))
                renderer.sortingOrder = Mathf.Max(renderer.sortingOrder, clickEffectSortingOrder);
            effect.Play(true);
        }

        private void Finish(bool completed)
        {
            if (stage == Stage.Done || stage == Stage.Idle) return;
            stage = Stage.Done;
            if (game != null) game.RewardClaimed -= OnRewardClaimed;
            game = null;
            playerBubble.Restore();
            if (overlay != null) overlay.gameObject.SetActive(false);
            if (walking && player != null) player.EndAutomaticWalk();
            walking = false;
            SetPlayerLocked(false);
            SetWorldBlocked(false);
            SetWavesHeld(false);
            if (cameraFollow != null) cameraFollow.EndTutorialFocus();
            if (homeLights != null) homeLights.EndOutage();
            if (crowd != null) crowd.Suppressed = false;
            SetHud(1f);
            if (completed && !preview)
            {
                PlayerPrefs.SetInt(CompletedKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void OnDisable() => Finish(completed: false);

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

        // World X of the left/right frame edge at the player's depth (perspective or orthographic camera).
        private float FrameEdgeX(bool left)
        {
            float depth = Mathf.Abs(player.transform.position.z - sceneCamera.transform.position.z);
            return sceneCamera.ViewportToWorldPoint(new Vector3(left ? 0f : 1f, .5f, depth)).x;
        }
    }
}

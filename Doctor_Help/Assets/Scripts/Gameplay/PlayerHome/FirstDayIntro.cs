using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;


namespace DoctorHelp
{
    // Day 1 opening cutscene (design 2026-12-03). Plays once per profile, the first time Player_Home reveals Preparation
    // on day 1 (right after the opening comic and clinic naming). Same staging as the day 2 power-outage intro: fade in
    // from black at reception with no visitor or Ghost on stage, the player and the wife (receptionist) say their lines
    // one after another, fade out, then the player is back at the bedroom spawn and Preparation is revealed as usual.
    // The flag is saved in the profile once the lines are over; quitting earlier replays it on the next launch (day 1).
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class FirstDayIntro : MonoBehaviour
    {
        private const int IntroDay = 1;

        public enum Speaker { Player, Wife }

        [Serializable]
        public sealed class Line
        {
            public Speaker speaker;
            [TextArea(1, 3)] public string text;
        }

        [Header("Scene")]
        [SerializeField] private PlayerHomeMovement player;
        [SerializeField] private PlayerHomeCameraFollow cameraFollow;
        [SerializeField] private PlayerHomeCrowd crowd;
        [Tooltip("Root canvas of the scene HUD (NeighborhoodHUD): hidden during the cutscene.")]
        [SerializeField] private Canvas hudCanvas;
        [Tooltip("Where the player stands at reception (shared with the power-outage intro).")]
        [SerializeField] private Transform receptionSpot;

        [Header("Timing")]
        [Tooltip("Pause after the fade in, before the first line.")]
        [SerializeField, Min(0f)] private float startPause = .5f;
        [Tooltip("Each line stays at least this long once fully typed (lines play on their own, like the power-outage intro).")]
        [SerializeField, Min(0f)] private float baseHoldSeconds = 2.5f;
        [Tooltip("Extra reading time per character of the line, added to the base hold.")]
        [SerializeField, Min(0f)] private float holdSecondsPerCharacter = .04f;
        [Tooltip("The player's bubble draws above characters and the reception counter.")]
        [SerializeField] private int bubbleSortingOrder = 40;
        [Tooltip("Raises the player's bubble above his head, in world units (as the end-of-day cutscene).")]
        [SerializeField, Min(0f)] private float playerBubbleLift = 3f;
        [Tooltip("Moves the player's bubble right (in the avatar's units) so its tail sits over his head and the text has room.")]
        [SerializeField] private float playerBubbleShift = 2.4f;
        [Tooltip("Pause after the last line, before the fade out.")]
        [SerializeField, Min(0f)] private float endPause = .3f;

        [Header("Lines (one bubble each, in order)")]
        [SerializeField] private Line[] lines =
        {
            new Line { speaker = Speaker.Player, text = "Darling, today is the first day our clinic opens." },
            new Line { speaker = Speaker.Player, text = "Be a wonderful receptionist for me!" },
            new Line { speaker = Speaker.Wife, text = "I'll do my best, darling!" }
        };

        private PlayerProfileService profile;
        private DailyGameLoop loop;
        private CanvasGroup hud;
        private bool running, blockingWorld, walking, presentationPrepared;
        private Vector3 spawnPosition;
        private bool spawnFacingRight;
        private PlayerHomeCharacterAnimation playerAnimation;
        private readonly PlayerCutsceneBubble playerBubble = new PlayerCutsceneBubble();

        // Preparation can reuse this scene after Reset Profile, so eligibility must follow
        // the current profile rather than the profile that existed when Awake ran.
        internal bool IsPending => !running && ShouldPlay();

        public bool IsConfigured => player != null && cameraFollow != null && crowd != null && hudCanvas != null &&
            receptionSpot != null && lines != null && lines.Length > 0;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
            if (!IsPending) return;
            PreparePresentation();
        }

        private void PreparePresentation()
        {
            // The HUD prefab has no CanvasGroup of its own; hiding it needs one.
            if (!hudCanvas.TryGetComponent(out hud)) hud = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            // Also reapplied when Preparation reuses Player_Home after a profile reset.
            crowd.Suppressed = true;
            presentationPrepared = true;
        }

        private bool ShouldPlay()
        {
            if (!IsConfigured)
            {
                Debug.LogError("First-day intro references are incomplete; it is skipped.", this);
                return false;
            }
            return profile != null && profile.IsLoaded && profile.CurrentDay == IntroDay && !profile.FirstDayIntroSeen &&
                loop != null && !loop.SkipOnboarding;
        }

        // Called instead of the plain reveal of Preparation; returns once Preparation is revealed at the bedroom.
        internal async Task PlayAsync(SceneTransitionFade fade, CancellationToken token)
        {
            running = true;
            PreparePresentation();
            SetWorldBlocked(true);
            SetHud(0f);
            spawnPosition = player.transform.position;
            playerAnimation = player.GetComponent<PlayerHomeCharacterAnimation>();
            if (playerAnimation != null) spawnFacingRight = playerAnimation.FacesRight;
            try
            {
                await ReceptionAsync(fade, token);
                await fade.CoverAsync(token);
                profile.MarkFirstDayIntroSeen();
            }
            finally
            {
                Restore();
            }
            await Awaitable.NextFrameAsync(token); // Camera and the teleport step settle in LateUpdate.
            if (playerAnimation != null) playerAnimation.SetFacing(spawnFacingRight);
            await fade.RevealAsync(token);
        }

        private async Task ReceptionAsync(SceneTransitionFade fade, CancellationToken token)
        {
            player.BeginAutomaticWalk(); // Ignores the player's input while on stage.
            walking = true;
            player.PlaceAtEntrance(receptionSpot.position);
            var receptionist = crowd.CurrentReceptionist;
            var wife = receptionist != null ? receptionist.GetComponent<NpcDialogue>() : null;
            if (wife == null) Debug.LogWarning("First-day intro: no receptionist dialogue for the wife's lines.", this);
            playerBubble.Mount(player.transform, "First Day Intro Bubble", playerBubbleShift, bubbleSortingOrder, anchorToHead: true);
            // The teleport reads as one step of walking: set the facing once it has been seen.
            await Awaitable.NextFrameAsync(token);
            if (playerAnimation != null && receptionist != null)
                playerAnimation.SetFacing(receptionist.transform.position.x > player.transform.position.x);
            await Awaitable.NextFrameAsync(token); // The art flips in LateUpdate.
            var husband = player.GetComponentInChildren<NpcDialogue>(true);
            if (husband == null) Debug.LogWarning("First-day intro: the player has no dialogue for his lines.", this);

            cameraFollow.SnapToTarget();
            if (receptionist != null)
                cameraFollow.BeginTutorialFocus((player.transform.position + receptionist.transform.position) * .5f, .01f);
            await Awaitable.NextFrameAsync(token);
            await fade.RevealAsync(token);
            await WaitAsync(startPause, token);

            foreach (var line in lines)
            {
                if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;
                var speaker = line.speaker == Speaker.Wife ? wife : husband;
                if (speaker == null) continue;
                var text = line.text.Trim();
                speaker.SpeakFor(text, baseHoldSeconds + holdSecondsPerCharacter * text.Length,
                    worldLift: speaker == husband ? playerBubbleLift : 0f);
                while (speaker.IsShowing) await Awaitable.NextFrameAsync(token);
            }
            await WaitAsync(endPause, token);
        }

        // Back to the bedroom spawn, as if the cutscene never moved anything.
        private void Restore()
        {
            if (!running) return;
            running = false;
            playerBubble.Restore();
            if (player != null)
            {
                if (walking) player.EndAutomaticWalk();
                player.PlaceAtEntrance(spawnPosition);
            }
            walking = false;
            if (playerAnimation != null) playerAnimation.SetFacing(spawnFacingRight);
            if (cameraFollow != null)
            {
                cameraFollow.EndTutorialFocus();
                cameraFollow.SnapToTarget();
            }
            if (crowd != null) crowd.Suppressed = false;
            presentationPrepared = false;
            SetHud(1f);
            SetWorldBlocked(false);
        }

        private void OnDisable()
        {
            Restore();
            if (presentationPrepared && crowd != null) crowd.Suppressed = false;
            presentationPrepared = false;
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

        private static async Task WaitAsync(float seconds, CancellationToken token)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) await Awaitable.NextFrameAsync(token);
        }
    }
}

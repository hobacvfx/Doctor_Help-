using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // Full-screen Mini Generator minigame of the Player_Home basement. Presented like the Dart minigame
    // (own camera and world far from Home, covering background, its own Headbar, Exit in the Safe Area),
    // but it lives in the scene, inactive until Use opens it. Round rules are in MiniGeneratorSession;
    // this component only feeds it presses and time and shows its state.
    [DisallowMultipleComponent]
    public sealed class MiniGeneratorMinigame : MonoBehaviour
    {
        [Serializable]
        private sealed class MachineButton
        {
            public Collider2D hitArea;
            public SpriteRenderer art;
            public Sprite released, pressed;
            [NonSerialized] public int holds;

            public void Show()
            {
                var sprite = holds > 0 ? pressed : released;
                if (art != null && sprite != null && art.sprite != sprite) art.sprite = sprite;
            }
        }

        [Serializable]
        private sealed class GaugeBar
        {
            [Tooltip("Dark backing; its tiled size is the full size of the fill.")]
            public SpriteRenderer well;
            [Tooltip("Tiled fill with a bottom-center pivot: only its height changes, so the hatching is never stretched.")]
            public SpriteRenderer fill;
            [NonSerialized] private float shown = -1f;

            public void Show(float fraction)
            {
                if (well == null || fill == null) return;
                fraction = Mathf.Clamp01(fraction);
                if (Mathf.Approximately(fraction, shown)) return;
                shown = fraction;
                var full = well.size;
                float height = full.y * fraction;
                fill.enabled = height > .0005f;
                if (fill.enabled) fill.size = new Vector2(full.x, height);
            }

            public void Invalidate() => shown = -1f;
        }

        [Header("World")]
        [SerializeField] private Camera gameCamera;
        [SerializeField] private SpriteRenderer background;
        [SerializeField, Min(1f)] private float baseOrthographicSize = 4.8f;
        [Tooltip("Narrow screens zoom out so this many world units always fit horizontally.")]
        [SerializeField, Min(1f)] private float minimumVisibleWidth = 5.4f;

        [Header("Machine")]
        [SerializeField] private MachineButton leftButton = new MachineButton();
        [SerializeField] private MachineButton rightButton = new MachineButton();
        [SerializeField] private GaugeBar powerBar = new GaugeBar();
        [SerializeField] private GaugeBar timeBar = new GaugeBar();
        [SerializeField] private MiniGeneratorRules rules = new MiniGeneratorRules();

        [Header("UI")]
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private MiniGeneratorPressSurface pressSurface;
        [SerializeField] private Text powerValue;
        [SerializeField] private Text timeValue;
        [SerializeField] private Headbar headbar;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject rewardPopup;
        [SerializeField] private Image rewardCard;
        [SerializeField] private Text rewardText;
        [SerializeField] private Button rewardConfirm;
        [SerializeField] private Sprite rewardIcon;
        [SerializeField] private string rewardLabel = "Electricity";
        [Tooltip("Shown instead of the reward when a round ends with +0; the card is hidden and Claim reads closeLabel.")]
        [SerializeField, TextArea(1, 3)] private string noGainMessage = "You are too slow, no electricity gain";
        [SerializeField] private string closeLabel = "Close";
        [Tooltip("Margin inside the card frame for the +0 notice, as a fraction of the frame size on each side.")]
        [SerializeField, Range(0f, .3f)] private float noGainTextInset = .08f;
        [Tooltip("After the day's last use is claimed: time for the electricity icons to land before the minigame closes.")]
        [SerializeField, Min(0f)] private float closeWhenOutOfUsesSeconds = 1.2f;

        internal static MiniGeneratorMinigame Current { get; private set; }
        // Read by the mini generator tutorial (PowerOutageIntro) to point at the machine; it never drives a round.
        internal Camera GameCamera => gameCamera;
        internal Collider2D LeftButtonArea => leftButton.hitArea;
        internal Collider2D RightButtonArea => rightButton.hitArea;
        internal SpriteRenderer PowerGauge => powerBar.well;
        internal SpriteRenderer TimeGauge => timeBar.well;
        internal Button ClaimButton => rewardConfirm;
        internal RectTransform RewardPanel => rewardCard != null ? rewardCard.rectTransform.parent as RectTransform : null;
        internal MiniGeneratorPhase Phase => session != null ? session.Phase : MiniGeneratorPhase.Idle;
        // The finished round gave +0: the modal is the "too slow" notice and its button closes it.
        internal bool NoGain { get; private set; }
        // A new round may start: a use is left today, or the day 2 Mini Generator tutorial is running (its round is
        // free and must always work). Read by the Use button while this object is still inactive.
        internal bool CanStartRound => TutorialRunning ||
            PlayerProfileService.Instance != null && PlayerProfileService.Instance.MiniGeneratorUsesLeft > 0;
        private bool TutorialRunning
        {
            get
            {
                if (!tutorialSearched)
                {
                    tutorialSearched = true;
                    foreach (var intro in FindObjectsByType<PowerOutageIntro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (intro.gameObject.scene == gameObject.scene) { tutorial = intro; break; }
                }
                return tutorial != null && tutorial.IsRunning;
            }
        }
        // A finished round's reward was claimed and its modal is gone (back to Idle).
        internal event Action RewardClaimed;

        private readonly Dictionary<int, MachineButton> heldPointers = new Dictionary<int, MachineButton>();
        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private readonly List<(PlayerHomeMovement movement, bool locked)> homeMovements = new();
        private SettingsPopup settings;
        private MiniGeneratorSession session;
        private PlayerProfileService profile;
        private Camera sceneCamera;
        private int sceneCullingMask;
        private bool sceneCameraHidden, blockingWorld, focused = true, resyncClock = true;
        private double clock, lastRealtime;
        private Vector2Int screenSize;
        private float shownPower = -1f;
        private string shownTime;
        private Text confirmCaption;
        private string claimLabel;
        private (Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)? rewardTextLayout;
        private PowerOutageIntro tutorial;
        private bool tutorialSearched, roundRecorded;
        private float closeAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        // Opens the scene's inactive minigame. sceneCamera stops drawing while it is open.
        internal void Open(Camera homeCamera)
        {
            if (gameObject.activeSelf || Current != null) return;
            sceneCamera = homeCamera;
            gameObject.SetActive(true);
        }

        // Exit: an unfinished round is discarded without reward; electricity from finished rounds stays.
        internal void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            // Popups under the minigame must not reappear with it next time.
            if (rewardPopup != null) rewardPopup.SetActive(false);
            if (headbar != null) headbar.CloseSettings();
        }

        private void OnEnable()
        {
            Current = this;
            session ??= new MiniGeneratorSession(rules, CommitReward);
            session.Cancel();
            session.RoundEnded += ShowReward;
            profile = PlayerProfileService.Instance;

            if (sceneCamera == null) sceneCamera = Camera.main;
            if (sceneCamera != null && sceneCamera != gameCamera)
            {
                sceneCullingMask = sceneCamera.cullingMask;
                sceneCamera.cullingMask = 0;
                sceneCameraHidden = true;
            }
            HideSceneCanvases();
            foreach (var movement in FindObjectsByType<PlayerHomeMovement>(FindObjectsSortMode.None))
            {
                if (movement.gameObject.scene != gameObject.scene) continue;
                homeMovements.Add((movement, movement.IsActionLocked));
                movement.SetActionLocked(true);
            }
            settings = headbar != null ? headbar.GetComponentInChildren<SettingsPopup>(true) : null;
            DeskActionButton.WorldBlockers++;
            blockingWorld = true;

            if (rewardPopup != null) rewardPopup.SetActive(false);
            pressSurface.Pressed += Press;
            pressSurface.Released += Release;
            exitButton.onClick.AddListener(Close);
            rewardConfirm.onClick.AddListener(ClaimReward);

            focused = Application.isFocused;
            resyncClock = true;
            closeAt = -1f;
            ReleaseAll();
            powerBar.Invalidate();
            timeBar.Invalidate();
            shownPower = -1;
            shownTime = null;
            Layout();
            Refresh();
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.RoundEnded -= ShowReward;
                session.Cancel(); // Any callback still pending from this round now sees a different RoundId.
            }
            ReleaseAll();
            if (pressSurface != null)
            {
                pressSurface.Pressed -= Press;
                pressSurface.Released -= Release;
            }
            if (exitButton != null) exitButton.onClick.RemoveListener(Close);
            if (rewardConfirm != null) rewardConfirm.onClick.RemoveListener(ClaimReward);
            if (sceneCameraHidden && sceneCamera != null) sceneCamera.cullingMask = sceneCullingMask;
            sceneCameraHidden = false;
            foreach (var canvas in hiddenCanvases)
                if (canvas != null) canvas.enabled = true;
            hiddenCanvases.Clear();
            foreach (var entry in homeMovements)
                if (entry.movement != null) entry.movement.SetActionLocked(entry.locked);
            homeMovements.Clear();
            if (headbar != null) headbar.CloseSettings();
            if (blockingWorld) DeskActionButton.WorldBlockers = Mathf.Max(0, DeskActionButton.WorldBlockers - 1);
            blockingWorld = false;
            sceneCamera = null;
            if (Current == this) Current = null;
        }

        // Same rule as Dart: the scene's own HUD would draw over the machine. The FPS readout and the tutorial
        // overlay (sorting 1100, it guides the player through this minigame) stay.
        private void HideSceneCanvases()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas.renderMode == RenderMode.WorldSpace ||
                    canvas.gameObject.scene != gameObject.scene || canvas.transform.IsChildOf(transform) ||
                    canvas.GetComponentInChildren<FpsOverlay>(true) != null ||
                    canvas.GetComponentInChildren<TutorialOverlay>(true) != null) continue;
                canvas.enabled = false;
                hiddenCanvases.Add(canvas);
            }
        }

        private void Update()
        {
            if (screenSize.x != Screen.width || screenSize.y != Screen.height) Layout();
            if (settings != null && settings.gameObject.activeInHierarchy) ReleaseAll();
            SyncClock();
            if (closeAt >= 0f && Time.unscaledTime >= closeAt) { Close(); return; }
            session.Advance(clock); // May end the round and open the reward modal.
            Refresh();
        }

        private void LateUpdate() => ScreenSafeArea.ApplyTo(safeArea);

        // Round time only moves while the app is focused; time spent in the background is never counted.
        private void SyncClock()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (focused && !resyncClock) clock += Math.Max(0d, now - lastRealtime);
            resyncClock = false;
            lastRealtime = now;
        }

        private void Layout()
        {
            screenSize = new Vector2Int(Screen.width, Screen.height);
            float aspect = Mathf.Max(.1f, gameCamera.aspect);
            gameCamera.orthographicSize = Mathf.Max(baseOrthographicSize, minimumVisibleWidth / (2f * aspect));
            float height = gameCamera.orthographicSize * 2f, width = height * aspect;
            if (background != null && background.sprite != null)
            {
                var size = background.sprite.bounds.size;
                background.transform.localScale = Vector3.one * Mathf.Max(height / size.y, width / size.x);
            }
        }

        private void Press(int pointerId, Vector2 screen)
        {
            if (!isActiveAndEnabled || !focused || session.Phase == MiniGeneratorPhase.Reward ||
                settings != null && settings.gameObject.activeInHierarchy) return;
            if (heldPointers.ContainsKey(pointerId)) return; // Still the same physical press.
            // No use left today: the machine no longer starts a round (the minigame is closing).
            if (session.Phase == MiniGeneratorPhase.Idle && (closeAt >= 0f || !CanStartRound)) return;
            var button = ButtonAt(screen);
            if (button == null) return;
            heldPointers.Add(pointerId, button);
            button.holds++;
            button.Show();
            SyncClock();
            session.Tap(button == leftButton ? MiniGeneratorSide.Left : MiniGeneratorSide.Right, clock);
            Refresh();
        }

        private void Release(int pointerId)
        {
            if (!heldPointers.TryGetValue(pointerId, out var button)) return;
            heldPointers.Remove(pointerId);
            button.holds = Mathf.Max(0, button.holds - 1);
            button.Show();
        }

        private void ReleaseAll()
        {
            heldPointers.Clear();
            leftButton.holds = rightButton.holds = 0;
            leftButton.Show();
            rightButton.Show();
        }

        private MachineButton ButtonAt(Vector2 screen)
        {
            if (gameCamera == null || !gameCamera.pixelRect.Contains(screen)) return null;
            Physics2D.SyncTransforms();
            foreach (var button in new[] { leftButton, rightButton })
            {
                var hit = button.hitArea;
                if (hit == null || !hit.enabled || !hit.gameObject.activeInHierarchy) continue;
                var ray = gameCamera.ScreenPointToRay(screen);
                if (!new Plane(Vector3.forward, hit.transform.position).Raycast(ray, out float depth)) continue;
                if (hit.OverlapPoint(ray.GetPoint(depth))) return button;
            }
            return null;
        }

        private bool CommitReward(int amount)
        {
            // The electricity and the day's use are saved together by the profile's own rules; never twice for a round.
            if (profile == null || !profile.TryFinishMiniGeneratorRound(amount, countUse: !TutorialRunning)) return false;
            roundRecorded = true;
            // The bar keeps the old amount until the reward flies in from the popup (as in Dart).
            if (headbar != null) headbar.Hold(CurrencyKind.Electricity, amount);
            return true;
        }

        private void ShowReward()
        {
            ReleaseAll(); // A finger held from this round must not carry into the next one.
            // A +0 round still uses up the day's play (CommitReward only runs for a positive reward).
            if (!roundRecorded && profile != null) profile.TryFinishMiniGeneratorRound(0, countUse: !TutorialRunning);
            roundRecorded = false;
            int reward = session.RewardCredited ? session.Reward : 0;
            NoGain = reward <= 0;
            if (rewardIcon != null) rewardCard.sprite = rewardIcon;
            rewardCard.gameObject.SetActive(!NoGain);
            PlaceRewardText(inCardFrame: NoGain);
            rewardText.text = NoGain ? noGainMessage : $"+{reward:N0} {rewardLabel}";
            if (confirmCaption == null && rewardConfirm != null)
            {
                confirmCaption = rewardConfirm.GetComponentInChildren<Text>(true);
                if (confirmCaption != null) claimLabel = confirmCaption.text;
            }
            if (confirmCaption != null) confirmCaption.text = NoGain ? closeLabel : claimLabel;
            PopupAnimation.Show(rewardPopup);
        }

        // The card frame and the label plate are painted into the popup art (Popup_Reward.png), so the +0 notice is
        // written large inside the empty card frame instead of on the small plate; the authored layout comes back
        // for rounds with a reward.
        private void PlaceRewardText(bool inCardFrame)
        {
            var text = rewardText.rectTransform;
            if (!rewardTextLayout.HasValue)
                rewardTextLayout = (text.anchorMin, text.anchorMax, text.offsetMin, text.offsetMax);
            var layout = rewardTextLayout.Value;
            var card = rewardCard.rectTransform;
            if (inCardFrame && card.parent == text.parent)
            {
                Vector2 inset = (card.anchorMax - card.anchorMin) * noGainTextInset;
                text.anchorMin = card.anchorMin + inset;
                text.anchorMax = card.anchorMax - inset;
                text.offsetMin = card.offsetMin;
                text.offsetMax = card.offsetMax;
            }
            else
            {
                text.anchorMin = layout.anchorMin;
                text.anchorMax = layout.anchorMax;
                text.offsetMin = layout.offsetMin;
                text.offsetMax = layout.offsetMax;
            }
        }

        private async void ClaimReward()
        {
            if (session == null || !session.TryClaim(out int amount)) return;
            int round = session.RoundId;
            if (amount > 0 && headbar != null)
            {
                var card = rewardCard.rectTransform;
                Vector2 origin = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.center));
                headbar.PlayUiPuff(origin);
                headbar.FlyReward(CurrencyKind.Electricity, amount, origin, alreadyHeld: true);
            }
            await PopupAnimation.HideAsync(rewardPopup);
            // Only once the modal is really gone, and only if the minigame was not left meanwhile.
            if (this == null || !isActiveAndEnabled || session.RoundId != round) return;
            session.ReturnToIdle();
            ReleaseAll();
            resyncClock = true;
            Refresh();
            RewardClaimed?.Invoke();
            // The day's last use: close once the icons have landed. The tutorial closes the minigame itself.
            if (isActiveAndEnabled && !CanStartRound) closeAt = Time.unscaledTime + closeWhenOutOfUsesSeconds;
        }

        private void Refresh()
        {
            var rulesInUse = session.Rules;
            float power = session.Power;
            powerBar.Show((float)(power - rulesInUse.minPower) / (rulesInUse.maxPower - rulesInUse.minPower));
            double remaining = session.RemainingSeconds(clock);
            timeBar.Show((float)(remaining / rulesInUse.roundSeconds));
            if (power != shownPower && powerValue != null)
            {
                shownPower = power;
                // Half points show as "12.5"; whole values stay "12".
                powerValue.text = power.ToString("0.#", CultureInfo.InvariantCulture) + " / " + rulesInUse.maxPower;
            }
            // Rounded up so a running round never reads 0.0s before it has ended.
            string time = (Math.Ceiling(remaining * 10d - 1e-6) / 10d).ToString("0.0", CultureInfo.InvariantCulture) + "s";
            if (time != shownTime && timeValue != null)
            {
                shownTime = time;
                timeValue.text = time;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            resyncClock = true;
            if (!hasFocus) ReleaseAll();
        }

        private void OnApplicationPause(bool paused)
        {
            focused = !paused && Application.isFocused;
            resyncClock = true;
            if (paused) ReleaseAll();
        }
    }
}

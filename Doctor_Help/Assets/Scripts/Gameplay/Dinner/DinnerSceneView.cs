using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using DoctorHelp.DinnerSpinePresentation;

namespace DoctorHelp
{
    // DiningRoom controller (one per scene). Spawns the couple from Inspector references — the player avatar under
    // Player_Pos facing right, and the wife (the player's own receptionist at her equipped level) under Wife_Pos
    // facing her husband — then binds the Dinner HUD. The authored stand-ins are removed only when replaced.
    public sealed class DinnerSceneView : MonoBehaviour, IDinnerView
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private Transform playerAnchor, wifeAnchor;
        [SerializeField, Tooltip("Authored stand-ins in the scene, removed when the runtime actors spawn.")]
        private GameObject samplePlayer, sampleWife;
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject wifePrefab;
        [SerializeField, Tooltip("Player_avatar art faces left at scale +1, so the player is mirrored to face right.")]
        private bool mirrorPlayer = true;
        [SerializeField] private bool mirrorWife;
        [SerializeField] private Transform tableAnchor;
        [SerializeField, Tooltip("Room layers: background 0, chairs 2, actors 5, table 25, foreground 30.")]
        private int actorSortingOrder = 5;
        [SerializeField] private DinnerHud hud;
        [SerializeField, Tooltip("Followers placed above/at the player (statuses, medicine slot).")]
        private DinnerScreenFollower[] playerFollowers = Array.Empty<DinnerScreenFollower>();
        [SerializeField] private DinnerScreenFollower[] wifeFollowers = Array.Empty<DinnerScreenFollower>();
        [SerializeField, Tooltip("Plate slots on the table.")]
        private DinnerScreenFollower[] tableFollowers = Array.Empty<DinnerScreenFollower>();
        [SerializeField] private CanvasGroup blackCover;
        [SerializeField, Min(0), Tooltip("Fade to black when leaving the room (End day).")]
        private float fadeSeconds = .35f;
        [Header("Entrance (same card and timing as Endday_Cutscene)")]
        [SerializeField, Tooltip("\"Later that night, in your kitchen...\" on the black cover.")]
        private CanvasGroup nightText;
        [SerializeField, Min(0)] private float textFadeSeconds = 1f;
        [SerializeField, Min(0)] private float narrationSeconds = 3f;
        [SerializeField, Min(0)] private float fadeInSeconds = .5f;
        [Header("End of dinner")]
        [SerializeField, Min(0)] private float eatingSeconds = 3f;
        [SerializeField, TextArea] private string hungryNarration = "Tonight, you and your wife went hungry...";
        [SerializeField, TextArea] private string sparseNarration = "Tonight, you and your wife ate very little, just enough to keep starvation at bay.";
        [SerializeField, TextArea] private string lightNarration = "Tonight, you and your wife had a little to eat.";
        [SerializeField, TextArea] private string heartyNarration = "Tonight, you and your wife enjoyed a hearty meal... for tonight.";
        private bool playerFed, wifeFed, endPresentationComplete;
        private float mealHunger;
        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private readonly List<GraphicRaycaster> hiddenRaycasters = new List<GraphicRaycaster>();

        public event Action EndDayRequested;
        internal GameObject Player { get; private set; }
        internal GameObject Wife { get; private set; }
        internal int WifeLevel { get; private set; } = -1;
        internal DinnerHud Hud => hud;

        public bool IsConfigured => sceneCamera != null && playerAnchor != null && wifeAnchor != null && playerPrefab != null &&
            wifePrefab != null && tableAnchor != null && hud != null && hud.IsConfigured && blackCover != null && nightText != null;

        private void Awake()
        {
            if (hud != null) hud.EndDayRequested += RaiseEndDay;
            // Start black: the flow reveals the room once the couple and the HUD are bound.
            if (blackCover != null) { blackCover.gameObject.SetActive(true); blackCover.alpha = 1f; blackCover.blocksRaycasts = true; }
            if (nightText != null) { nightText.alpha = 0f; nightText.gameObject.SetActive(false); }
        }

        private void RaiseEndDay() => EndDayRequested?.Invoke();

        public void ShowDinner(int day)
        {
            var profile = PlayerProfileService.Instance;
            SpawnActors(profile);
            foreach (var follower in playerFollowers) follower.Follow(playerAnchor, sceneCamera);
            foreach (var follower in wifeFollowers) follower.Follow(wifeAnchor, sceneCamera);
            foreach (var follower in tableFollowers) follower.Follow(tableAnchor, sceneCamera);
            hud.Bind(profile, DinnerCatalog.Load(), day);
        }

        private void SpawnActors(PlayerProfileService profile)
        {
            if (Player == null)
            {
                if (samplePlayer != null) { samplePlayer.SetActive(false); Destroy(samplePlayer); samplePlayer = null; }
                Player = Instantiate(playerPrefab, playerAnchor, false);
                Player.name = "Player";
                Face(Player.transform, mirrorPlayer);
                Stage(Player);
            }
            var visual = WifeVisual(profile, out int level);
            if (Wife != null && level == WifeLevel) return;
            if (Wife != null) Destroy(Wife);
            if (sampleWife != null) { sampleWife.SetActive(false); Destroy(sampleWife); sampleWife = null; }
            WifeLevel = level;
            if (visual == null) { Debug.LogError("No receptionist visual found for the wife.", this); return; }
            Wife = Instantiate(wifePrefab, wifeAnchor, false);
            Wife.name = "Wife";
            var wifeActor = Wife.GetComponent<DinnerSpineActor>();
            if (wifeActor == null || !wifeActor.BindReceptionistAppearance(visual))
                throw new InvalidOperationException("The Dinner wife could not bind her equipped receptionist appearance.");
            Face(Wife.transform, mirrorWife);
            Stage(Wife);
        }

        // The room has no floor or walking: the actors stand still at their marks (like Endday_Cutscene's player),
        // drawn between the chairs and the table.
        private void Stage(GameObject actor)
        {
            foreach (var body in actor.GetComponentsInChildren<Rigidbody2D>(true)) body.simulated = false;
            foreach (var movement in actor.GetComponentsInChildren<PlayerHomeMovement>(true)) movement.enabled = false;
            if (!actor.TryGetComponent<SortingGroup>(out var sorting)) sorting = actor.AddComponent<SortingGroup>();
            var table = tableAnchor != null ? tableAnchor.GetComponent<SpriteRenderer>() : null;
            if (table != null) sorting.sortingLayerID = table.sortingLayerID;
            sorting.sortingOrder = actorSortingOrder;
        }

        private static void Face(Transform actor, bool mirror)
        {
            var scale = actor.localScale;
            scale.x = Mathf.Abs(scale.x) * (mirror ? -1 : 1);
            actor.localScale = scale;
            actor.localPosition = Vector3.zero;
        }

        // The wife is the player's own receptionist: the equipped receptionist level (stats are not tied to it),
        // falling back to the default Lv0. Only the item's in-world visual is used, never its shop card.
        internal static GameObject WifeVisual(PlayerProfileService profile, out int level)
        {
            level = 0;
            if (profile == null || !profile.IsLoaded) return null;
            string equipped = profile.EquippedFurnitureId(ClinicDemand.ReceptionistSlot);
            ClinicShopItem chosen = null, fallback = null;
            foreach (var item in profile.ShopDefinitions)
            {
                if (item == null || !item.IsConfigured || item.FurnitureSlot != ClinicDemand.ReceptionistSlot ||
                    item.EquippedVisual == item.gameObject) continue;
                if (item.Id == equipped) chosen = item;
                else if (item.IsDefaultFurniture || (fallback == null && item.FurnitureLevel == 0)) fallback = item;
            }
            var pick = chosen != null ? chosen : fallback;
            if (pick == null) return null;
            level = pick.FurnitureLevel;
            return pick.EquippedVisual;
        }

        public void SetEndDayBusy(bool busy) => hud.SetBusy(busy);
        public void ShowEndDayError(string message)
        {
            HoldFamilySkins(false);
            RestoreInterface();
            blackCover.alpha = 0f;
            blackCover.blocksRaycasts = false;
            if (nightText != null) { nightText.alpha = 0f; nightText.gameObject.SetActive(false); }
            Player?.GetComponent<DinnerSpineActor>()?.PlayIdle();
            Wife?.GetComponent<DinnerSpineActor>()?.PlayIdle();
            hud.SetInteractable(true);
            hud.ShowError(message);
        }

        public void CaptureEndDayMeal()
        {
            var profile = PlayerProfileService.Instance;
            var catalog = DinnerCatalog.Load();
            string playerFood = profile.DinnerFoodEaten(DinnerMember.Player);
            string wifeFood = profile.DinnerFoodEaten(DinnerMember.Wife);
            playerFed = !profile.IsDead(DinnerMember.Player) && !string.IsNullOrEmpty(playerFood);
            wifeFed = !profile.IsDead(DinnerMember.Wife) && !string.IsNullOrEmpty(wifeFood);
            // Use the food's nutritional value, independently of the stat cap and tomorrow's decay.
            mealHunger = (catalog.Find(playerFood)?.HungerGain ?? 0f) + (catalog.Find(wifeFood)?.HungerGain ?? 0f);
            endPresentationComplete = false;
            HoldFamilySkins(true);
        }
        private void HoldFamilySkins(bool hold)
        {
            foreach (var actor in new[] { Player, Wife })
            {
                var skin = actor != null ? actor.GetComponent<FamilySkinVisual>() : null;
                if (skin == null) continue;
                skin.DeferRefresh = hold;
                if (!hold) skin.Refresh();
            }
        }

        public async Task PresentEndDayAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            HideInterface();
            if (!endPresentationComplete)
            {
                if (playerFed || wifeFed)
                {
                    StartEating(Player, playerFed);
                    StartEating(Wife, wifeFed);
                    for (float elapsed = 0f; elapsed < eatingSeconds; elapsed += Time.unscaledDeltaTime)
                        await Awaitable.NextFrameAsync(token);
                }
                await FadeToBlackAsync(token);
                nightText.GetComponent<Text>().text = !playerFed && !wifeFed ? hungryNarration :
                    mealHunger <= 1f ? sparseNarration : mealHunger < 2f ? lightNarration : heartyNarration;
                await NightNarration.PlayAsync(nightText, textFadeSeconds, narrationSeconds, token);
                endPresentationComplete = true;
            }
            else await FadeToBlackAsync(token); // Retry navigation without replaying the meal.
        }

        private static void StartEating(GameObject character, bool fed)
        {
            if (!fed) return;
            var actor = character != null ? character.GetComponent<DinnerSpineActor>() : null;
            if (actor == null || !actor.TryPlayEat())
                throw new InvalidOperationException("A fed Dinner character could not start the Eat animation.");
        }

        private void HideInterface()
        {
            hud.SetInteractable(false); // Also cancels any active item drag.
            var transitionCanvas = blackCover.GetComponentInParent<Canvas>().rootCanvas;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.gameObject.scene != gameObject.scene || canvas.rootCanvas == transitionCanvas || !canvas.enabled) continue;
                hiddenCanvases.Add(canvas);
                canvas.enabled = false;
            }
            foreach (var raycaster in FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None))
            {
                if (raycaster.gameObject.scene != gameObject.scene || !raycaster.enabled ||
                    raycaster.GetComponent<Canvas>().rootCanvas == transitionCanvas) continue;
                hiddenRaycasters.Add(raycaster);
                raycaster.enabled = false;
            }
        }

        private void RestoreInterface()
        {
            foreach (var canvas in hiddenCanvases) if (canvas != null) canvas.enabled = true;
            foreach (var raycaster in hiddenRaycasters) if (raycaster != null) raycaster.enabled = true;
            hiddenCanvases.Clear();
            hiddenRaycasters.Clear();
        }

        // Every entrance (after the report, or resuming a saved evening): black, the night card, then the room.
        public async Task RevealSceneAsync(CancellationToken token)
        {
            blackCover.gameObject.SetActive(true);
            blackCover.alpha = 1f;
            blackCover.blocksRaycasts = true;
            await NightNarration.PlayAsync(nightText, textFadeSeconds, narrationSeconds, token);
            await FadeAsync(0f, fadeInSeconds, token);
        }
        public Task FadeToBlackAsync(CancellationToken token) => FadeAsync(1f, fadeSeconds, token);

        private async Task FadeAsync(float target, float fadeSeconds, CancellationToken token)
        {
            blackCover.gameObject.SetActive(true);
            blackCover.blocksRaycasts = true;
            float start = blackCover.alpha;
            for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                token.ThrowIfCancellationRequested();
                blackCover.alpha = Mathf.Lerp(start, target, elapsed / fadeSeconds);
                await Awaitable.NextFrameAsync(token);
            }
            blackCover.alpha = target;
            blackCover.blocksRaycasts = target > 0f;
        }

        public void HideAll()
        {
            if (hud != null) hud.SetInteractable(false);
        }

        private void OnDestroy()
        {
            if (hud != null) hud.EndDayRequested -= RaiseEndDay;
        }
    }
}

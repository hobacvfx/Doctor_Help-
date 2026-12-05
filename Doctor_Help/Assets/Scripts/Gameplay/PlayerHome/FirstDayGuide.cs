using UnityEngine;

namespace DoctorHelp
{
    [DisallowMultipleComponent]
    internal sealed class FirstDayGuide : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer arrow;
        [SerializeField, Min(0.01f)] private float radius = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("Uniform scale of the arrow sprite. 1 uses the original size.")]
        private float arrowSize = 1f;

        private PlayerHomeMovement player;
        private DeskActionButton firstDayDestination, receptionistDestination, generatorDestination;
        private PlayerProfileService profile;
        private DailyGameLoop loop;

        // The main quest tutorial locks the player but explains this needle: keep it visible meanwhile.
        internal bool ShowDuringTutorial { get; set; }

        internal void Configure(PlayerHomeMovement player, DeskActionButton firstDayDestination, DeskActionButton receptionistDestination, DeskActionButton generatorDestination)
        {
            this.player = player;
            this.firstDayDestination = firstDayDestination;
            this.receptionistDestination = receptionistDestination;
            this.generatorDestination = generatorDestination;
            profile = PlayerProfileService.Instance;
            loop = profile != null ? profile.GetComponent<DailyGameLoop>() : null;
        }

        private void LateUpdate()
        {
            if (player == null || (player.IsTutorialLocked && !ShowDuringTutorial) || profile == null || !profile.IsLoaded ||
                profile.MainObjectiveReady || profile.MainQuestRewardAnimating || loop == null || loop.Step != DayStep.Preparation || loop.IsTransitioning)
            {
                arrow.enabled = false;
                return;
            }

            var destination = profile.CurrentMainObjective switch
            {
                MainObjective.Q001 => firstDayDestination,
                MainObjective.Q002 => firstDayDestination,
                MainObjective.Q003 => generatorDestination,
                MainObjective.Q004 => receptionistDestination,
                _ => null
            };
            if (destination == null || !destination.isActiveAndEnabled || destination.HitArea == null)
            {
                arrow.enabled = false;
                return;
            }
            Vector3 chest = player.GuideChestPosition;
            Vector2 direction = (Vector2)(destination.HitArea.bounds.center - chest);
            float distance = direction.magnitude;
            arrow.enabled = distance > 0.001f;
            if (!arrow.enabled) return;

            arrow.transform.localScale = Vector3.one * arrowSize;

            // Keep the pivot strictly between both points even inside the normal orbit.
            float offset = Mathf.Min(radius, distance * 0.99f);
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            arrow.transform.SetPositionAndRotation(chest + (Vector3)(direction * (offset / distance)), rotation);
        }

        // Screen rectangle of the needle as drawn this frame (main quest tutorial focus).
        internal bool TryGetArrowScreenRect(Camera camera, out Rect rect)
        {
            rect = default;
            if (camera == null || arrow == null || !arrow.enabled) return false;
            var bounds = arrow.bounds;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y, (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                Vector3 screen = camera.WorldToScreenPoint(point);
                if (screen.z <= 0f) return false;
                min = Vector2.Min(min, screen); max = Vector2.Max(max, screen);
            }
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return rect.width > 0f && rect.height > 0f;
        }

        private void OnDisable() => arrow.enabled = false;
    }
}

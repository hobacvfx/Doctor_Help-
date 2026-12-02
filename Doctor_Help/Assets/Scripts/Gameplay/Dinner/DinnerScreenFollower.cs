using UnityEngine;

namespace DoctorHelp
{
    // Keeps a Dinner HUD element (status, plate or body slot) at its authored place relative to a world anchor
    // (an actor position or the table) on any screen aspect, inside the Safe Area. The authored canvas position is
    // read as the layout at the reference resolution, so the prefab stays the source of the layout.
    [RequireComponent(typeof(RectTransform))]
    public sealed class DinnerScreenFollower : MonoBehaviour
    {
        [SerializeField] private Vector2 referenceResolution = new Vector2(540, 960);
        [SerializeField, Min(0), Tooltip("Minimum distance from the Safe Area edges, in canvas units.")]
        private float safeAreaMargin = 4f;

        private RectTransform rect;
        private Transform target;
        private Camera worldCamera;
        private Vector2 offset;
        private bool captured;
        private Vector2 authored;
        private bool authoredRead;

        internal Transform Target => target;

        internal void Follow(Transform worldTarget, Camera camera)
        {
            rect = (RectTransform)transform;
            if (!authoredRead) { authored = rect.localPosition; authoredRead = true; }
            target = worldTarget;
            worldCamera = camera;
            captured = false;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            if (target == null || worldCamera == null || rect == null || !(rect.parent is RectTransform parent)) return;
            var canvas = rect.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) return;
            if (!captured)
            {
                // Where the anchor sits on the reference layout (canvas units from the canvas centre).
                float aspect = worldCamera.aspect;
                worldCamera.aspect = referenceResolution.x / referenceResolution.y;
                var viewport = worldCamera.WorldToViewportPoint(target.position);
                worldCamera.ResetAspect();
                if (!Mathf.Approximately(worldCamera.aspect, aspect)) worldCamera.aspect = aspect;
                var reference = new Vector2((viewport.x - .5f) * referenceResolution.x, (viewport.y - .5f) * referenceResolution.y);
                offset = authored - reference;
                captured = true;
            }
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screen = worldCamera.WorldToScreenPoint(target.position);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, eye, out var local)) return;
            Vector2 position = local + offset;

            // Keep the whole element inside the Safe Area.
            var safe = Screen.safeArea;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, safe.min, eye, out var min) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, safe.max, eye, out var max))
            {
                var size = rect.rect.size;
                float left = min.x + safeAreaMargin + size.x * rect.pivot.x, right = max.x - safeAreaMargin - size.x * (1 - rect.pivot.x);
                float bottom = min.y + safeAreaMargin + size.y * rect.pivot.y, top = max.y - safeAreaMargin - size.y * (1 - rect.pivot.y);
                if (left <= right) position.x = Mathf.Clamp(position.x, left, right);
                if (bottom <= top) position.y = Mathf.Clamp(position.y, bottom, top);
            }
            rect.localPosition = new Vector3(position.x, position.y, rect.localPosition.z);
        }
    }
}

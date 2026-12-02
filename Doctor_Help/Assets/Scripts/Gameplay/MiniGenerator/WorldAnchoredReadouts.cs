using System;
using UnityEngine;

namespace DoctorHelp
{
    // Places screen-space Texts on empty world anchors (e.g. the blank label plates of the Mini Generator gauge)
    // and scales them with the world, so the authored font sizes keep matching the art on every aspect ratio.
    // Fonts, colours and sizes are authored on the Texts; only positions and the container scale change here.
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class WorldAnchoredReadouts : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public RectTransform target;
            public Transform anchor;
        }

        [SerializeField] private Camera worldCamera;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [Tooltip("Canvas units per world unit at which the Text sizes were authored (540x960, orthographic size 4.8: 100).")]
        [SerializeField, Min(.01f)] private float authoredUnitsPerWorld = 100f;

        private RectTransform rect;
        private Canvas canvas;
        // CanvasScaler/safe-area layout can settle after Screen size changes. Four anchors are cheap
        // to project and must also follow canvas changes that do not move the world camera.
        private void LateUpdate() => Place();

        internal void Place()
        {
            if (worldCamera == null) return;
            if (rect == null) rect = (RectTransform)transform;
            if (canvas == null) canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) return;

            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var origin = worldCamera.transform.position + worldCamera.transform.forward;
            float pixelsPerWorld = Vector2.Distance(worldCamera.WorldToScreenPoint(origin),
                worldCamera.WorldToScreenPoint(origin + worldCamera.transform.up));
            float unitsPerWorld = pixelsPerWorld / Mathf.Max(.0001f, canvas.scaleFactor);
            rect.localScale = Vector3.one * (unitsPerWorld / authoredUnitsPerWorld);

            foreach (var entry in entries)
            {
                if (entry?.target == null || entry.anchor == null) continue;
                Vector2 point = worldCamera.WorldToScreenPoint(entry.anchor.position);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, point, uiCamera, out var local))
                    entry.target.anchoredPosition = local;
            }
        }
    }
}

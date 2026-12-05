using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoctorHelp
{
    // Animates only the trailing reward glyphs. Text wrapping and all styling remain in the HUD prefab.
    // Filtering raycasts to the reward keeps the rest of the objective transparent to world input.
    [RequireComponent(typeof(Text))]
    public sealed class MainQuestRewardText : BaseMeshEffect, IPointerClickHandler, ICanvasRaycastFilter
    {
        [SerializeField, Range(1f, 1.5f)] private float completedScale = 1.1f;
        [SerializeField, Min(.1f)] private float pulseSeconds = 1.2f;
        [SerializeField] private Color highlightColor = new Color(1f, .97f, .88f, 1f);
        [SerializeField, Range(0f, 1f)] private float highlightStrength = .65f;
        [SerializeField] private Vector2 hitPadding = new Vector2(8, 12);
        private int suffixLength;
        private bool canClaim;
        private Rect rewardBounds;
        private bool hasBounds;
        private Action claim;
        internal Vector2 ScreenOrigin
        {
            get
            {
                var canvas = graphic.canvas;
                return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ?
                    null : canvas.worldCamera, transform.TransformPoint(rewardBounds.center));
            }
        }
        internal bool CanClaim => canClaim;
        // Screen rectangle of the reward glyphs while claimable (main quest tutorial focus).
        internal bool TryGetScreenBounds(out Rect rect)
        {
            rect = default;
            if (!canClaim || !hasBounds || !isActiveAndEnabled) return false;
            var canvas = graphic.canvas;
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, transform.TransformPoint(rewardBounds.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, transform.TransformPoint(rewardBounds.max));
            rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            return rect.width > 0f && rect.height > 0f;
        }
        internal void Show(int length, bool ready, Action clicked)
        {
            suffixLength = length; canClaim = ready; claim = clicked;
            hasBounds = false;
            graphic.SetVerticesDirty();
        }
        private void Update() { if (canClaim) graphic.SetVerticesDirty(); }
        protected override void OnDisable()
        {
            hasBounds = false;
            base.OnDisable();
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            hasBounds = false;
            if (!IsActive() || suffixLength <= 0 || mesh.currentVertCount == 0) return;
            int first = Mathf.Max(0, mesh.currentVertCount - suffixLength * 4);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            var vertex = new UIVertex();
            for (int i = first; i + 3 < mesh.currentVertCount; i += 4)
            {
                mesh.PopulateUIVertex(ref vertex, i); Vector3 a = vertex.position;
                mesh.PopulateUIVertex(ref vertex, i + 2); Vector3 b = vertex.position;
                if ((a - b).sqrMagnitude < .001f) continue; // Whitespace has no visible quad.
                for (int j = i; j < i + 4; j++)
                {
                    mesh.PopulateUIVertex(ref vertex, j);
                    min = Vector2.Min(min, vertex.position); max = Vector2.Max(max, vertex.position);
                }
            }
            if (min.x == float.MaxValue) return;
            float pulse = canClaim ? (1f - Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / pulseSeconds)) * .5f : 0f;
            float scale = Mathf.Lerp(1f, completedScale, pulse);
            Vector3 center = (min + max) * .5f;
            Vector2 scaledMin = (Vector2)center + (min - (Vector2)center) * scale;
            for (int i = first; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.position = center + (vertex.position - center) * scale;
                if (canClaim)
                {
                    Color color = vertex.color;
                    Color highlight = highlightColor;
                    highlight.a = color.a;
                    vertex.color = Color.Lerp(color, highlight, pulse * highlightStrength);
                }
                mesh.SetUIVertex(vertex, i);
            }
            rewardBounds = new Rect(scaledMin, (max - min) * scale);
            hasBounds = true;
        }
        public bool IsRaycastLocationValid(Vector2 screen, Camera camera)
        {
            if (!canClaim || !hasBounds) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, camera, out var point);
            var hit = new Rect(rewardBounds.min - hitPadding, rewardBounds.size + hitPadding * 2f);
            return hit.Contains(point);
        }
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !IsRaycastLocationValid(data.position, data.pressEventCamera)) return;
            canClaim = false;
            graphic.SetVerticesDirty();
            claim?.Invoke();
        }
    }
}

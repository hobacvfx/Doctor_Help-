using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TutorialOverlay : MaskableGraphic
    {
        [SerializeField] private RectTransform hand, caption;
        [Tooltip("Second finger for two-button taps. Empty: a copy of the hand is made when first needed.")]
        [SerializeField] private RectTransform secondHand;
        [SerializeField] private Text instruction;
        [SerializeField] private Button reviewNext;
        [SerializeField] private Color reviewMaskColor = new Color(0, 0, 0, .9f);
        [Header("Focus opening (Canvas units)")]
        [SerializeField, Min(0)] private float focusCornerRadius = 12;
        [SerializeField, Min(0)] private float focusFeather = 18;
        [SerializeField, Min(.1f)] private float tapPeriod = 1.1f;
        [SerializeField, Min(0)] private float tapTravel = 15;
        [SerializeField] private AnimationCurve tapPose = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField, Min(.5f)] private float dragPeriod = 2.2f;
        [SerializeField] private AnimationCurve dragMotion = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField, Min(1)] private float holdRingRadius = 38;
        [SerializeField, Min(1)] private float holdRingThickness = 9;
        [SerializeField, Min(0)] private float holdRingSideOffset = 140;
        [SerializeField] private Color holdRingTrack = new Color(.12f, .09f, .07f, .94f);
        [SerializeField] private Color holdRingFill = new Color(1f, .78f, .36f);

        private Rect opening;
        private Rect? readingArea;
        private bool hasOpening;
        private Vector2? holdRingCenter;
        private float holdProgress;
        private bool reviewing;
        private bool dimmed;
        private bool draggingPreview;
        private float dragStartedAt;
        private Material focusRenderMaterial, focusSourceMaterial;
        private static readonly int FocusStyle = Shader.PropertyToID("_FocusStyle");
        internal bool ReviewConfirmed { get; private set; }

        // Clone the final UI material, including any parent stencil settings. Never modify
        // the prefab's shared asset or Unity's cached stencil material.
        protected override void UpdateMaterial()
        {
            base.UpdateMaterial();
            if (!IsActive()) return;
            var source = base.materialForRendering;
            if (source == null || !source.HasProperty(FocusStyle)) return;
            if (focusRenderMaterial == null || focusSourceMaterial != source)
            {
                ReleaseFocusMaterial();
                focusSourceMaterial = source;
                focusRenderMaterial = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            }
            focusRenderMaterial.SetVector(FocusStyle,
                new Vector4(Mathf.Max(0, focusCornerRadius), Mathf.Max(0, focusFeather), 0, 0));
            canvasRenderer.SetMaterial(focusRenderMaterial, 0);
        }

        private void ReleaseFocusMaterial()
        {
            if (focusRenderMaterial != null)
            {
                if (Application.isPlaying) Destroy(focusRenderMaterial);
                else DestroyImmediate(focusRenderMaterial);
            }
            focusRenderMaterial = null;
            focusSourceMaterial = null;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (reviewNext != null) reviewNext.onClick.AddListener(ConfirmReview);
        }

        protected override void OnDisable()
        {
            if (reviewNext != null) reviewNext.onClick.RemoveListener(ConfirmReview);
            SetReview(false);
            dimmed = false;
            draggingPreview = false;
            base.OnDisable();
            ReleaseFocusMaterial();
        }

        protected override void OnDestroy()
        {
            ReleaseFocusMaterial();
            base.OnDestroy();
        }

        private void ConfirmReview() => ReviewConfirmed = reviewing;

        private TutorialAction? reviewAction;
        private void SetReview(bool enabled, TutorialAction? action = null)
        {
            if (reviewing == enabled && (!enabled || reviewAction == action)) return;
            reviewing = enabled;
            reviewAction = enabled ? action : null;
            ReviewConfirmed = false;
            if (reviewNext != null) reviewNext.gameObject.SetActive(enabled);
            SetVerticesDirty();
        }

        public void Present(Rect screenBounds, TutorialStep step, Rect? readingArea = null,
            Rect? captionAvoidanceArea = null, bool showHand = true, float handScale = 1f,
            Vector2? dragTo = null)
        {
            this.readingArea = readingArea;
            gameObject.SetActive(true);
            SetReview(step.Action == TutorialAction.ReviewSymptoms || step.Action == TutorialAction.ExplainStain ||
                step.Action == TutorialAction.ExplainXrayPower || step.Action == TutorialAction.ExplainDiscoveredSymptoms ||
                step.Action == TutorialAction.ExplainMiniGeneratorTaps || step.Action == TutorialAction.ExplainDartCount ||
                step.Action == TutorialAction.ExplainDartBalloon || step.Action == TutorialAction.ExplainDartWind ||
                step.Action == TutorialAction.ExplainMainObjective || step.Action == TutorialAction.ExplainQuestNeedle,
                step.Action);
            if (secondHand != null && step.Action != TutorialAction.PlayMiniGenerator &&
                step.Action != TutorialAction.ExplainMiniGeneratorTaps) secondHand.gameObject.SetActive(false);
            SetDimmed(step.Action == TutorialAction.SelectClean);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenBounds.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenBounds.max, null, out var max);
            var bounds = rectTransform.rect;
            float padding = step.Padding;
            var hole = Rect.MinMaxRect(Mathf.Clamp(min.x - padding, bounds.xMin, bounds.xMax),
                Mathf.Clamp(min.y - padding, bounds.yMin, bounds.yMax), Mathf.Clamp(max.x + padding, bounds.xMin, bounds.xMax),
                Mathf.Clamp(max.y + padding, bounds.yMin, bounds.yMax));
            if (!hasOpening || opening != hole)
            {
                hasOpening = true;
                opening = hole;
                SetVerticesDirty();
            }

            hand.gameObject.SetActive(showHand);
            caption.gameObject.SetActive(!string.IsNullOrEmpty(step.Instruction));
            if (instruction.text != step.Instruction) instruction.text = step.Instruction;
            float phase = Mathf.Repeat(Time.unscaledTime / tapPeriod, 1);
            float press = Mathf.Clamp01(tapPose.Evaluate(phase));
            Vector2 contact = screenBounds.center;
            if (step.Action == TutorialAction.UseTool)
                contact -= Vector2.Scale(step.HoldAreaOffset, new Vector2(Screen.width, Screen.height));
            bool showDrag = showHand && dragTo.HasValue;
            float gestureScale = Mathf.Lerp(1, .9f, press);
            Vector2 gestureOffset = Vector2.down * (tapTravel * handScale * (1 - press));
            if (showDrag)
            {
                if (!draggingPreview) dragStartedAt = Time.unscaledTime;
                float dragPhase = Mathf.Repeat((Time.unscaledTime - dragStartedAt) / dragPeriod, 1);
                float progress = Mathf.Clamp01((dragPhase - .12f) / .70f);
                contact = Vector2.Lerp(contact, dragTo.Value, dragMotion.Evaluate(progress));
                gestureScale = progress < 1 ? .9f : 1;
                gestureOffset = Vector2.zero;
            }
            draggingPreview = showDrag;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, contact, null, out var handAnchor);
            hand.anchoredPosition = handAnchor + step.HandOffset + gestureOffset;
            hand.localScale = Vector3.one * (gestureScale * handScale);

            float captionAreaTop = hole.yMax;
            float captionAreaBottom = hole.yMin;
            if (captionAvoidanceArea.HasValue)
            {
                Rect area = captionAvoidanceArea.Value;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, area.min, null, out var areaMin);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, area.max, null, out var areaMax);
                captionAreaTop = Mathf.Max(captionAreaTop, areaMax.y);
                captionAreaBottom = Mathf.Min(captionAreaBottom, areaMin.y);
            }
            float halfHeight = caption.rect.height * .5f;
            var nextRect = reviewing && reviewNext != null ? (RectTransform)reviewNext.transform : null;
            float nextHeight = nextRect != null ? nextRect.rect.height - nextRect.anchoredPosition.y : 0;
            float above = captionAreaTop + halfHeight + nextHeight + 22;
            float below = captionAreaBottom - halfHeight - 22;
            float minY = bounds.yMin + halfHeight + nextHeight + 18;
            bool belowFits = below >= minY;
            float y = (step.Action == TutorialAction.UseTool && belowFits) || above > bounds.yMax - halfHeight - 18 ? below : above;
            caption.anchoredPosition = new Vector2(0, Mathf.Clamp(y, minY, bounds.yMax - halfHeight - 18));
        }

        // Two fingers tapping two targets in turn (mini generator tutorial), with the same tap pose as the hand.
        // Returns which finger touched down this frame: bit 0 = first, bit 1 = second.
        internal int PresentAlternateTaps(Rect screenBounds, TutorialStep step, Vector2 first, Vector2 second)
        {
            Present(screenBounds, step, showHand: false);
            if (secondHand == null)
            {
                secondHand = Instantiate(hand, hand.parent, false);
                secondHand.name = hand.name + " (second finger)";
            }
            float phase = Mathf.Repeat(Time.unscaledTime / tapPeriod, 1);
            int touched = PlaceTapFinger(hand, first, phase, step, ref firstPress) ? 1 : 0;
            if (PlaceTapFinger(secondHand, second, Mathf.Repeat(phase + .5f, 1), step, ref secondPress)) touched |= 2;
            return touched;
        }

        private float firstPress, secondPress;

        private bool PlaceTapFinger(RectTransform finger, Vector2 screenPoint, float phase, TutorialStep step, ref float previousPress)
        {
            finger.gameObject.SetActive(true);
            float press = Mathf.Clamp01(tapPose.Evaluate(phase));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, null, out var anchor);
            finger.anchoredPosition = anchor + step.HandOffset + Vector2.down * (tapTravel * (1 - press));
            finger.localScale = Vector3.one * Mathf.Lerp(1, .9f, press);
            bool touched = press >= .9f && previousPress < .9f;
            previousPress = press;
            return touched;
        }

        public void Block()
        {
            gameObject.SetActive(true);
            SetReview(false);
            SetDimmed(false);
            hand.gameObject.SetActive(false);
            if (secondHand != null) secondHand.gameObject.SetActive(false);
            draggingPreview = false;
            caption.gameObject.SetActive(false);
            readingArea = null;
            if (!hasOpening) return;
            hasOpening = false;
            SetVerticesDirty();
        }

        private void SetDimmed(bool enabled)
        {
            if (dimmed == enabled) return;
            dimmed = enabled;
            SetVerticesDirty();
        }

        internal void ShowHoldProgress(Vector2 pointer, Vector2 magnifierOffset, float progress)
        {
            float scale = Screen.height / 1920f;
            float margin = (holdRingRadius + 8) * scale;
            float sideways = holdRingSideOffset * scale;
            var safe = ScreenSafeArea.Current;
            var point = pointer + magnifierOffset;
            point.x += point.x + sideways + margin <= safe.xMax ? sideways : -sideways;
            if (point.y + margin > safe.yMax) point.y = pointer.y - magnifierOffset.y;
            point.x = Mathf.Clamp(point.x, safe.xMin + margin, safe.xMax - margin);
            point.y = Mathf.Clamp(point.y, safe.yMin + margin, safe.yMax - margin);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point, null, out var center);
            hand.gameObject.SetActive(false);
            if (holdRingCenter == center && holdProgress == progress) return;
            holdRingCenter = center;
            holdProgress = progress;
            SetVerticesDirty();
        }

        internal void HideHoldProgress()
        {
            if (!holdRingCenter.HasValue) return;
            holdRingCenter = null;
            SetVerticesDirty();
        }

        public override bool Raycast(Vector2 screenPoint, Camera eventCamera)
        {
            if (!base.Raycast(screenPoint, eventCamera)) return false;
            if (reviewing) return true;
            if (dimmed) return !readingArea.HasValue || !readingArea.Value.Contains(screenPoint);
            if (readingArea.HasValue && readingArea.Value.Contains(screenPoint)) return false;
            return !hasOpening ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var local) ||
                !opening.Contains(local);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = rectTransform.rect;
            if (!hasOpening)
            {
                AddQuad(mesh, bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax);
            }
            else if (material != null && material.HasProperty(FocusStyle) && opening.width > 0 && opening.height > 0)
            {
                // Four solid strips and one local SDF patch, with no overlapping alpha
                // at their seams. UI progress rings retain ordinary vertex colors.
                float feather = Mathf.Max(0, focusFeather);
                var patch = Rect.MinMaxRect(Mathf.Max(bounds.xMin, opening.xMin - feather),
                    Mathf.Max(bounds.yMin, opening.yMin - feather),
                    Mathf.Min(bounds.xMax, opening.xMax + feather),
                    Mathf.Min(bounds.yMax, opening.yMax + feather));
                AddQuad(mesh, bounds.xMin, bounds.yMin, bounds.xMax, patch.yMin);
                AddQuad(mesh, bounds.xMin, patch.yMax, bounds.xMax, bounds.yMax);
                AddQuad(mesh, bounds.xMin, patch.yMin, patch.xMin, patch.yMax);
                AddQuad(mesh, patch.xMax, patch.yMin, bounds.xMax, patch.yMax);
                AddQuad(mesh, patch.xMin, patch.yMin, patch.xMax, patch.yMax, true);
            }
            else
            {
                AddQuad(mesh, bounds.xMin, bounds.yMin, bounds.xMax, opening.yMin);
                AddQuad(mesh, bounds.xMin, opening.yMax, bounds.xMax, bounds.yMax);
                AddQuad(mesh, bounds.xMin, opening.yMin, opening.xMin, opening.yMax);
                AddQuad(mesh, opening.xMax, opening.yMin, bounds.xMax, opening.yMax);
            }
            if (holdRingCenter.HasValue)
            {
                float scale = bounds.height / 1920f;
                float radius = holdRingRadius * scale;
                float thickness = Mathf.Min(holdRingThickness * scale, radius);
                AddRing(mesh, holdRingCenter.Value, radius, thickness, 1, holdRingTrack);
                if (holdProgress > 0)
                    AddRing(mesh, holdRingCenter.Value, radius - thickness * .12f, thickness * .76f,
                        holdProgress, holdRingFill);
            }
        }

        internal static void AddRing(VertexHelper mesh, Vector2 center, float radius, float thickness,
            float fill, Color tint)
        {
            int segments = Mathf.CeilToInt(64 * fill);
            int first = mesh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (2 * Mathf.PI * fill * i) / segments;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                mesh.AddVert(center + direction * radius, tint, Vector2.zero);
                mesh.AddVert(center + direction * (radius - thickness), tint, Vector2.zero);
                if (i == 0) continue;
                int edge = first + i * 2;
                mesh.AddTriangle(edge - 2, edge, edge - 1);
                mesh.AddTriangle(edge, edge + 1, edge - 1);
            }
        }

        private void AddQuad(VertexHelper mesh, float left, float bottom, float right, float top, bool focus = false)
        {
            if (right <= left || top <= bottom) return;
            int first = mesh.currentVertCount;
            Color tint = reviewing || dimmed ? reviewMaskColor : color;
            AddMaskVertex(mesh, new Vector2(left, bottom), tint, focus);
            AddMaskVertex(mesh, new Vector2(left, top), tint, focus);
            AddMaskVertex(mesh, new Vector2(right, top), tint, focus);
            AddMaskVertex(mesh, new Vector2(right, bottom), tint, focus);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        private void AddMaskVertex(VertexHelper mesh, Vector2 position, Color tint, bool focus)
        {
            var vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = tint;
            // All four UV0 components are part of the default Canvas vertex stream.
            // No additional Canvas shader channels or per-frame allocations needed.
            vertex.uv0 = focus
                ? new Vector4(position.x - opening.center.x, position.y - opening.center.y,
                    opening.width * .5f, opening.height * .5f)
                : Vector4.zero;
            mesh.AddVert(vertex);
        }
    }
}

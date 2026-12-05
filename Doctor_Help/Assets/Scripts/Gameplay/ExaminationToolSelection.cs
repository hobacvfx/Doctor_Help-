using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace DoctorHelp
{
    // Owns one selection and one pointer gesture for the entire examination scene.
    [DefaultExecutionOrder(-100)]
    public sealed class ExaminationToolSelection : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private ExaminationTool[] tools;
        [SerializeField] private Transform magnifier;
        [SerializeField] private XrayPower xrayPower;
        [Tooltip("A new X-ray hold must start above this desk sprite. Defaults to the SpriteRenderer on this object. Once started, the hold can move over the desk and buttons until release.")]
        [SerializeField] private SpriteRenderer deskSurface;
        [Tooltip("Touch-only offset of the magnifier and scan together, in pixels at a 1920px screen height. Positive Y lifts the lens above the finger.")]
        [SerializeField] private Vector2 touchMagnifierOffset = new Vector2(0, 240);
        [Header("Direct tool drag")]
        [SerializeField] private PatientSpawnPoint patients;
        [SerializeField] private SpriteRenderer dragPreview;
        [SerializeField, Min(1)] private float dragThresholdPixels = 18;
        [SerializeField, Min(16)] private float dragPreviewPixels = 110;
        private ExaminationTool dragCandidate;
        private PatientExaminationProfile dragPatient;
        private Vector2 pressPosition;
        private bool dragging;
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private bool available;
        private bool pointerWasHeld;
        private bool useGesture;
        private bool paused, unfocused;
        private int pointerId = int.MinValue;
        public event System.Action<ExaminationToolKind> ToolSelected;
        public ExaminationTool Selected { get; private set; }
        public bool IsAvailable => available;
        public Transform Magnifier => magnifier;
        internal Camera TargetCamera => targetCamera;
        internal ExaminationTool GetTool(ExaminationToolKind kind) =>
            tools == null ? null : System.Array.Find(tools, tool => tool != null && tool.Kind == kind);
        public Vector2 ScreenPosition { get; private set; }
        internal Vector2 TouchMagnifierOffset => touchMagnifierOffset * (Screen.height / 1920f);
        public Vector2 MagnifierScreenPosition => ScreenPosition +
            (pointerId >= 0 ? TouchMagnifierOffset : Vector2.zero);
        public bool IsUsingTool { get; private set; }
        public bool IsUsingXray => IsUsingTool && IsSelected(ExaminationToolKind.Xray) &&
            (xrayPower == null || xrayPower.CanUse);
        public bool IsUsingStethoscope => IsUsingTool && IsSelected(ExaminationToolKind.Stethoscope);
        public bool IsUsingThermometer => IsUsingTool && IsSelected(ExaminationToolKind.Thermometer);
        public bool IsSelected(ExaminationToolKind kind) => available && Selected != null && Selected.Kind == kind;

        private void Awake()
        {
            if (deskSurface == null) TryGetComponent(out deskSurface);
            if (patients == null) patients = FindFirstObjectByType<PatientSpawnPoint>();
        }

        public void SetAvailable(bool value)
        {
            available = value;
            ClearSelection();
            // Opening examination while a finger is down must not start a scan.
            pointerWasHeld = ReadPointer(out _, out _);
        }
        public void ClearSelection()
        {
            CancelDrag();
            Selected = null;
            useGesture = IsUsingTool = false;
            if (tools != null)
                foreach (var tool in tools) if (tool != null) tool.SetSelected(false);
        }
        private void OnEnable()
        {
            ClearSelection();
            pointerWasHeld = ReadPointer(out _, out _);
        }
        private void OnDisable() => ClearSelection();
        private void OnApplicationPause(bool value) { paused = value; if (value) { CancelDrag(); useGesture = IsUsingTool = false; } }
        private void OnApplicationFocus(bool value) { unfocused = !value; if (!value) { CancelDrag(); useGesture = IsUsingTool = false; } }
        private void Update()
        {
            bool held = ReadPointer(out var position, out int id);
            ProcessPointer(held, position, id);
        }
        internal void ProcessPointer(bool held, Vector2 position, int id)
        {
            ScreenPosition = position;
            IsUsingTool = false;
            if (!available || paused || unfocused || OfficeRewardedAdPause.Active || !held || (Selected != null && !Selected.isActiveAndEnabled))
            {
                CancelDrag();
                useGesture = false;
                if (Selected != null && !Selected.isActiveAndEnabled) ClearSelection();
            }
            else if (!pointerWasHeld)
            {
                pointerId = id;
                useGesture = false;
                if (!IsOverUI(position))
                {
                    var hit = FindTool(position);
                    if (hit != null)
                    {
                        if (hit.Kind == ExaminationToolKind.Xray && xrayPower != null && !xrayPower.CanUse)
                        {
                            ClearSelection();
                            xrayPower.ShowUnavailable();
                            pointerWasHeld = held;
                            return;
                        }
                        bool deselect = Selected == hit;
                        ClearSelection();
                        if (SupportsDrag(hit.Kind))
                        { dragCandidate = hit; pressPosition = position; dragPatient = patients != null ? patients.CurrentPatient : null; }
                        if (!deselect)
                        {
                            Selected = hit; hit.SetSelected(true);
                            ToolSelected?.Invoke(hit.Kind);
                        }
                    }
                    else useGesture = Selected != null &&
                        (Selected.Kind != ExaminationToolKind.Xray || CanBeginXray(position));
                }
            }
            if (held && id != pointerId) { CancelDrag(); useGesture = false; }
            if (held && dragCandidate != null && id == pointerId)
            {
                if (!dragCandidate.isActiveAndEnabled || IsOverPopup(position))
                { CancelDrag(); useGesture = false; }
                else
                {
                    float threshold = dragThresholdPixels * Mathf.Max(.5f, Screen.height / 960f);
                    if (!dragging && (position-pressPosition).sqrMagnitude >= threshold*threshold)
                    {
                        dragging = true;
                        if (Selected != dragCandidate)
                        {
                            Selected = dragCandidate; Selected.SetSelected(true); ToolSelected?.Invoke(Selected.Kind);
                        }
                    }
                    if (dragging)
                    {
                        // A consultation replacement cannot inherit a finger already held down.
                        if (patients == null || patients.CurrentPatient != dragPatient) { CancelDrag(); useGesture = false; }
                        else useGesture = PointerOnPatient(position) && !IsOverUI(position) &&
                            (Selected.Kind != ExaminationToolKind.Xray || CanBeginXray(position));
                    }
                }
            }
            // AllowsWorld gates tool selection; the tutorial's UseTool step instead opens a screen hold area.
            if (useGesture && Selected != null && Selected.Kind == ExaminationToolKind.Xray &&
                (paused || unfocused || IsOverPopup(position))) useGesture = false;
            IsUsingTool = available && !OfficeRewardedAdPause.Active && held && useGesture && Selected != null &&
                // X-ray owns its accepted gesture through release. Crossing a desk
                // button must not hide the offset lens or start another action.
                (Selected.Kind == ExaminationToolKind.Xray || !IsOverUI(position));
            UpdateDragPreview(held && dragging && !IsUsingTool && !IsOverUI(position), position);
            pointerWasHeld = held;
        }
        private static bool SupportsDrag(ExaminationToolKind kind) => kind == ExaminationToolKind.Xray ||
            kind == ExaminationToolKind.Stethoscope || kind == ExaminationToolKind.Thermometer;
        private void CancelDrag()
        {
            dragCandidate = null; dragPatient = null; dragging = false;
            if (dragPreview != null) dragPreview.gameObject.SetActive(false);
        }
        private bool PointerOnPatient(Vector2 screen)
        {
            var patient = patients != null ? patients.CurrentPatient : null;
            if (patient == null || !patient.HasArrived || patients.IsDeparting || patient.TreasureBody == null || targetCamera == null) return false;
            Bounds bounds = patient.TreasureBody.bounds;
            var dialogue = patient.GetComponent<NpcDialogue>();
            if (dialogue != null && dialogue.HeadRenderer != null) bounds.Encapsulate(dialogue.HeadRenderer.bounds);
            var ray = targetCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.forward, patient.Heart != null ? patient.Heart.position : patient.transform.position);
            if (!plane.Raycast(ray,out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }
        private void UpdateDragPreview(bool visible, Vector2 screen)
        {
            if (dragPreview == null) return;
            dragPreview.gameObject.SetActive(visible);
            if (!visible || dragCandidate == null || targetCamera == null) return;
            var source = dragCandidate.Kind == ExaminationToolKind.Xray && magnifier != null
                ? magnifier.GetComponent<SpriteRenderer>() : dragCandidate.Sprite;
            if (source == null || source.sprite == null) return;
            dragPreview.sprite = source.sprite;
            var ray = targetCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.forward, dragCandidate.transform.position);
            if (plane.Raycast(ray,out float distance)) dragPreview.transform.position = ray.GetPoint(distance) - Vector3.forward*.02f;
            float height = 2*targetCamera.orthographicSize*dragPreviewPixels/Mathf.Max(1,targetCamera.pixelHeight);
            float worldScale = height/Mathf.Max(.001f,source.sprite.bounds.size.y);
            var parent = dragPreview.transform.parent.lossyScale;
            dragPreview.transform.localScale = new Vector3(worldScale/Mathf.Abs(parent.x),worldScale/Mathf.Abs(parent.y),1);
        }
        private bool CanBeginXray(Vector2 position)
        {
            if (targetCamera == null || !targetCamera.pixelRect.Contains(position)) return false;
            if (deskSurface == null) return true;
            var ray = targetCamera.ScreenPointToRay(position);
            var plane = new Plane(Vector3.forward, deskSurface.transform.position);
            return plane.Raycast(ray, out float distance) && ray.GetPoint(distance).y > deskSurface.bounds.max.y;
        }
        private bool IsOverUI(Vector2 position)
        {
            if (DeskActionButton.IsOverButton(position, targetCamera)) return true;
            if (NpcDialogueNext.IsOverButton(position, targetCamera)) return true;
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            return uiHits.Count > 0;
        }
        private bool IsOverPopup(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            foreach (var hit in uiHits)
                if (hit.gameObject != null && hit.gameObject.GetComponentInParent<PopupAnimation>() != null) return true;
            return false;
        }
        private ExaminationTool FindTool(Vector2 position)
        {
            if (targetCamera == null || tools == null || !targetCamera.pixelRect.Contains(position)) return null;
            Ray ray = targetCamera.ScreenPointToRay(position);
            ExaminationTool best = null;
            foreach (var tool in tools)
            {
                if (tool == null || !tool.isActiveAndEnabled || !tool.Sprite.enabled || !FirstRunTutorial.AllowsWorld(tool)) continue;
                var hitArea = tool.HitArea;
                if (hitArea == null || !hitArea.isActiveAndEnabled) continue;
                var plane = new Plane(Vector3.forward, hitArea.transform.position);
                if (!plane.Raycast(ray, out float distance)) continue;
                if (!hitArea.OverlapPoint(ray.GetPoint(distance))) continue;
                if (best == null || tool.Sprite.sortingOrder > best.Sprite.sortingOrder) best = tool;
            }
            return best;
        }
        private static bool ReadPointer(out Vector2 position, out int id)
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                position = touch.primaryTouch.position.ReadValue();
                id = touch.primaryTouch.touchId.ReadValue();
                return true;
            }
            var mouse = Mouse.current;
            position = mouse != null ? mouse.position.ReadValue() : default;
            id = -1;
            return mouse != null && mouse.leftButton.isPressed;
        }
    }
}





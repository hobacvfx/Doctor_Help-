using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoctorHelp
{
    // "Your Supper" pantry (DinnerInventoryPopup.prefab): owned Dinner supplies in pages of 2 rows × 5 visible
    // columns that scroll horizontally, at least 10 cells (empty cells keep the paper frame). Cells are the
    // DinnerInventorySlot template; existing cells under the content are reused, never layered over.
    public sealed class DinnerPantryPanel : MonoBehaviour
    {
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private DinnerInventoryCell cellTemplate;
        [SerializeField] private Button closeButton, buySupplyButton, endDayButton;
        [SerializeField, Min(1)] private int rows = 2;
        [SerializeField, Min(1)] private int visibleColumns = 5;
        [SerializeField, Min(1)] private int minimumCells = 10;
        [SerializeField, Tooltip("Centre of the first cell inside the content, in canvas units.")]
        private Vector2 firstCell = new Vector2(44, 47);
        [SerializeField] private Vector2 cellStep = new Vector2(94, 94);
        [SerializeField] private Image dragIcon;
        [SerializeField, Min(.1f)] private float dragIconScale = 1.15f;

        private readonly List<DinnerInventoryCell> cells = new List<DinnerInventoryCell>();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private int pointerId = int.MinValue;
        private string draggedItem;
        private bool locked;
        private DinnerConsumeSlot draggedPlate;

        internal ScrollRect Scroll => scroll;
        internal IReadOnlyList<DinnerInventoryCell> Cells => cells;
        internal bool IsDragging => pointerId != int.MinValue;
        internal Button EndDayButton => endDayButton;
        internal Button BuySupplyButton => buySupplyButton;
        internal Button CloseButton => closeButton;
        internal event Action CloseRequested, BuySupplyRequested, EndDayRequested;
        // Returns true when the drop was accepted (food reserved, or medicine used).
        internal Func<DinnerConsumeSlot, string, bool> DropRequested;
        internal Func<DinnerConsumeSlot, bool> ReturnRequested;

        public bool IsConfigured => scroll != null && content != null && cellTemplate != null && closeButton != null &&
            buySupplyButton != null && endDayButton != null && dragIcon != null;

        private void Awake()
        {
            closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
            buySupplyButton.onClick.AddListener(() => { if (!locked) BuySupplyRequested?.Invoke(); });
            endDayButton.onClick.AddListener(() => EndDayRequested?.Invoke());
            dragIcon.raycastTarget = false;
            dragIcon.gameObject.SetActive(false);
        }

        internal void Refresh(PlayerProfileService profile, DinnerCatalog catalog)
        {
            var owned = new List<(DinnerSupplyDefinition supply, int amount)>();
            if (profile != null && profile.IsLoaded && catalog != null)
                foreach (var supply in catalog.Supplies)
                {
                    int amount = supply != null ? profile.DinnerQuantity(supply.Id) : 0;
                    if (amount > 0) owned.Add((supply, amount));
                }
            int perPage = rows * visibleColumns;
            int count = Math.Max(minimumCells, (owned.Count + perPage - 1) / perPage * perPage);
            CollectCells();
            while (cells.Count < count)
            {
                var cell = Instantiate(cellTemplate, content, false);
                cell.name = "Pantry Cell " + (cells.Count + 1);
                cells.Add(cell);
            }
            int columns = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                bool used = i < count;
                cell.gameObject.SetActive(used);
                if (!used) continue;
                int page = i / perPage, row = i % perPage / visibleColumns, column = page * visibleColumns + i % visibleColumns;
                columns = Math.Max(columns, column + 1);
                var rect = (RectTransform)cell.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
                rect.anchoredPosition = new Vector2(firstCell.x + column * cellStep.x, firstCell.y - row * cellStep.y);
                if (i < owned.Count) cell.Bind(this, owned[i].supply, owned[i].amount);
                else cell.Bind(this, null, 0);
            }
            float cellWidth = ((RectTransform)cellTemplate.transform).rect.width;
            float width = firstCell.x - cellWidth / 2 + (columns - 1) * cellStep.x + cellWidth + (firstCell.x - cellWidth / 2);
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            content.sizeDelta = new Vector2(Math.Max(viewport.rect.width, width), content.sizeDelta.y);
            scroll.horizontal = true;
            scroll.vertical = false;
        }

        private void CollectCells()
        {
            cells.Clear();
            foreach (Transform child in content)
                if (child.TryGetComponent<DinnerInventoryCell>(out var cell)) cells.Add(cell);
        }

        internal void SetLocked(bool value)
        {
            locked = value;
            if (value) CancelItemDrag();
        }

        internal void SetEndDayInteractable(bool value) => endDayButton.interactable = value;

        internal bool BeginItemDrag(DinnerInventoryCell cell, PointerEventData data)
        {
            if (locked || IsDragging || data.button != PointerEventData.InputButton.Left || string.IsNullOrEmpty(cell.ItemId))
                return false;
            pointerId = data.pointerId;
            scroll.StopMovement();
            draggedPlate = null;
            draggedItem = cell.ItemId;
            dragIcon.sprite = cell.ItemImage.sprite;
            dragIcon.preserveAspect = true;
            dragIcon.rectTransform.sizeDelta = cell.ItemImage.rectTransform.rect.size * dragIconScale;
            dragIcon.transform.SetAsLastSibling();
            dragIcon.gameObject.SetActive(true);
            MoveItemDrag(data);
            return true;
        }

        internal bool BeginPlateDrag(DinnerConsumeSlot slot, PointerEventData data)
        {
            if (locked || IsDragging || !isActiveAndEnabled || data.button != PointerEventData.InputButton.Left || !slot.ShowsItem)
                return false;
            scroll.StopMovement();
            pointerId = data.pointerId;
            draggedPlate = slot;
            draggedItem = null;
            dragIcon.sprite = slot.ItemImage.sprite;
            dragIcon.preserveAspect = true;
            dragIcon.rectTransform.sizeDelta = slot.ItemImage.rectTransform.rect.size * dragIconScale;
            dragIcon.transform.SetAsLastSibling();
            dragIcon.gameObject.SetActive(true);
            MoveItemDrag(data);
            return true;
        }

        internal void MoveItemDrag(PointerEventData data)
        {
            if (!IsDragging || data.pointerId != pointerId) return;
            var canvas = dragIcon.canvas.rootCanvas;
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)dragIcon.transform.parent,
                data.position, eye, out var local)) dragIcon.rectTransform.anchoredPosition = local;
        }

        internal void EndItemDrag(PointerEventData data)
        {
            if (!IsDragging || data.pointerId != pointerId) return;
            string id = draggedItem;
            var sourcePlate = draggedPlate;
            bool returnToPantry = false;
            DinnerConsumeSlot target = null;
            if (!locked && EventSystem.current != null)
            {
                hits.Clear();
                EventSystem.current.RaycastAll(data, hits);
                foreach (var hit in hits)
                {
                    if (sourcePlate != null)
                    {
                        returnToPantry = hit.gameObject.transform.IsChildOf(transform);
                        break; // A shop/modal above the pantry blocks returning food.
                    }
                    target = hit.gameObject.GetComponentInParent<DinnerConsumeSlot>();
                    if (target != null) break;
                    // Anything else on top (e.g. the pantry itself or another popup) blocks the drop.
                    if (hit.gameObject.GetComponentInParent<Selectable>() != null ||
                        hit.gameObject.transform.IsChildOf(transform)) break;
                }
            }
            CancelItemDrag();
            if (sourcePlate != null)
            {
                if (returnToPantry) ReturnRequested?.Invoke(sourcePlate);
                return;
            }
            // Dropped outside a target, on the wrong kind, an eaten plate or without stock: DropRequested refuses
            // and nothing is used.
            if (target != null && target.isActiveAndEnabled) DropRequested?.Invoke(target, id);
        }

        internal void CancelItemDrag()
        {
            pointerId = int.MinValue;
            draggedItem = null;
            draggedPlate = null;
            if (dragIcon != null) dragIcon.gameObject.SetActive(false);
        }

        private void OnDisable() => CancelItemDrag();
        private void OnApplicationPause(bool paused) { if (paused) CancelItemDrag(); }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelItemDrag(); }
    }
}

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DoctorHelp
{
    // A 44×44 drop target: a plate (food, one meal per person per evening) or a person's medicine slot (shown only
    // while that person needs medicine, or holds a used-medicine icon). Plated food hides the frame and can be
    // dragged back to the pantry until End day. Medicine is used immediately; the corner X stays hidden.
    [DefaultExecutionOrder(1000)] // Position food after DinnerScreenFollower has placed the plate target.
    public sealed class DinnerConsumeSlot : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private DinnerMember member;
        [SerializeField] private DinnerSupplyKind accepts;
        [SerializeField] private Image item;
        [SerializeField] private GameObject removeMark;
        [SerializeField] private Image frame;
        [SerializeField] private SpriteRenderer platedFood;
        [SerializeField] private Camera platedFoodCamera;
        private readonly Vector3[] corners = new Vector3[4];
        private DinnerPantryPanel pantry;
        private bool canReturn, dragging;

        internal DinnerMember Member => member;
        internal DinnerSupplyKind Accepts => accepts;
        internal bool ShowsItem => item != null && item.gameObject.activeSelf;
        public bool IsConfigured => item != null;
        internal Image ItemImage => item;
        internal void BindDrag(DinnerPantryPanel owner, bool refundable) { pantry = owner; canReturn = refundable; }

        internal void Show(Sprite eaten)
        {
            item.sprite = eaten;
            // The transparent UI image remains a touch target; the actual meal lives on the world table.
            item.color = platedFood != null ? Color.clear : Color.white;
            item.preserveAspect = true;
            item.gameObject.SetActive(eaten != null);
            if (frame != null) frame.enabled = accepts != DinnerSupplyKind.Food || eaten == null;
            if (platedFood != null)
            {
                platedFood.sprite = eaten;
                platedFood.enabled = eaten != null;
                PlaceWorldFood();
            }
            if (removeMark != null) removeMark.SetActive(false);
        }

        private void LateUpdate() => PlaceWorldFood();

        private void PlaceWorldFood()
        {
            if (platedFood == null || !platedFood.enabled || platedFood.sprite == null || platedFoodCamera == null) return;
            var canvas = item.canvas;
            // The ending disables UI canvases; keep the last world pose while the couple eats.
            if (canvas == null || !canvas.isActiveAndEnabled) return;
            canvas = canvas.rootCanvas;
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var parent = platedFood.transform.parent;
            float depth = platedFoodCamera.WorldToScreenPoint(parent.position).z;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(eye, item.rectTransform.TransformPoint(item.rectTransform.rect.center));
            platedFood.transform.position = platedFoodCamera.ScreenToWorldPoint(new Vector3(centre.x, centre.y, depth));
            item.rectTransform.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(eye, corners[0]), b = RectTransformUtility.WorldToScreenPoint(eye, corners[2]);
            Vector3 localA = parent.InverseTransformPoint(platedFoodCamera.ScreenToWorldPoint(new Vector3(a.x, a.y, depth)));
            Vector3 localB = parent.InverseTransformPoint(platedFoodCamera.ScreenToWorldPoint(new Vector3(b.x, b.y, depth)));
            float scale = Mathf.Min(Mathf.Abs(localB.x - localA.x) / platedFood.sprite.bounds.size.x,
                Mathf.Abs(localB.y - localA.y) / platedFood.sprite.bounds.size.y);
            platedFood.transform.localScale = new Vector3(scale, scale, 1f);
        }

        public void OnBeginDrag(PointerEventData data)
        { dragging = canReturn && pantry != null && pantry.BeginPlateDrag(this, data); }
        public void OnDrag(PointerEventData data) { if (dragging) pantry.MoveItemDrag(data); }
        public void OnEndDrag(PointerEventData data)
        { if (dragging) pantry.EndItemDrag(data); dragging = false; }
        private void OnDisable() { if (dragging) pantry?.CancelItemDrag(); dragging = false; }
    }
}

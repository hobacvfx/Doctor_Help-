using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoctorHelp
{
    // One 88×88 pantry cell (DinnerInventorySlot.prefab): item art and quantity badge, no name. Empty cells keep the
    // paper frame only. Filled cells carry items in every direction; empty cells forward drags to pantry scrolling.
    public sealed class DinnerInventoryCell : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler,
        IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image item;
        [SerializeField] private GameObject quantityBadge;
        [SerializeField] private Text quantity;

        private DinnerPantryPanel owner;
        private bool draggingItem, forwardingScroll;
        internal string ItemId { get; private set; }
        internal int Quantity { get; private set; }
        internal Image ItemImage => item;
        public bool IsConfigured => item != null && quantityBadge != null && quantity != null;

        internal void Bind(DinnerPantryPanel panel, DinnerSupplyDefinition supply, int amount)
        {
            owner = panel;
            ItemId = supply?.Id;
            Quantity = supply != null ? amount : 0;
            item.sprite = supply?.Icon;
            item.preserveAspect = true;
            item.gameObject.SetActive(supply != null);
            quantityBadge.SetActive(supply != null);
            quantity.text = supply != null ? amount.ToString() : "";
        }

        public void OnInitializePotentialDrag(PointerEventData data) => owner?.Scroll?.OnInitializePotentialDrag(data);

        public void OnBeginDrag(PointerEventData data)
        {
            draggingItem = forwardingScroll = false;
            if (owner == null) return;
            if (!string.IsNullOrEmpty(ItemId) && owner.BeginItemDrag(this, data))
            {
                draggingItem = true;
                return;
            }
            forwardingScroll = owner.Scroll != null;
            if (forwardingScroll) owner.Scroll.OnBeginDrag(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (draggingItem) owner.MoveItemDrag(data);
            else if (forwardingScroll) owner.Scroll.OnDrag(data);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (draggingItem) owner.EndItemDrag(data);
            else if (forwardingScroll) owner.Scroll.OnEndDrag(data);
            draggingItem = forwardingScroll = false;
        }

        private void OnDisable()
        {
            if (draggingItem) owner?.CancelItemDrag();
            draggingItem = forwardingScroll = false;
        }
    }
}

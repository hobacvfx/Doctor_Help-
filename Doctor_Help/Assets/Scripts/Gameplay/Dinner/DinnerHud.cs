using System;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // Root of the Dinner interface (DinnerInterfaceDemo.prefab, placed in DiningRoom before Play). Binds profile data
    // (statuses, plates, medicine slots, pantry, shop) and forwards actions to PlayerProfileService transactions.
    // Layout, colours, fonts and static text stay in the prefab.
    public sealed class DinnerHud : MonoBehaviour
    {
        [SerializeField] private Text eveningLabel;
        [SerializeField] private string eveningFormat = "Evening · Day {0}";
        [SerializeField] private DinnerStatusBadge[] statuses = Array.Empty<DinnerStatusBadge>();
        [SerializeField] private DinnerConsumeSlot[] slots = Array.Empty<DinnerConsumeSlot>();
        [SerializeField] private Button openPantryButton;
        [SerializeField] private DinnerPantryPanel pantry;
        [SerializeField] private DinnerShopPanel shop;
        [SerializeField] private Text message;
        [SerializeField, Min(0)] private float messageSeconds = 2.5f;
        [SerializeField] private CanvasGroup group;

        private PlayerProfileService profile;
        private DinnerCatalog catalog;
        private float messageUntil;
        private bool busy;
        internal event Action EndDayRequested;
        internal DinnerPantryPanel Pantry => pantry;
        internal DinnerShopPanel Shop => shop;
        internal DinnerStatusBadge[] Statuses => statuses;
        internal DinnerConsumeSlot[] Slots => slots;
        internal string Message => message != null && message.gameObject.activeSelf ? message.text : null;

        public bool IsConfigured => eveningLabel != null && statuses != null && statuses.Length == 4 &&
            Array.TrueForAll(statuses, status => status != null && status.IsConfigured) && slots != null && slots.Length == 4 &&
            Array.TrueForAll(slots, slot => slot != null && slot.IsConfigured) && openPantryButton != null &&
            pantry != null && pantry.IsConfigured && shop != null && shop.IsConfigured && message != null && group != null;

        private void Awake()
        {
            openPantryButton.onClick.AddListener(OpenPantry);
            pantry.CloseRequested += ClosePantry;
            pantry.BuySupplyRequested += OpenShop;
            pantry.EndDayRequested += () => { if (!busy) EndDayRequested?.Invoke(); };
            pantry.DropRequested = Drop;
            pantry.ReturnRequested = ReturnFood;
            shop.CloseRequested += CloseShop;
            shop.BuyRequested += Buy;
            message.gameObject.SetActive(false);
        }

        internal void Bind(PlayerProfileService service, DinnerCatalog data, int day)
        {
            if (profile != null) profile.Changed -= Refresh;
            profile = service;
            catalog = data;
            if (profile != null) profile.Changed += Refresh;
            eveningLabel.text = string.Format(eveningFormat, day);
            shop.gameObject.SetActive(false);
            pantry.gameObject.SetActive(true);
            openPantryButton.gameObject.SetActive(false);
            SetInteractable(true);
            Refresh();
        }

        internal void Refresh()
        {
            // Keep the plates visible during the ending even after its checkpoint clears Dinner.
            if (busy || profile == null || !profile.IsLoaded) return;
            foreach (var status in statuses)
            {
                bool dead = profile.IsDead(status.Member);
                status.gameObject.SetActive(!dead);
                if (dead) continue;
                // Preview only the reserved food; the actual profile is changed by the End day checkpoint.
                var meal = catalog?.Find(profile.DinnerPreparedFood(status.Member));
                float predicted = status.Stat == DinnerStat.Hunger
                    ? profile.Hunger(status.Member) + (meal?.HungerGain ?? 0f)
                    : profile.Health(status.Member) + (meal?.HealthGain ?? 0f);
                status.Show(Mathf.Clamp(predicted, 0f, DinnerRules.StatMax));
            }
            float threshold = catalog != null ? catalog.MedicineSlotBelowHealth : 8f;
            foreach (var slot in slots)
            {
                if (profile.IsDead(slot.Member)) { slot.gameObject.SetActive(false); continue; }
                slot.gameObject.SetActive(true);
                if (slot.Accepts == DinnerSupplyKind.Food)
                {
                    var eaten = catalog?.Find(profile.DinnerFoodEaten(slot.Member));
                    slot.Show(eaten?.Icon);
                    slot.BindDrag(pantry, !busy && !string.IsNullOrEmpty(profile.DinnerPreparedFood(slot.Member)));
                }
                else
                {
                    var medicine = catalog?.Find(profile.DinnerMedicineUsed(slot.Member));
                    slot.Show(medicine?.Icon);
                    slot.BindDrag(pantry, false);
                    float health = profile.Health(slot.Member);
                    // Below the threshold, or ill and not yet full (full Health days cure an illness).
                    slot.gameObject.SetActive(medicine != null || health < threshold || (profile.IsIll(slot.Member) && health < DinnerRules.StatMax - 1e-4f));
                }
            }
            pantry.Refresh(profile, catalog);
            shop.Refresh(profile, catalog);
        }

        private bool Drop(DinnerConsumeSlot slot, string itemId)
        {
            if (busy || profile == null) return false;
            if (profile.TryConsumeDinnerSupply(slot.Member, itemId, slot.Accepts, out var error)) return true;
            ShowMessage(error);
            return false;
        }

        private bool ReturnFood(DinnerConsumeSlot slot)
        {
            if (busy || profile == null) return false;
            if (profile.TryReturnDinnerFood(slot.Member, out var error)) return true;
            ShowMessage(error);
            return false;
        }

        private void Buy(DinnerSupplyCard card)
        {
            if (busy || profile == null) return;
            if (!profile.TryBuyDinnerSupply(card.ItemId, out var error)) shop.ShowMessage(error);
            else shop.ShowPurchase(card);
        }

        private void OpenPantry()
        {
            if (busy) return;
            pantry.gameObject.SetActive(true);
            openPantryButton.gameObject.SetActive(false);
        }

        private void ClosePantry()
        {
            pantry.gameObject.SetActive(false);
            openPantryButton.gameObject.SetActive(true);
        }

        private void OpenShop()
        {
            if (busy) return;
            shop.Refresh(profile, catalog);
            shop.gameObject.SetActive(true);
        }

        private void CloseShop() => shop.gameObject.SetActive(false);

        internal void SetBusy(bool value)
        {
            busy = value;
            pantry.SetLocked(value);
            pantry.SetEndDayInteractable(!value);
            pantry.BuySupplyButton.interactable = !value;
            if (value) shop.gameObject.SetActive(false);
        }

        internal void SetInteractable(bool value)
        {
            group.interactable = value;
            group.blocksRaycasts = value;
            if (!value) pantry.CancelItemDrag();
        }

        internal void ShowError(string text)
        {
            pantry.gameObject.SetActive(true); // End day lives in the pantry footer.
            openPantryButton.gameObject.SetActive(false);
            ShowMessage(text);
        }

        internal void ShowMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            message.text = text;
            message.gameObject.SetActive(true);
            messageUntil = Time.unscaledTime + messageSeconds;
        }

        private void Update()
        {
            if (messageUntil > 0 && Time.unscaledTime >= messageUntil)
            {
                message.gameObject.SetActive(false);
                messageUntil = 0;
            }
        }

        private void OnDestroy()
        {
            if (profile != null) profile.Changed -= Refresh;
        }
    }
}

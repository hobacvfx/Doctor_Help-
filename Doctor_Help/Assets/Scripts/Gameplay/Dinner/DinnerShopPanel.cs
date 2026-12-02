using System;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // "Buy supply" (DinnerSupplyShopPopup.prefab): a full-screen modal with the 12 vertical-scrolling cards. Buying
    // needs the full price in gold and adds one item to the Dinner pantry. Not the furniture shop: no equip, and it
    // is open from the first evening.
    public sealed class DinnerShopPanel : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Text footer;
        [SerializeField, Min(0)] private float messageSeconds = 2f;
        [SerializeField] private DinnerPurchaseFeedback purchaseFeedbackTemplate;

        private DinnerSupplyCard[] cards = Array.Empty<DinnerSupplyCard>();
        private string footerText;
        private float messageUntil;
        internal event Action<DinnerSupplyCard> BuyRequested;
        internal event Action CloseRequested;
        internal DinnerSupplyCard[] Cards => cards;
        internal bool IsOpen => gameObject.activeSelf;
        public bool IsConfigured => closeButton != null && GetComponentsInChildren<DinnerSupplyCard>(true).Length > 0;

        private void Awake()
        {
            cards = GetComponentsInChildren<DinnerSupplyCard>(true);
            foreach (var card in cards) card.BuyRequested += OnBuy;
            closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
            if (footer != null) footerText = footer.text;
        }

        private void OnBuy(DinnerSupplyCard card) => BuyRequested?.Invoke(card);

        internal void ShowPurchase(DinnerSupplyCard card)
        {
            if (purchaseFeedbackTemplate == null) return;
            var feedback = Instantiate(purchaseFeedbackTemplate, purchaseFeedbackTemplate.transform.parent, false);
            var canvas = card.Art.canvas.rootCanvas;
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(eye, card.Art.rectTransform.TransformPoint(card.Art.rectTransform.rect.center));
            feedback.Play(card.Art.sprite, screen, eye);
        }

        internal void Refresh(PlayerProfileService profile, DinnerCatalog catalog)
        {
            if (cards.Length == 0) cards = GetComponentsInChildren<DinnerSupplyCard>(true);
            int money = profile != null && profile.IsLoaded ? profile.Money : 0;
            foreach (var card in cards)
            {
                var supply = catalog != null ? catalog.Find(card.ItemId) : null;
                int price = catalog != null ? catalog.PriceOf(supply) : 0;
                card.Bind(supply, price, supply != null && money >= price);
            }
        }

        internal void ShowMessage(string message)
        {
            if (footer == null || string.IsNullOrEmpty(message)) return;
            footer.text = message;
            messageUntil = Time.unscaledTime + messageSeconds;
        }

        private void Update()
        {
            if (footer != null && messageUntil > 0 && Time.unscaledTime >= messageUntil)
            {
                footer.text = footerText;
                messageUntil = 0;
            }
        }

        private void OnDisable()
        {
            if (footer != null && footerText != null) footer.text = footerText;
            messageUntil = 0;
        }
    }
}

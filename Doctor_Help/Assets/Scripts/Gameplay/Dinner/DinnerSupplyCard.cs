using System;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // A shop card (Resources/DinnerSupplies/*.prefab). Layout, fonts and static text stay in the prefab; the item's
    // name, art, description and price are bound from DinnerCatalog by itemId, the stable save key.
    public sealed class DinnerSupplyCard : MonoBehaviour
    {
        [SerializeField] private string itemId;
        [SerializeField] private Text itemName;
        [SerializeField] private Image art;
        [SerializeField] private Text description;
        [SerializeField] private Text price;
        [SerializeField] private Button buy;

        public string ItemId => itemId;
        internal Button BuyButton => buy;
        internal Image Art => art;
        internal event Action<DinnerSupplyCard> BuyRequested;
        public bool IsConfigured => !string.IsNullOrWhiteSpace(itemId) && itemName != null && art != null &&
            description != null && price != null && buy != null;

        private void Awake() => buy.onClick.AddListener(() => BuyRequested?.Invoke(this));

        internal void Bind(DinnerSupplyDefinition supply, int cost, bool affordable)
        {
            gameObject.SetActive(supply != null);
            if (supply == null) return;
            itemName.text = supply.DisplayName;
            art.sprite = supply.Icon;
            art.preserveAspect = true;
            description.text = supply.Description;
            price.text = cost.ToString();
            buy.interactable = affordable;
        }
    }
}

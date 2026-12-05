using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{
    public enum DinnerSupplyKind { Food = 0, Medicine = 1 }

    // One Dinner consumable. The ID is the save key; names, order, price and gains can be edited freely.
    [Serializable]
    public sealed class DinnerSupplyDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private DinnerSupplyKind kind;
        [SerializeField, Min(0)] private float hungerGain;
        [SerializeField, Min(0)] private float healthGain;
        [SerializeField, Min(0), Tooltip("Used only when the catalog's Auto Price is off.")] private int price = 10;
        [SerializeField, TextArea, Tooltip("Food intentionally reads \"Reduces Hunger by ...\" even though eating raises the Hunger stat.")]
        private string description;
        [SerializeField] private Sprite icon;
        [SerializeField, Min(0), Tooltip("Granted once when a profile first receives Dinner supplies (new game, or a save from before Dinner existed).")]
        private int initialQuantity;

        public string Id => id;
        public string DisplayName => displayName;
        public DinnerSupplyKind Kind => kind;
        public float HungerGain => hungerGain;
        public float HealthGain => healthGain;
        public int Price => price;
        public string Description => description;
        public Sprite Icon => icon;
        public int InitialQuantity => initialQuantity;
#if UNITY_EDITOR
        internal void EditorSetPrice(int value) => price = value;
#endif
        public bool IsConfigured => !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(displayName) && price >= 0 &&
            hungerGain >= 0f && healthGain >= 0f && initialQuantity >= 0;

        public DinnerSupplyDefinition(string id, string displayName, DinnerSupplyKind kind, float hungerGain, float healthGain,
            int price, string description, Sprite icon, int initialQuantity)
        {
            this.id = id; this.displayName = displayName; this.kind = kind; this.hungerGain = hungerGain;
            this.healthGain = healthGain; this.price = price; this.description = description; this.icon = icon;
            this.initialQuantity = initialQuantity;
        }
    }

    // Inspector-editable Dinner data (Resources/Dinner/DinnerCatalog). Created once from the design JSON by an
    // editor tool; nothing overwrites it at startup.
    [CreateAssetMenu(menuName = "Doctor Help/Dinner/Dinner Catalog", fileName = ResourceName)]
    public sealed class DinnerCatalog : ScriptableObject
    {
        public const string ResourceName = "DinnerCatalog";
        public const string ResourcePath = "Dinner/" + ResourceName;

        [Header("Hunger / Health (hidden stats, 0..10)")]
        [SerializeField, Range(0, 10)] private float initialHunger = 7f;
        [SerializeField, Range(0, 10)] private float initialHealth = 7f;
        [SerializeField, Min(0), Tooltip("Hunger lost at the start of each new day: base + elapsedDays × perElapsedDay.")]
        private float dailyHungerBase = 1.25f;
        [SerializeField, Min(0), Tooltip("Hunger loss per elapsed day.")] private float dailyPerElapsedDay = .05f;

        [Header("Illness (2026-12-01): Health only drops while a person is ill")]
        [SerializeField, Range(0, 1), Tooltip("Chance to fall ill at the start of a day: base + elapsedDays × perDay, capped.")]
        private float illnessBaseChance = .10f;
        [SerializeField, Range(0, 1)] private float illnessChancePerDay = .005f;
        [SerializeField, Range(0, 1)] private float illnessMaxChance = .60f;
        [SerializeField, Min(0), Tooltip("Health lost each morning while ill: base + elapsedDays × perDay, capped.")]
        private float illnessBaseLoss = .5f;
        [SerializeField, Min(0)] private float illnessLossPerDay = .1f;
        [SerializeField, Min(0)] private float illnessMaxLoss = 4f;
        [SerializeField, Min(1), Tooltip("Days in a row ending at full Health (counted from falling ill) that cure the illness.")]
        private int recoveryFullHealthDays = 2;

        [Header("Prices")]
        [SerializeField, Tooltip("Price = gold per 0.5 Hunger × (Hunger gain / 0.5) + gold per 0.5 Health × (Health gain / 0.5).")]
        private bool autoPrice = true;
        [SerializeField, Min(0)] private int goldPerHalfHunger = 20;
        [SerializeField, Min(0)] private int goldPerHalfHealth = 40;
        [SerializeField, Range(0, 10), Tooltip("Each person's medicine slot shows while Health is below this.")]
        private float medicineSlotBelowHealth = 8f;

        [Header("Supplies")]
        [SerializeField] private List<DinnerSupplyDefinition> supplies = new List<DinnerSupplyDefinition>();

        public float InitialHunger => initialHunger;
        public float InitialHealth => initialHealth;
        public float MedicineSlotBelowHealth => medicineSlotBelowHealth;
        public IReadOnlyList<DinnerSupplyDefinition> Supplies => supplies;

        // elapsedDays: calendar days completed before the new day (day 1 → 2 uses 1).
        public float HungerDecay(int elapsedDays) => dailyHungerBase + Math.Max(0, elapsedDays) * dailyPerElapsedDay;
        public float IllnessChance(int elapsedDays) =>
            Math.Min(illnessMaxChance, illnessBaseChance + Math.Max(0, elapsedDays) * illnessChancePerDay);
        public float IllnessLoss(int elapsedDays) => Math.Min(illnessMaxLoss, illnessBaseLoss + Math.Max(0, elapsedDays) * illnessLossPerDay);
        public int RecoveryFullHealthDays => recoveryFullHealthDays;

        public int PriceOf(DinnerSupplyDefinition supply)
        {
            if (supply == null) return 0;
            if (!autoPrice) return supply.Price;
            return Mathf.RoundToInt(supply.HungerGain / .5f * goldPerHalfHunger + supply.HealthGain / .5f * goldPerHalfHealth);
        }

#if UNITY_EDITOR
        // Keeps the per-item Price fields showing the automatic prices in the Inspector.
        private void OnValidate()
        {
            if (!autoPrice || supplies == null) return;
            foreach (var supply in supplies) supply?.EditorSetPrice(PriceOf(supply));
        }
#endif

        public DinnerSupplyDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var supply in supplies)
                if (supply != null && supply.Id == id) return supply;
            return null;
        }

        public bool IsConfigured
        {
            get
            {
                if (supplies == null || supplies.Count == 0) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var supply in supplies)
                    if (supply == null || !supply.IsConfigured || !ids.Add(supply.Id)) return false;
                return true;
            }
        }

        private static DinnerCatalog cached;
        public static DinnerCatalog Load()
        {
            if (cached == null) cached = Resources.Load<DinnerCatalog>(ResourcePath);
            return cached;
        }

#if UNITY_EDITOR
        public void EditorSet(float hunger, float health, float hungerBase, float healthBase, float perDay,
            List<DinnerSupplyDefinition> definitions)
        {
            initialHunger = hunger; initialHealth = health; dailyHungerBase = hungerBase;
            dailyPerElapsedDay = perDay; supplies = definitions;
        }
#endif
    }

    public enum HungerStatus { Starving, VeryHungry, Hungry, Full }
    public enum HealthStatus { Critical, VerySick, MildFever, Healthy }

    public static class DinnerRules
    {
        public static FamilySkin Appearance(bool dead, float hunger, float health) => dead ? FamilySkin.Ghost :
            hunger < 2f ? FamilySkin.Starving : hunger < 5f ? FamilySkin.VeryHungry :
            health < 2f ? FamilySkin.Critical : FamilySkin.Normal;
        public const float StatMin = 0f;
        public const float StatMax = 10f;
        public static float Clamp(float value) => Mathf.Clamp(value, StatMin, StatMax);
        public static bool IsValidStat(float value) => value >= StatMin && value <= StatMax; // NaN fails.

        // <2 Starving; [2,5) Very Hungry; [5,8) Hungry; [8,10] Full.
        public static HungerStatus Hunger(float value) =>
            value < 2f ? HungerStatus.Starving : value < 5f ? HungerStatus.VeryHungry : value < 8f ? HungerStatus.Hungry : HungerStatus.Full;
        // <2 Critical; [2,5) Very Sick; [5,8) Mild Fever (includes 7–<8); [8,10] Healthy.
        public static HealthStatus Health(float value) =>
            value < 2f ? HealthStatus.Critical : value < 5f ? HealthStatus.VerySick : value < 8f ? HealthStatus.MildFever : HealthStatus.Healthy;
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    public enum DinnerStat { Hunger = 0, Health = 1 }

    // A status above a person's head: round 30×30 icon and white name. Name/icon come from the four status prefabs
    // (Resources/UI/Dinner/Status), ordered from worst to best; this only swaps them, layout stays in the prefab.
    public sealed class DinnerStatusBadge : MonoBehaviour
    {
        [SerializeField] private DinnerMember member;
        [SerializeField] private DinnerStat stat;
        [SerializeField] private Text label;
        [SerializeField] private Image icon;
        [SerializeField, Tooltip("Hunger: Starving, Very Hungry, Hungry, Full. Health: Critical, Very Sick, Mild Fever, Healthy.")]
        private GameObject[] variants = new GameObject[4];

        internal DinnerMember Member => member;
        internal DinnerStat Stat => stat;
        internal int ShownIndex { get; private set; } = -1;
        internal string ShownText => label != null ? label.text : null;
        public bool IsConfigured => label != null && icon != null && variants != null && variants.Length == 4 &&
            System.Array.TrueForAll(variants, variant => variant != null && variant.GetComponentInChildren<Text>(true) != null &&
                variant.GetComponentInChildren<Image>(true) != null);

        internal void Show(float value)
        {
            int index = stat == DinnerStat.Hunger ? (int)DinnerRules.Hunger(value) : (int)DinnerRules.Health(value);
            ShownIndex = index;
            var variant = variants[index];
            label.text = variant.GetComponentInChildren<Text>(true).text;
            icon.sprite = variant.GetComponentInChildren<Image>(true).sprite;
        }
    }
}

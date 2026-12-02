using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    [DisallowMultipleComponent]
    public sealed class XrayStationDisplay : MonoBehaviour
    {
        [SerializeField] private DecreasingAmountText amount;
        [SerializeField] private Text outOfPower;
        private PlayerProfileService profile;

        internal bool TryGetElectricityBounds(Camera camera, out Rect bounds)
        {
            bounds = default;
            return amount != null && amount.TryGetComponent<PerspectiveUiWarp>(out var warp) &&
                warp.TryGetScreenBounds(camera, out bounds);
        }

        private void OnEnable()
        {
            profile = PlayerProfileService.Instance;
            if (profile != null) profile.Changed += Refresh;
            Refresh();
        }
        private void Refresh()
        {
            int value = profile != null && profile.IsLoaded ? profile.Electricity : 0;
            amount.SetValue(value);
            outOfPower.gameObject.SetActive(profile != null && profile.IsLoaded && value == 0);
        }
        private void OnDisable() { if (profile != null) profile.Changed -= Refresh; profile = null; }
    }
}

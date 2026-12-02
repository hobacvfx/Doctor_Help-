using UnityEngine;

namespace DoctorHelp
{
    // Fractional holding time survives release/reselection, so short taps cannot evade the cost.
    [DefaultExecutionOrder(-90), DisallowMultipleComponent]
    public sealed class XrayPower : MonoBehaviour
    {
        [SerializeField] private ExaminationToolSelection selection;
        [SerializeField] private XrayPowerNotice notice;
        private PlayerProfileService profile;
        private double heldSeconds;
        private bool paused, unfocused;
        public bool CanUse => ResolveProfile() != null && profile.IsLoaded && profile.Electricity > 0;
        private PlayerProfileService ResolveProfile() => profile != null ? profile : profile = PlayerProfileService.Instance;
        private void OnEnable() { ResolveProfile(); }
        private void Update() => Advance(Time.unscaledDeltaTime);
        internal void Advance(float seconds)
        {
            if (paused || unfocused || selection == null || !selection.IsUsingXray || !CanUse) return;
            heldSeconds += Mathf.Max(0, seconds);
            int spent = (int)System.Math.Min(profile.Electricity, System.Math.Floor(heldSeconds + .000001));
            if (spent <= 0 || !profile.TryUseElectricity(spent)) return;
            heldSeconds = System.Math.Max(0, heldSeconds - spent);
            if (profile.Electricity == 0)
            {
                heldSeconds = 0;
                selection.ClearSelection();
                notice.Show();
            }
        }
        public void ShowUnavailable() { if (!CanUse) notice.Show(); }
        private void OnApplicationPause(bool value) { paused = value; }
        private void OnApplicationFocus(bool value) { unfocused = !value; }
        private void OnDisable() { heldSeconds = 0; profile = null; }
    }
}

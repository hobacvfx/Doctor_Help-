using UnityEngine;

namespace DoctorHelp
{
    // Fractional holding time survives release/reselection, so short taps cannot evade the cost.
    [DefaultExecutionOrder(-90), DisallowMultipleComponent]
    public sealed class XrayPower : MonoBehaviour
    {
        [SerializeField] private ExaminationToolSelection selection;
        [SerializeField] private XrayPowerNotice notice;
        [Tooltip("Electricity used per second of actual scanning (2026-12-02: 2, was 1).")]
        [SerializeField, Min(1)] private int electricityPerSecond = 2;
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
            int spent = ElectricityDue(heldSeconds, electricityPerSecond, profile.Electricity);
            if (spent <= 0 || !profile.TryUseElectricity(spent)) return;
            heldSeconds = SecondsLeftAfter(heldSeconds, spent, electricityPerSecond);
            if (profile.Electricity == 0)
            {
                heldSeconds = 0;
                selection.ClearSelection();
                notice.Show();
            }
        }
        // Whole electricity owed for the scanning time held so far, capped by what is left (pure).
        public static int ElectricityDue(double heldSeconds, int perSecond, int available) =>
            (int)System.Math.Min(available, System.Math.Floor(heldSeconds * Mathf.Max(1, perSecond) + .000001));

        // The fraction of a unit not yet paid carries over to the next hold.
        public static double SecondsLeftAfter(double heldSeconds, int spent, int perSecond) =>
            System.Math.Max(0, heldSeconds - (double)spent / Mathf.Max(1, perSecond));

        public void ShowUnavailable() { if (!CanUse) notice.Show(); }
        private void OnApplicationPause(bool value) { paused = value; }
        private void OnApplicationFocus(bool value) { unfocused = !value; }
        private void OnDisable() { heldSeconds = 0; profile = null; }
    }
}

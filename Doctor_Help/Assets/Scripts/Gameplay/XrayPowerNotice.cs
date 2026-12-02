using UnityEngine;

namespace DoctorHelp
{
    [DisallowMultipleComponent]
    public sealed class XrayPowerNotice : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField, Min(.1f)] private float duration = 2f;
        [SerializeField, Min(.01f)] private float fadeSeconds = .5f;
        private float elapsed;
        private bool showing;

        private void Awake() { group.alpha = 0; group.blocksRaycasts = group.interactable = false; }
        public void Show() { elapsed = 0; showing = true; group.alpha = 1; }
        private void Update() => Advance(Time.unscaledDeltaTime);
        internal void Advance(float seconds)
        {
            if (!showing) return;
            elapsed += Mathf.Max(0, seconds);
            float fade = Mathf.Min(fadeSeconds, duration);
            group.alpha = 1 - Mathf.Clamp01((elapsed - (duration - fade)) / fade);
            if (elapsed >= duration) showing = false;
        }
        private void OnDisable() { showing = false; if (group != null) group.alpha = 0; }
    }
}

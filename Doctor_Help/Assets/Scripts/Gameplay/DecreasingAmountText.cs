using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    [DisallowMultipleComponent, RequireComponent(typeof(Text))]
    public sealed class DecreasingAmountText : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField, Min(.01f)] private float countSeconds = .35f;
        [SerializeField, Min(.01f)] private float restoreSeconds = .25f;
        [SerializeField, Range(1f, 2f)] private float enlargedScale = 1.3f;
        [SerializeField] private Color decreaseColor = new Color(1f, .16f, .1f, 1f);
        private Vector3 normalScale;
        private Color normalColor;
        private bool prepared, initialized, animating;
        private int target;
        private float shown, from, elapsed;

        private void Prepare()
        {
            if (prepared) return;
            if (label == null) label = GetComponent<Text>();
            normalScale = label.rectTransform.localScale;
            normalColor = label.color;
            prepared = true;
        }

        public void SetValue(int value)
        {
            Prepare();
            value = Mathf.Max(0, value);
            if (initialized && value == target) return;
            bool decreasing = initialized && value < target && isActiveAndEnabled;
            target = value;
            initialized = true;
            if (decreasing)
            {
                from = shown;
                elapsed = 0;
                animating = true;
                Present(shown, enlargedScale, decreaseColor);
            }
            else
            {
                animating = false;
                shown = value;
                Present(shown, 1, normalColor);
            }
        }

        private void Update() => Advance(Time.unscaledDeltaTime);

        internal void Advance(float seconds)
        {
            if (!animating) return;
            elapsed += Mathf.Max(0, seconds);
            if (elapsed < countSeconds)
            {
                shown = Mathf.Lerp(from, target, Mathf.SmoothStep(0, 1, elapsed / countSeconds));
                Present(shown, enlargedScale, decreaseColor);
                return;
            }
            shown = target;
            float t = Mathf.Clamp01((elapsed - countSeconds) / restoreSeconds);
            Present(shown, Mathf.Lerp(enlargedScale, 1, t), Color.Lerp(decreaseColor, normalColor, t));
            if (t >= 1) animating = false;
        }

        private void Present(float value, float scale, Color color)
        {
            label.text = Mathf.RoundToInt(value).ToString();
            label.rectTransform.localScale = normalScale * scale;
            label.color = color;
            label.SetVerticesDirty();
        }

        private void OnDisable()
        {
            if (!prepared) return;
            animating = false;
            shown = target;
            Present(shown, 1, normalColor);
        }
    }
}

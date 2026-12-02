using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // Inspector-authored icon + "+1" template under the shop, outside its ScrollRect clipping area.
    public sealed class DinnerPurchaseFeedback : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private CanvasGroup group;
        [SerializeField, Min(0)] private float riseSeconds = 1f, fadeSeconds = .5f;
        [SerializeField] private float riseDistance = 70f;
        private Vector2 start;
        private float elapsed;
        private bool playing;

        internal void Play(Sprite sprite, Vector2 screenFrom, Camera camera)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rect.parent, screenFrom, camera, out start);
            rect.anchoredPosition = start;
            elapsed = 0f;
            playing = true;
            icon.sprite = sprite;
            icon.preserveAspect = true;
            group.alpha = 1f;
            group.interactable = group.blocksRaycasts = false;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float t = riseSeconds > 0f ? Mathf.Clamp01(elapsed / riseSeconds) : 1f;
            ((RectTransform)transform).anchoredPosition = start + Vector2.up * (riseDistance * (1f - (1f - t) * (1f - t)));
            group.alpha = elapsed <= riseSeconds ? 1f : fadeSeconds > 0f ? 1f - Mathf.Clamp01((elapsed - riseSeconds) / fadeSeconds) : 0f;
            if (elapsed >= riseSeconds + fadeSeconds) Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (!playing) return;
            playing = false;
            Destroy(gameObject); // Closing the shop cancels its transient feedback.
        }
    }
}

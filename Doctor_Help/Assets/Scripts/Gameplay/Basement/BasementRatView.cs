using UnityEngine;

namespace DoctorHelp
{
    // Visual of one simulated rat seen from above, head up. The normal rat plays the prefab's 10-frame run flipbook
    // (Animator, loops); other Rat_Director kinds swap in their own frames, played here. A slowed rat runs its
    // flipbook slower and takes a frosty tint.
    [DisallowMultipleComponent]
    public sealed class BasementRatView : MonoBehaviour
    {
        [Tooltip("Rotation (degrees) added so the head points along the running direction; the art faces up.")]
        [SerializeField] private float headingOffset = -90f;
        [SerializeField] private Color slowTint = new Color(.72f, .88f, 1f, 1f);

        private SpriteRenderer sprite;
        private Animator animator;
        private Color normalColor = Color.white;
        private float shownSpeed = -1f;
        private Sprite[] frames;
        private float framesPerSecond;
        private float phase;
        private bool limp;

        internal int RatId { get; set; }

        private void Awake()
        {
            sprite = GetComponent<SpriteRenderer>();
            animator = GetComponent<Animator>();
            if (sprite != null) normalColor = sprite.color;
        }

        // Frames of a Rat_Director kind; none keeps the prefab's Animator (the normal rat).
        internal void SetKind(RatDirector.RatKindStats stats)
        {
            if (stats == null || stats.frames == null || stats.frames.Length == 0 || sprite == null) return;
            frames = stats.frames;
            framesPerSecond = stats.framesPerSecond;
            phase = Random.value * frames.Length; // Rats of one wave do not run in step.
            if (animator != null) animator.enabled = false;
            ShowFrame();
        }

        // speed: the simulated slow multiplier (1 = unslowed).
        internal void ShowSpeed(float speed)
        {
            if (Mathf.Approximately(speed, shownSpeed)) return;
            shownSpeed = speed;
            if (animator != null && !limp) animator.speed = speed;
            if (sprite != null) sprite.color = speed < .999f ? slowTint : normalColor;
        }

        // Killed by a fall: the legs stop.
        internal void Limp()
        {
            limp = true;
            if (animator != null) animator.speed = 0f;
        }

        private void Update()
        {
            if (frames == null || limp) return;
            phase += Time.deltaTime * framesPerSecond * Mathf.Max(0f, shownSpeed < 0f ? 1f : shownSpeed);
            if (phase >= frames.Length) phase %= frames.Length;
            ShowFrame();
        }

        private void ShowFrame()
        {
            var frame = frames[Mathf.Clamp((int)phase, 0, frames.Length - 1)];
            if (frame != null && sprite.sprite != frame) sprite.sprite = frame;
        }

        internal void Place(Vector3 position, Vector2 heading)
        {
            transform.position = position;
            if (heading.sqrMagnitude > 1e-8f)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg + headingOffset);
        }
    }
}

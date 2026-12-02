using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DoctorHelp
{
    // Star rating drawn inside an NPC chat bubble after the "Rating" label (Resources/UI/NpcReviewStars.prefab).
    // Uses the newspaper's VFX_Star sheet and timing (spin, then loop range), partial stars like the report.
    [DisallowMultipleComponent]
    public sealed class NpcReviewStars : MonoBehaviour
    {
        [Tooltip("VFX_Star: texture sheet, frame curve and lifetime are read from it, as in the newspaper rows.")]
        [SerializeField] private ParticleSystem starEffect;
        [SerializeField] private SpriteRenderer[] stars = new SpriteRenderer[0];
        [Tooltip("Star height compared with the text line height.")]
        [SerializeField, Min(.1f)] private float heightInLines = .95f;
        [Tooltip("Distance between star centres, in star heights.")]
        [SerializeField, Min(.5f)] private float spacing = 1.05f;
        [Tooltip("Gap after the label, in star heights.")]
        [SerializeField, Min(0)] private float gap = .35f;

        private Texture2D atlas;
        private int frameCount = 1, rows = 1;
        private float cycles = 1, duration, elapsed;
        private ParticleSystem.MinMaxCurve frames;
        private Vector2 loopRange;
        private float rating;
        private readonly Dictionary<(int frame, int fill), Sprite> sprites = new Dictionary<(int, int), Sprite>();

        public float Rating => rating;
        public int VisibleStars { get { int n = 0; foreach (var s in stars) if (s != null && s.gameObject.activeSelf) n++; return n; } }

        // Places the stars after the last visible character of text (the label) and starts the spin.
        public void Show(TMP_Text text, float value)
        {
            if (!Prepare() || text == null) return;
            rating = Mathf.Clamp(value, 0f, stars.Length);
            gameObject.SetActive(true);
            text.ForceMeshUpdate();
            var info = text.textInfo;
            if (info.characterCount == 0) { Hide(); return; }
            var last = info.characterInfo[info.characterCount - 1];
            var line = info.lineInfo[last.lineNumber];
            float height = (line.ascender - line.descender) * heightInLines;
            float centreY = (line.ascender + line.descender) * .5f;
            float x = Mathf.Max(last.topRight.x, last.xAdvance) + gap * height;
            var textRenderer = text.GetComponent<Renderer>();
            transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; transform.localScale = Vector3.one;
            for (int i = 0; i < stars.Length; i++)
            {
                var star = stars[i];
                if (star == null) continue;
                star.transform.localPosition = new Vector3(x + i * height * spacing, centreY, -.001f);
                star.transform.localScale = Vector3.one * height;
                if (textRenderer != null) { star.sortingLayerID = textRenderer.sortingLayerID; star.sortingOrder = textRenderer.sortingOrder; }
                star.gameObject.SetActive(rating - i > 0f);
            }
            elapsed = 0f;
            ShowFrame(0);
        }

        public void Hide() => gameObject.SetActive(false);

        private void LateUpdate()
        {
            if (duration <= 0f) return;
            float progress = elapsed / duration;
            if (progress >= 1f)
            {
                float loop = loopRange.y - loopRange.x;
                if (loop <= 0f) { ShowFrame(0); return; }
                progress = loopRange.x + Mathf.Repeat(progress - 1f, loop);
                elapsed = progress * duration;
            }
            ShowFrame(Mathf.FloorToInt(Mathf.Repeat(frames.Evaluate(progress) * cycles, 1f) * frameCount));
            elapsed += Time.deltaTime;
        }

        private void ShowFrame(int frame)
        {
            for (int i = 0; i < stars.Length; i++)
                if (stars[i] != null && stars[i].gameObject.activeSelf)
                    stars[i].sprite = Frame(frame, Mathf.Clamp01(rating - i));
        }

        // Left-anchored sprite of one sheet frame, cropped to `fill` of its width (partial star).
        private Sprite Frame(int frame, float fill)
        {
            int fillKey = Mathf.Clamp(Mathf.RoundToInt(fill * 20f), 1, 20);
            if (sprites.TryGetValue((frame, fillKey), out var sprite) && sprite != null) return sprite;
            float w = atlas.width / (float)frameCount, h = atlas.height / (float)rows;
            var rect = new Rect(frame * w, atlas.height - h, w * fillKey / 20f, h);
            sprite = Sprite.Create(atlas, rect, new Vector2(0f, .5f), h, 0, SpriteMeshType.FullRect);
            sprite.name = $"Review Star {frame} {fillKey}";
            sprites[(frame, fillKey)] = sprite;
            return sprite;
        }

        private bool Prepare()
        {
            if (atlas != null) return true;
            if (starEffect == null) return false;
            var renderer = starEffect.GetComponent<ParticleSystemRenderer>();
            atlas = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.GetTexture("_BaseMap") as Texture2D : null;
            if (atlas == null) return false;
            var sheet = starEffect.textureSheetAnimation;
            frameCount = Mathf.Max(1, sheet.numTilesX); rows = Mathf.Max(1, sheet.numTilesY);
            cycles = sheet.cycleCount; frames = sheet.frameOverTime;
            var main = starEffect.main;
            duration = main.startLifetime.constantMax;
            loopRange = main.ringBufferMode == ParticleSystemRingBufferMode.LoopUntilReplaced ? main.ringBufferLoopRange : Vector2.zero;
            return true;
        }

        private void OnDestroy()
        {
            foreach (var sprite in sprites.Values) if (sprite != null) Destroy(sprite);
            sprites.Clear();
        }
    }
}

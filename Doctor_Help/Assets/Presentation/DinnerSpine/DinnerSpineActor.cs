using System;
using System.Linq;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace DoctorHelp.DinnerSpinePresentation
{
    // Presentation only. Never consumes food, changes stats, saves, or advances the day.
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class DinnerSpineActor : MonoBehaviour
    {
        [SerializeField] private SkeletonAnimation spine;
        [SerializeField] private Transform baseVisualRoot;
        [SerializeField] private bool receptionist;
        [SerializeField] private Vector2 authoredMouth = new Vector2(-.27f, 2.15f);
        [SerializeField, Min(1)] private int chewCycles = 3;
        [Header("Subtle lower-jaw stretch, driven by Spine jaw_motion")]
        [SerializeField] private Sprite jawSourceSprite, upperHeadSlice, lowerJawSlice;
        private SpriteRenderer originalHead;
        private GameObject jawParts;
        private Transform lowerJaw;
        private bool originalHeadVisible;
        private Sprite familyHead, familyUpper, familyLower;
        [SerializeField] private RuntimeAnimatorController dinnerIdleController;
        private Transform activeAll;
        private bool[] mouthVisibility = Array.Empty<bool>();
        private SpriteRenderer[] originalMouth = Array.Empty<SpriteRenderer>();
        private GameObject replacement;
        private TrackEntry action;
        private bool ready, chewingOnly;
        private int cycles;
        public bool IsEating => action != null;
        public SkeletonAnimation SpineAnimation => spine;
        public event Action BiteReached;
        public event Action EatingFinished;

        private void OnEnable()
        {
            PrepareStationary(gameObject);
            if (spine == null) spine = GetComponentInChildren<SkeletonAnimation>(true);
            if (replacement == null)
            { var saved = transform.Find("Dinner Equipped Appearance"); if (saved != null) replacement = saved.gameObject; }
            BindMouth(replacement != null ? replacement.transform : baseVisualRoot != null ? baseVisualRoot : transform);
            if (spine == null) return;
            spine.Initialize(false);
            ready = spine.Skeleton != null && spine.Skeleton.Data.FindAnimation("Eat") != null;
            if (!ready) return;
            spine.AnimationState.Event += OnSpineEvent;
            PlayIdle();
        }

        // Use only after the gameplay transaction has succeeded. BiteReached is a visual/sound hook.
        public bool TryPlayEat()
        {
            if (!ready || !isActiveAndEnabled || IsEating ||
                GetComponent<DoctorHelp.FamilySkinVisual>()?.ShownSkin == DoctorHelp.FamilySkin.Ghost) return false;
            chewingOnly = false; cycles = 0;
            StartClip("Eat", false);
            return true;
        }

        public void PlayChewLoop()
        {
            if (!ready || GetComponent<DoctorHelp.FamilySkinVisual>()?.ShownSkin == DoctorHelp.FamilySkin.Ghost) return;
            chewingOnly = true; cycles = 0;
            StartClip("Chew", true);
        }

        public void PlayIdle()
        {
            if (!ready) return;
            ReleaseAction(); chewingOnly = false; cycles = 0;
            spine.AnimationState.ClearTracks();
            spine.Skeleton.SetupPose();
            spine.AnimationState.SetAnimation(0, "Idle", true).MixDuration = 0f;
            spine.Update(0f);
            RefreshJawPose();
        }

        private void StartClip(string name, bool loop)
        {
            ReleaseAction();
            action = spine.AnimationState.SetAnimation(0, name, loop);
            action.MixDuration = 0f;
            action.Complete += OnComplete;
            spine.Update(0f);
            RefreshJawPose();
        }

        private void OnComplete(TrackEntry entry)
        {
            if (entry != action) return;
            if (entry.Animation.Name == "Eat") { StartClip("Chew", true); return; }
            if (entry.Animation.Name != "Chew" || chewingOnly || ++cycles < chewCycles) return;
            PlayIdle(); EatingFinished?.Invoke();
        }
        private void OnSpineEvent(TrackEntry entry, Spine.Event value)
        {
            if (entry == action && value.Data.Name == "bite") BiteReached?.Invoke();
        }
        private void ReleaseAction()
        {
            if (action != null) action.Complete -= OnComplete;
            action = null;
        }

        // Keep exactly TWO variants while allowing the wife to use the player's equipped Lv0-Lv5 visual.
        // Pass the in-world receptionist visual, NOT the shop card. No profile API is called here.
        public bool BindReceptionistAppearance(GameObject equippedVisualPrefab)
        {
            if (!receptionist || equippedVisualPrefab == null || equippedVisualPrefab == gameObject ||
                equippedVisualPrefab.GetComponent<DinnerSpineActor>() != null) return false;
            PlayIdle();
            if (spine != null) spine.transform.SetParent(transform, true);
            if (replacement != null) { replacement.SetActive(false); if (Application.isPlaying) Destroy(replacement); else DestroyImmediate(replacement); }
            var container = new GameObject("Dinner Equipped Appearance");
            container.transform.SetParent(transform, false); container.SetActive(false);
            var visual = Instantiate(equippedVisualPrefab, container.transform, false);
            visual.name = "Visual";
            // This is a rendering copy: suppress source gameplay before activation.
            foreach (var script in visual.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            PrepareStationary(visual);
            foreach (var animator in visual.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                if (t.name == "ChatBox" || t.name.Contains("Speaking Lip")) t.gameObject.SetActive(false);
            replacement = container; replacement.SetActive(true);
            BindMouth(visual.transform);
            if (baseVisualRoot != null) baseVisualRoot.gameObject.SetActive(false);
            ConfigureIdleAnimator();
            RefreshJawPose();
            GetComponent<DoctorHelp.FamilySkinVisual>()?.BindAppearance(visual);
            return true;
        }

        private void BindMouth(Transform visual)
        {
            activeAll = visual.name == "All" ? visual : visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "All");
            if (activeAll == null) activeAll = visual;
            if (spine != null)
            {
                spine.transform.SetParent(activeAll, false);
                spine.transform.localRotation = Quaternion.identity;
                spine.transform.localScale = Vector3.one;
            }
            ConfigureIdleAnimator();
            BuildJawSlices(visual);
            var anchor = visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t =>
                t.name == "Mouth" && t.GetComponent<SpriteRenderer>() == null &&
                t.GetComponentsInChildren<SpriteRenderer>(true).Length > 0);
            if (anchor == null) return;
            originalMouth = anchor.GetComponentsInChildren<SpriteRenderer>(true);
            mouthVisibility = originalMouth.Select(r => r.enabled).ToArray();
            var renderer = originalMouth.FirstOrDefault(r => r.sprite != null);
            if (renderer != null && spine != null)
            {
                Vector3 local = activeAll.InverseTransformPoint(renderer.transform.TransformPoint(renderer.localBounds.center));
                spine.transform.localPosition = new Vector3(local.x - authoredMouth.x,
                    local.y - authoredMouth.y, -1.25f);
            }
            ApplyVisibility();
        }
        private void BuildJawSlices(Transform visual)
        {
            ReleaseJawSlices();
            var source = familyHead != null ? familyHead : jawSourceSprite;
            var upper = familyHead != null ? familyUpper : upperHeadSlice;
            var lower = familyHead != null ? familyLower : lowerJawSlice;
            if (source == null || upper == null || lower == null) return;
            var head = visual.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r =>
                r.name == "Head" && r.sprite == source);
            if (head == null || head.drawMode == SpriteDrawMode.Tiled) return;
            originalHead = head; originalHeadVisible = head.enabled;
            jawParts = new GameObject("Dinner Jaw Split");
            jawParts.layer = head.gameObject.layer;
            jawParts.transform.SetParent(head.transform, false);
            Vector2 full = head.sprite.rect.size / head.sprite.pixelsPerUnit;
            Vector2 scale = head.drawMode == SpriteDrawMode.Sliced ? new Vector2(head.size.x / full.x, head.size.y / full.y) : Vector2.one;
            jawParts.transform.localScale = new Vector3(scale.x * (head.flipX ? -1 : 1), scale.y * (head.flipY ? -1 : 1), 1);
            AddJawRenderer("Upper Head", upper, Vector3.zero, head);
            float seam = (lower.rect.height - source.pivot.y) / source.pixelsPerUnit;
            lowerJaw = AddJawRenderer("Lower Jaw", lower, new Vector3(0, seam, 0), head).transform;
            head.enabled = originalHeadVisible;
        }
        public void SetFamilyHead(Sprite source, Sprite upper, Sprite lower)
        {
            familyHead = source; familyUpper = upper; familyLower = lower;
            if (activeAll == null) return;
            BuildJawSlices(activeAll);
            RefreshJawPose();
        }
        private SpriteRenderer AddJawRenderer(string name, Sprite sprite, Vector3 localPosition, SpriteRenderer source)
        {
            var part = new GameObject(name); part.layer = source.gameObject.layer;
            part.transform.SetParent(jawParts.transform, false); part.transform.localPosition = localPosition;
            var renderer = part.AddComponent<SpriteRenderer>(); renderer.sprite = sprite;
            renderer.sharedMaterial = source.sharedMaterial; renderer.color = source.color;
            renderer.sortingLayerID = source.sortingLayerID; renderer.sortingOrder = source.sortingOrder;
            renderer.maskInteraction = source.maskInteraction;
            var block = new MaterialPropertyBlock(); source.GetPropertyBlock(block); renderer.SetPropertyBlock(block);
            return renderer;
        }
        private void ReleaseJawSlices()
        {
            if (originalHead != null) originalHead.enabled = originalHeadVisible;
            if (jawParts != null)
            {
                jawParts.SetActive(false);
                if (Application.isPlaying) Destroy(jawParts); else DestroyImmediate(jawParts);
            }
            jawParts = null; lowerJaw = null; originalHead = null;
        }
        private void LateUpdate() => RefreshJawPose();
        // Also usable by authoring previews after manually stepping Spine.
        public void RefreshJawPose()
        {
            ApplyVisibility();
            if (lowerJaw == null || spine == null || spine.Skeleton == null) return;
            var driver = spine.Skeleton.FindBone("jaw_motion");
            float stretch = IsEating && driver != null ? Mathf.Clamp(driver.AppliedPose.ScaleY, .92f, 1.08f) : 1f;
            lowerJaw.localScale = new Vector3(1, stretch, 1);
            if (originalHead != null) originalHead.enabled = originalHeadVisible && !IsEating;
        }
        private void ApplyVisibility()
        {
            bool eating = IsEating;
            for (int i = 0; i < originalMouth.Length; i++)
                if (originalMouth[i] != null) originalMouth[i].enabled = !eating && i < mouthVisibility.Length && mouthVisibility[i];
            if (spine != null)
            {
                var mesh = spine.GetComponent<MeshRenderer>();
                if (mesh != null) mesh.enabled = eating;
            }
            if (jawParts != null) jawParts.SetActive(eating);
            if (originalHead != null) originalHead.enabled = originalHeadVisible && !eating;
        }
        private void ConfigureIdleAnimator()
        {
            if (activeAll == null) return;
            foreach (var animator in GetComponentsInChildren<Animator>(true))
                animator.enabled = animator.transform == activeAll;
            var idle = activeAll.GetComponent<Animator>();
            if (idle == null) return;
            if (dinnerIdleController != null) idle.runtimeAnimatorController = dinnerIdleController;
            idle.enabled = true;
            if (Application.isPlaying && idle.gameObject.activeInHierarchy && idle.HasState(0, Animator.StringToHash("NPC_Idle")))
                idle.Play("NPC_Idle", 0, 0f);
        }
        private static void PrepareStationary(GameObject root)
        {
            foreach (var body in root.GetComponentsInChildren<Rigidbody2D>(true)) body.simulated = false;
            foreach (var collider in root.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
                // Dinner owns the All animator. The inherited Home driver would replace its controller in Start,
                // and retain a destroyed animator when the wife's equipped appearance is rebound.
                if (script.GetType().Name == "PlayerHomeMovement" || script.GetType().Name == "PlayerHomeCharacterAnimation")
                    script.enabled = false;
        }
        private void OnDisable()
        {
            ReleaseAction();
            if (ready && spine != null && spine.AnimationState != null) spine.AnimationState.Event -= OnSpineEvent;
            ready = false;
            for (int i = 0; i < originalMouth.Length; i++) if (originalMouth[i] != null && i < mouthVisibility.Length) originalMouth[i].enabled = mouthVisibility[i];
            if (spine != null && spine.GetComponent<MeshRenderer>() != null) spine.GetComponent<MeshRenderer>().enabled = false;
            ReleaseJawSlices();
        }
        [ContextMenu("Dinner Preview/Eat (Play Mode)")]
        private void PreviewEat() { if (Application.isPlaying) TryPlayEat(); }
        [ContextMenu("Dinner Preview/Chew Loop (Play Mode)")]
        private void PreviewChew() { if (Application.isPlaying) PlayChewLoop(); }
        [ContextMenu("Dinner Preview/Idle (Play Mode)")]
        private void PreviewIdle() { if (Application.isPlaying) PlayIdle(); }
    }
}

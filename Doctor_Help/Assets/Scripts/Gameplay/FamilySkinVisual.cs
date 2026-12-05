using System;
using System.Collections.Generic;
using UnityEngine;
using DoctorHelp.DinnerSpinePresentation;

namespace DoctorHelp
{
    public enum FamilySkin { Normal = 0, Starving = 1, Critical = 2, Ghost = 3, VeryHungry = 4 }

    // The same component is authored on the walking prefabs and inherited by the Dinner variants.
    // It changes presentation only; survival is evaluated exclusively by the End day transaction.
    [DefaultExecutionOrder(950), DisallowMultipleComponent]
    public sealed class FamilySkinVisual : MonoBehaviour
    {
        [SerializeField] private DinnerMember member;
        [SerializeField] private Transform livingRoot;
        [SerializeField] private SpriteRenderer head, neck;
        [SerializeField] private Sprite starvingHead, starvingUpperHead, starvingLowerJaw;
        [SerializeField] private Sprite veryHungryHead, veryHungryUpperHead, veryHungryLowerJaw;
        [SerializeField] private Transform[] outfits = Array.Empty<Transform>();
        [SerializeField, Range(.5f, 1f)] private float starvingBodyWidth = .84f;
        [SerializeField, Range(.5f, 1f)] private float veryHungryBodyWidth = .93f;
        [SerializeField] private Color criticalTint = new Color(.57f, .86f, .68f, 1f);
        [SerializeField] private GameObject ghost;
        private Sprite normalHead;
        private Vector3[] outfitScales;
        private readonly Dictionary<SpriteRenderer, Material> savedMaterials = new();
        private readonly List<Material> ownedMaterials = new();
        private PlayerProfileService profile;
        private PlayerHomeCharacterAnimation walkingAnimation;
        private DinnerSpineActor dinnerActor;
        private bool walkingWasEnabled;
        private bool started;
        private FamilySkin? applied;
        private float previousX;
        public DinnerMember Member => member;
        public FamilySkin ShownSkin => applied ?? FamilySkin.Normal;
        public Sprite StarvingHead => starvingHead;
        public Sprite VeryHungryHead => veryHungryHead;
        public GameObject GhostVisual => ghost;
        public bool DeferRefresh { get; set; }

        private void Awake() { Capture(); previousX = transform.position.x; }
        private void OnEnable()
        {
            profile = PlayerProfileService.Instance;
            if (profile != null) profile.Changed += Refresh;
            if (!Application.isPlaying || started) Refresh();
        }
        private void Start()
        {
            // Home's animation driver replaces examination materials in Start. Tint after that conversion.
            started = true; RestoreMaterials(); applied = null; Refresh();
        }
        private void Capture()
        {
            if (head != null) normalHead = head.sprite;
            outfitScales = new Vector3[outfits.Length];
            for (int i = 0; i < outfits.Length; i++) if (outfits[i] != null) outfitScales[i] = outfits[i].localScale;
            walkingAnimation = GetComponent<PlayerHomeCharacterAnimation>();
            dinnerActor = GetComponent<DinnerSpineActor>();
        }
        public void Refresh()
        {
            if (DeferRefresh) return;
            if (profile == null) profile = PlayerProfileService.Instance;
            Apply(profile != null ? profile.FamilyAppearance(member, dinnerActor != null) : FamilySkin.Normal);
        }
        // Rebind references to the wife's upgraded rendering copy. Never change its hair, outfit or profile.
        public void BindAppearance(GameObject visual)
        {
            RestoreMaterials();
            foreach (var nested in visual.GetComponentsInChildren<FamilySkinVisual>(true))
            {
                if (nested == this) continue;
                if (nested.ghost != null) nested.ghost.SetActive(false);
                livingRoot = nested.livingRoot; head = nested.head; neck = nested.neck;
                outfits = nested.outfits;
                break;
            }
            Capture(); applied = null; Refresh();
        }
        public void Apply(FamilySkin skin)
        {
            if (outfitScales == null) Capture();
            if (applied == skin) return;
            RestoreMaterials();
            if (applied == FamilySkin.Ghost && walkingAnimation != null) walkingAnimation.enabled = walkingWasEnabled;
            if (skin == FamilySkin.Ghost) dinnerActor?.PlayIdle();
            if (livingRoot != null) livingRoot.gameObject.SetActive(skin != FamilySkin.Ghost);
            if (ghost != null) ghost.SetActive(skin == FamilySkin.Ghost);
            if (skin == FamilySkin.Ghost && ghost != null)
                foreach (var animator in ghost.GetComponentsInChildren<Animator>(true)) animator.enabled = true;
            if (skin == FamilySkin.Ghost && walkingAnimation != null)
            { walkingWasEnabled = walkingAnimation.enabled; walkingAnimation.CancelRockThrow(); walkingAnimation.enabled = false; }
            var chosenHead = skin == FamilySkin.Starving ? starvingHead : skin == FamilySkin.VeryHungry ? veryHungryHead : null;
            if (head != null) head.sprite = chosenHead != null ? chosenHead : normalHead;
            for (int i = 0; i < outfits.Length; i++)
                if (outfits[i] != null) outfits[i].localScale = Vector3.Scale(outfitScales[i],
                    new Vector3(skin == FamilySkin.Starving ? starvingBodyWidth : skin == FamilySkin.VeryHungry ? veryHungryBodyWidth : 1f, 1f, 1f));
            var dinner = dinnerActor;
            if (dinner != null)
                dinner.SetFamilyHead(chosenHead,
                    skin == FamilySkin.VeryHungry ? veryHungryUpperHead : starvingUpperHead,
                    skin == FamilySkin.VeryHungry ? veryHungryLowerJaw : starvingLowerJaw);
            if (skin == FamilySkin.Critical)
            {
                Tint(head); Tint(neck);
                if (head != null) foreach (var part in head.GetComponentsInChildren<SpriteRenderer>(true))
                    if (part.name == "Upper Head" || part.name == "Lower Jaw") Tint(part);
            }
            applied = skin;
        }
        private void Tint(SpriteRenderer renderer)
        {
            if (renderer == null || renderer.sharedMaterial == null || savedMaterials.ContainsKey(renderer)) return;
            var source = renderer.sharedMaterial;
            savedMaterials.Add(renderer, source);
            var material = new Material(source) { name = source.name + " (Family Critical)" };
            if (material.HasProperty("_Color")) material.SetColor("_Color", criticalTint);
            renderer.sharedMaterial = material;
            ownedMaterials.Add(material);
        }
        private void RestoreMaterials()
        {
            foreach (var pair in savedMaterials) if (pair.Key != null) pair.Key.sharedMaterial = pair.Value;
            savedMaterials.Clear();
            foreach (var material in ownedMaterials)
                if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
            ownedMaterials.Clear();
        }
        private void LateUpdate()
        {
            // Covers instances enabled before the profile service finishes loading; no renderer scans per frame.
            Refresh();
            float dx = transform.position.x - previousX; previousX = transform.position.x;
            if (member == DinnerMember.Player && applied == FamilySkin.Ghost && ghost != null && Mathf.Abs(dx) > .001f)
            { var s = ghost.transform.localScale; s.x = Mathf.Abs(s.x) * (dx > 0 ? -1 : 1); ghost.transform.localScale = s; }
        }
        private void OnDisable()
        {
            if (profile != null) profile.Changed -= Refresh;
            RestoreMaterials();
            if (applied == FamilySkin.Ghost && walkingAnimation != null) walkingAnimation.enabled = walkingWasEnabled;
            applied = null;
        }
#if UNITY_EDITOR
        public void ConfigureVeryHungry(Sprite face, Sprite upper, Sprite lower)
        { veryHungryHead = face; veryHungryUpperHead = upper; veryHungryLowerJaw = lower; }
        public void Configure(DinnerMember who, Transform living, SpriteRenderer face, SpriteRenderer collar,
            Transform[] clothing, Sprite thin, Sprite upper, Sprite lower, GameObject spirit)
        {
            member = who; livingRoot = living; head = face; neck = collar; outfits = clothing;
            starvingHead = thin; starvingUpperHead = upper; starvingLowerJaw = lower; ghost = spirit;
            Capture(); applied = null;
        }
#endif
    }
}

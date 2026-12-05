using UnityEngine;

namespace DoctorHelp
{
    // Root pose belongs to the prefab author. Only this dedicated child is animated.
    public sealed class PatienceOfferMotion : MonoBehaviour
    {
        internal enum MotionPhase { Hidden, Appearing, Idle, Disappearing }
        [SerializeField] private RectTransform motion;
        [SerializeField] private CanvasGroup interaction;
        [SerializeField, Min(.01f)] private float appearSeconds = .3f, disappearSeconds = .3f;
        [SerializeField] private AnimationCurve appearX = new AnimationCurve(new Keyframe(0,0),new Keyframe(.25f,.7f),new Keyframe(.55f,1.15f),new Keyframe(.8f,.97f),new Keyframe(1,1));
        [SerializeField] private AnimationCurve appearY = new AnimationCurve(new Keyframe(0,0),new Keyframe(.25f,.45f),new Keyframe(.55f,1.25f),new Keyframe(.8f,.92f),new Keyframe(1,1));
        [SerializeField] private AnimationCurve appearLift = new AnimationCurve(new Keyframe(0,-8),new Keyframe(.55f,4),new Keyframe(.8f,-2),new Keyframe(1,0));
        [SerializeField] private AnimationCurve disappearX = new AnimationCurve(new Keyframe(0,1),new Keyframe(.25f,1.12f),new Keyframe(1,0));
        [SerializeField] private AnimationCurve disappearY = new AnimationCurve(new Keyframe(0,1),new Keyframe(.25f,.86f),new Keyframe(1,0));
        [SerializeField, Range(1f,1.2f)] private float idlePeak = 1.06f;
        [SerializeField, Min(.1f)] private float idlePulseSeconds = 2.4f, hopInterval = 2f, hopSeconds = .45f;
        [SerializeField, Min(0)] private float hopHeight = 6f;
        [SerializeField] private AnimationCurve hopX = new AnimationCurve(new Keyframe(0,1),new Keyframe(.16f,1.1f),new Keyframe(.48f,.94f),new Keyframe(.8f,1.1f),new Keyframe(1,1));
        [SerializeField] private AnimationCurve hopY = new AnimationCurve(new Keyframe(0,1),new Keyframe(.16f,.88f),new Keyframe(.48f,1.08f),new Keyframe(.8f,.9f),new Keyframe(1,1));
        [SerializeField] private AnimationCurve hopLift = new AnimationCurve(new Keyframe(0,0),new Keyframe(.16f,-.12f),new Keyframe(.48f,1),new Keyframe(.8f,0),new Keyframe(1,0));
        private Vector3 baseScale, hideScale;
        private Vector2 basePosition, hidePosition;
        private bool prepared, requested;
        private float elapsed;
        internal MotionPhase Phase { get; private set; }
        internal RectTransform AnimatedTransform => motion;
        private void Prepare()
        {
            if (prepared || motion == null) return;
            baseScale = motion.localScale; basePosition = motion.anchoredPosition; prepared = true;
        }
        private void Awake() => Prepare();
        internal void SetVisible(bool visible, bool immediate = false)
        {
            Prepare();
            if (visible == requested && !immediate) return;
            requested = visible;
            if (immediate)
            {
                Phase = visible ? MotionPhase.Idle : MotionPhase.Hidden;
                elapsed = 0; ResetPose();
                if (interaction != null) interaction.interactable = interaction.blocksRaycasts = visible;
                gameObject.SetActive(visible); return;
            }
            elapsed = 0;
            if (visible)
            {
                gameObject.SetActive(true); Phase = MotionPhase.Appearing;
                motion.localScale = Vector3.zero; motion.anchoredPosition = basePosition + Vector2.up * appearLift.Evaluate(0);
            }
            else
            {
                if (!gameObject.activeSelf) { Phase = MotionPhase.Hidden; return; }
                hideScale = motion.localScale; hidePosition = motion.anchoredPosition;
                Phase = MotionPhase.Disappearing;
            }
            if (interaction != null) interaction.interactable = interaction.blocksRaycasts = false;
        }
        private void Update() => Advance(Time.unscaledDeltaTime);
        internal void Advance(float delta)
        {
            Prepare(); if (!prepared) return;
            elapsed += Mathf.Max(0,delta);
            if (Phase == MotionPhase.Appearing)
            {
                float t = Mathf.Clamp01(elapsed / appearSeconds);
                Apply(appearX.Evaluate(t),appearY.Evaluate(t),appearLift.Evaluate(t));
                if (t >= 1) { Phase = MotionPhase.Idle; elapsed = 0; ResetPose(); if (interaction != null) interaction.interactable = interaction.blocksRaycasts = true; }
            }
            else if (Phase == MotionPhase.Idle)
            {
                float pulse = Mathf.Lerp(1,idlePeak,(1-Mathf.Cos(elapsed*Mathf.PI*2/idlePulseSeconds))*.5f);
                float cycle = elapsed % hopInterval;
                if (elapsed >= hopInterval && cycle < hopSeconds)
                { float t = cycle/hopSeconds; Apply(pulse*hopX.Evaluate(t),pulse*hopY.Evaluate(t),hopHeight*hopLift.Evaluate(t)); }
                else Apply(pulse,pulse,0);
            }
            else if (Phase == MotionPhase.Disappearing)
            {
                float t = Mathf.Clamp01(elapsed/disappearSeconds);
                motion.localScale = Vector3.Scale(hideScale,new Vector3(disappearX.Evaluate(t),disappearY.Evaluate(t),1));
                motion.anchoredPosition = Vector2.Lerp(hidePosition,basePosition+Vector2.down*8,t*t);
                if (t >= 1) { Phase = MotionPhase.Hidden; gameObject.SetActive(false); }
            }
        }
        private void Apply(float x,float y,float lift)
        {
            motion.localScale = Vector3.Scale(baseScale,new Vector3(Mathf.Max(0,x),Mathf.Max(0,y),1));
            motion.anchoredPosition = basePosition+Vector2.up*lift;
        }
        private void ResetPose() { if (!prepared) return; motion.localScale = baseScale; motion.anchoredPosition = basePosition; }
        private void OnDisable()
        {
            Phase = MotionPhase.Hidden; requested = false; elapsed = 0; ResetPose();
            if (interaction != null) interaction.interactable = interaction.blocksRaycasts = false;
        }
    }
}

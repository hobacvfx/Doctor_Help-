using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    public sealed class PatientPatienceView : MonoBehaviour
    {
        [SerializeField] private RectTransform widget;
        [SerializeField] private CanvasGroup visibility;
        [SerializeField] private Image fill;
        [SerializeField] private Image moodIcon;
        [SerializeField] private Sprite happyFace, neutralFace, angryFace;
        [SerializeField] private Text amount;
        [SerializeField] private PatientSpawnPoint patients;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform endDayControl;
        [SerializeField] private float gap = 24f;
        [SerializeField] private bool followPatient = true;
        private PatientPatienceView sourceView;
        internal DiseaseReferencePopup CoveringPopup { get; set; }
        private bool Covered => CoveringPopup != null && CoveringPopup.IsOpen;
        // Popup views share the scene's ad owner and consultation; closing the book cannot cancel its ad.
        internal void BindTo(PatientPatienceView source)
        {
            if (source == null || source == this) throw new ArgumentException("Popup patience needs a separate scene view.");
            sourceView = source;
            patients = source.patients; worldCamera = source.worldCamera; endDayControl = source.endDayControl;
            adInputBlocker = source.adInputBlocker;
        }
        [SerializeField] private Color happyColor = new Color(.38f, .59f, .43f);
        [SerializeField] private Color neutralColor = new Color(.85f, .65f, .27f);
        [SerializeField] private Color angryColor = new Color(.78f, .29f, .23f);

        [Header("Rewarded patience")]
        [SerializeField] private GameObject adOffer;
        [SerializeField] private PatienceOfferMotion adMotion;
        [SerializeField] private Button adButton;
        [SerializeField] private Text adCountdown;
        [SerializeField] private GameObject adInputBlocker;
        [SerializeField, Min(0)] private float topClearance = 92f;
        [SerializeField, Min(0)] private float offerTopExtent = 104f;
        private PatienceAdOffer offer = new PatienceAdOffer();
        private OfficeRewardedAdPause adPause;
        private CancellationTokenSource adLifetime;
        private bool adBusy;
        private int shownOfferSecond = -1;
        private IFortuneWheelAd adService;
        private IFortuneWheelAd Advertisement => sourceView != null ? sourceView.Advertisement :
            AdOverride ?? (adService ??= FindFirstObjectByType<FortuneWheelRewardedAd>());
        private string shownConsultation;
        internal IFortuneWheelAd AdOverride { get; set; }
        private Canvas canvas;
        private RectTransform parentRect;
        private PatientExaminationProfile shownPatient;
        private Vector3 headOffset;
        private int shownAmount = -1;
        [Header("Patience state shake")]
        [SerializeField] private RectTransform barMotion;
        [SerializeField, Min(.01f)] private float shakeSeconds = 1f;
        [SerializeField, Min(0)] private float shakeDistance = 4f, shakeDegrees = 2f;
        [SerializeField, Min(1)] private float shakeFrequency = 14f;
        private int shownMood = -1;
        private float shakeElapsed = -1;
        private Vector2 barPosition;
        private Quaternion barRotation;
        private readonly Vector3[] offerCorners = new Vector3[4];
        internal static int MoodForSeconds(float seconds) => seconds > 30 ? 0 : seconds >= 15 ? 1 : 2;

        private void Awake()
        {
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            parentRect = (RectTransform)widget.parent;
            visibility.alpha = 0;
            if (barMotion != null) { barPosition = barMotion.anchoredPosition; barRotation = barMotion.localRotation; }
        }

        private void OnEnable()
        {
            adLifetime = new CancellationTokenSource();
            if (adButton != null) adButton.onClick.AddListener(WatchAdvertisement);
        }
        private void OnDisable()
        {
            if (adButton != null) adButton.onClick.RemoveListener(WatchAdvertisement);
            adLifetime?.Cancel(); adLifetime?.Dispose(); adLifetime = null;
            adPause?.Dispose(); adPause = null;
            if (sourceView == null && adInputBlocker != null) adInputBlocker.SetActive(false);
            adBusy = false;
            SetOfferVisible(false,true);
            visibility.alpha = 0;
            ResetShake();
        }
        private void LateUpdate()
        {
            var patient = patients != null ? patients.CurrentPatient : null;
            if (patient == null || !patient.HasArrived || patients.IsDeparting)
            {
                visibility.alpha = 0;
                shownPatient = null;
                SetOfferVisible(false,true);
                return;
            }

            if (shownPatient != patient || shownConsultation != patient.ConsultationId)
            {
                shownPatient = patient;
                shownConsultation = patient.ConsultationId;
                offer = patient.PatienceOffer;
                shownAmount = -1;
                shownMood = -1;
                ResetShake();
                if (followPatient)
                {
                    // Sample the patient's idle silhouette once, before the dialogue opens.
                    var heart = patient.Heart.position;
                    float top = heart.y;
                    foreach (var sprite in patient.GetComponentsInChildren<SpriteRenderer>())
                        if (sprite.enabled && sprite.sprite != null) top = Mathf.Max(top, sprite.bounds.max.y);
                    headOffset = patient.transform.InverseTransformPoint(new Vector3(heart.x, top, heart.z));
                }
            }
            if (followPatient && !FitAbovePatient(patient)) { visibility.alpha = 0; return; }
            visibility.alpha = Covered ? 0 : 1;
            float patience = patient.Patience;
            fill.fillAmount = Mathf.Clamp01(patience / 100f);
            // Mood follows real seconds, independent of furniture bonuses and review-star percentages.
            float secondsLeft = patient.PatienceSecondsLeft;
            int mood = MoodForSeconds(secondsLeft);
            if (shownMood != mood)
            {
                if (shownMood >= 0) shakeElapsed = 0;
                shownMood = mood;
                (fill.color,moodIcon.sprite) = mood switch
                {
                    0 => (happyColor,happyFace),
                    1 => (neutralColor,neutralFace),
                    _ => (angryColor,angryFace)
                };
            }
            int rounded = secondsLeft > 0f ? Mathf.CeilToInt(secondsLeft) : 0;
            if (shownAmount != rounded)
            {
                shownAmount = rounded;
                amount.text = rounded + "s";
            }
            RefreshOffer(patient);
            AdvanceShake(Time.unscaledDeltaTime);
        }

        private bool FitAbovePatient(PatientExaminationProfile patient)
        {
            var screen = worldCamera.WorldToScreenPoint(patient.transform.TransformPoint(headOffset));
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (screen.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect,screen,uiCamera,out var point)) return false;
            float reservedTop = offerTopExtent;
            if (adOffer != null && adOffer.transform is RectTransform offerRect)
            {
                offerRect.GetWorldCorners(offerCorners);
                foreach (var corner in offerCorners) reservedTop = Mathf.Max(reservedTop,widget.InverseTransformPoint(corner).y);
            }
            float available = parentRect.rect.yMax-topClearance-point.y;
            float scale = Mathf.Clamp(available/Mathf.Max(1,gap+reservedTop),.65f,1f);
            widget.localScale = Vector3.one*scale;
            var controlLeft = endDayControl.TransformPoint(new Vector3(endDayControl.rect.xMin,0));
            float maxX = parentRect.InverseTransformPoint(controlLeft).x-widget.rect.xMax*scale-8f;
            float minX = parentRect.rect.xMin-widget.rect.xMin*scale+12f;
            widget.localPosition = new Vector3(Mathf.Max(minX,Mathf.Min(point.x,maxX)),
                Mathf.Min(point.y+gap*scale,parentRect.rect.yMax-topClearance-reservedTop*scale));
            return true;
        }

        private void SetOfferVisible(bool visible,bool immediate = false)
        {
            if (adMotion != null) adMotion.SetVisible(visible,immediate);
            else if (adOffer != null) adOffer.SetActive(visible);
        }
        private void AdvanceShake(float delta)
        {
            if (barMotion == null || shakeElapsed < 0) return;
            shakeElapsed += delta;
            if (shakeElapsed >= shakeSeconds) { ResetShake(); return; }
            float strength = 1-shakeElapsed/shakeSeconds;
            float phase = shakeElapsed*shakeFrequency*Mathf.PI*2;
            barMotion.anchoredPosition = barPosition + new Vector2(Mathf.Sin(phase),Mathf.Sin(phase*1.3f)*.5f)*shakeDistance*strength;
            barMotion.localRotation = barRotation*Quaternion.Euler(0,0,Mathf.Sin(phase*.8f)*shakeDegrees*strength);
        }
        private void ResetShake()
        {
            shakeElapsed = -1;
            if (barMotion == null) return;
            barMotion.anchoredPosition = barPosition; barMotion.localRotation = barRotation;
        }
        private void RefreshOffer(PatientExaminationProfile patient)
        {
            if (adOffer == null || adButton == null || adCountdown == null) return;
            bool visible = patient != null && patient.CanReceivePatienceReward && offer.Available &&
                patient.PatienceSecondsLeft <= PatienceAdOffer.WindowSeconds && !adBusy;
            SetOfferVisible(visible);
            int seconds = Mathf.CeilToInt(offer.Remaining);
            if (seconds != shownOfferSecond)
            {
                shownOfferSecond = seconds;
                adCountdown.text = PatienceAdOffer.Countdown(offer.Remaining);
            }
            adButton.interactable = visible && Advertisement != null && Advertisement.IsReady;
            visibility.interactable = visibility.blocksRaycasts = !adBusy && !Covered;
        }

        private async void WatchAdvertisement()
        {
            if (sourceView != null) { sourceView.WatchAdvertisement(); return; }
            var patient = patients != null ? patients.CurrentPatient : null;
            if (adBusy || patient == null || patients.CurrentPatient != patient || patients.IsDeparting ||
                !patient.CanReceivePatienceReward || patient.PatienceSecondsLeft > PatienceAdOffer.WindowSeconds) return;
            offer = patient.PatienceOffer;
            var advertisement = Advertisement;
            if (advertisement == null || !advertisement.IsReady || adLifetime == null || !offer.Begin()) return;
            var capturedOffer = offer;
            string consultation = patient.ConsultationId;
            bool earned = false;
            var pause = new OfficeRewardedAdPause();
            adPause = pause;
            adBusy = true;
            if (adInputBlocker != null) adInputBlocker.SetActive(true);
            RefreshOffer(patient);
            try
            {
                bool rewarded = await advertisement.ShowAsync(RewardedPlacement.PatientPatience, adLifetime.Token);
                // A delayed callback cannot reward a replacement patient, a finished decision, or a reused prefab.
                if (this != null && isActiveAndEnabled && rewarded && patients.CurrentPatient == patient &&
                    patient != null && patient.ConsultationId == consultation && !patients.IsDeparting)
                    earned = patient.TryAddRewardedPatience();
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { Debug.LogException(error); }
            finally
            {
                capturedOffer.Finish(earned);
                pause.Dispose();
                if (this != null && ReferenceEquals(adPause, pause))
                {
                    adPause = null;
                    adBusy = false;
                    if (adInputBlocker != null) adInputBlocker.SetActive(false);
                    if (isActiveAndEnabled) RefreshOffer(patients != null ? patients.CurrentPatient : null);
                }
            }
        }
    }
}

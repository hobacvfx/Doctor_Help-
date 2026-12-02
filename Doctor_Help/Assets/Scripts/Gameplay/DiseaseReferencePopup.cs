using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    public sealed class DiseaseReferencePopup : MonoBehaviour
    {
        [SerializeField] private AllSickness medicalData;
        [SerializeField] private SymptomReferenceArt referenceArt;
        [SerializeField] private DoctorBookClues clues;
        [SerializeField] private DiseaseReferenceRow rowPrefab;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private VerticalLayoutGroup listLayout;
        [SerializeField] private Button closeButton, outsideButton;
        [SerializeField] private Text countText, errorText;
        [Tooltip("CURRENT PATIENT card (fixed, outside the scrolling list).")]
        [SerializeField] private DoctorBookPatientCard patientCard;
        [Tooltip("Sepia NPC portraits (same catalogue as the newspaper).")]
        [SerializeField] private NewspaperPortraitCatalog portraits;
        [Tooltip("Rows that share the ALL SICKNESS viewport height; rows never get shorter than the minimum, the list scrolls instead.")]
        [SerializeField, Min(1)] private int visibleRows = 5;
        [SerializeField, Min(20)] private float minimumRowHeight = 84;
        [SerializeField] private string countFormat = "{0} conditions  •  Scroll to browse";
        [SerializeField] private string unavailableMessage = "The casebook is unavailable.";
        private readonly List<DiseaseReferenceRow> rows = new List<DiseaseReferenceRow>();
        private bool initialized;
        private Vector2 viewportSize;
        private float lastScrollPosition = 1;
        public bool IsOpen => gameObject.activeSelf;
        internal Button CloseButton => closeButton;
        internal RectTransform ReadingArea => scroll.viewport;
        internal RectTransform TutorialPatientSymptoms => IsOpen && patientCard != null && patientCard.gameObject.activeInHierarchy
            ? (RectTransform)patientCard.transform : null;

        internal RectTransform TutorialDisease(string id, bool reveal)
        {
            if (!IsOpen || !scroll.gameObject.activeInHierarchy) return null;
            for (int i = 0; i < rows.Count && i < medicalData.Sicknesses.Count; i++)
            {
                if (!rows[i].gameObject.activeInHierarchy || medicalData.Sicknesses[i].Id != id) continue;
                var row = (RectTransform)rows[i].transform;
                if (reveal)
                {
                    Canvas.ForceUpdateCanvases();
                    scroll.StopMovement();
                    float travel = scroll.content.rect.height - scroll.viewport.rect.height;
                    if (travel > 0)
                    {
                        float center = scroll.viewport.InverseTransformPoint(row.TransformPoint(row.rect.center)).y;
                        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                            (center - scroll.viewport.rect.center.y) / travel);
                        Canvas.ForceUpdateCanvases();
                    }
                }
                return row;
            }
            return null;
        }

        private void Awake() => Initialize();
        private void Initialize()
        {
            if (initialized) return;
            if (medicalData == null || medicalData.SymptomProfile == null || referenceArt == null || rowPrefab == null ||
                scroll == null || scroll.content == null || scroll.viewport == null || listLayout == null ||
                closeButton == null || closeButton.targetGraphic == null || outsideButton == null ||
                outsideButton.targetGraphic == null || countText == null || errorText == null)
                throw new InvalidOperationException("DiseaseReferencePopup requires complete scene/prefab references.");
            closeButton.onClick.AddListener(Close);
            outsideButton.onClick.AddListener(Close);
            if (rows.Count == 0) rows.AddRange(scroll.content.GetComponentsInChildren<DiseaseReferenceRow>(true));
            initialized = true;
        }

        public void Open()
        {
            if (gameObject.activeSelf) { PopupAnimation.Show(gameObject); Refresh(); }
            else PopupAnimation.Show(gameObject);
        }
        public void Close() => PopupAnimation.Hide(gameObject);
        private void OnEnable()
        {
            if (clues != null) { clues.Changed += RefreshPatient; clues.Acknowledge(); }
            Refresh();
            RefreshPatient();
        }
        // CURRENT PATIENT shows only symptoms whose flights have reached the book in this consultation.
        private void RefreshPatient()
        {
            if (patientCard == null) return;
            if (clues != null) clues.Sync();
            var patient = clues != null ? clues.CurrentPatient : null;
            if (patient == null || patient.Definition == null || medicalData == null || medicalData.SymptomProfile == null)
            {
                patientCard.Clear();
                return;
            }
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in clues.CollectedSymptoms)
            {
                var symptom = seen.Add(id) ? medicalData.SymptomProfile.Find(id) : null;
                if (symptom != null && !string.IsNullOrWhiteSpace(symptom.DisplayName)) names.Add(symptom.DisplayName);
            }
            patientCard.Show(portraits != null ? portraits.Find(patient.Definition.Id) : null, names);
        }
        private void OnDisable()
        {
            if (clues != null) clues.Changed -= RefreshPatient;
            if (scroll != null) { lastScrollPosition = scroll.verticalNormalizedPosition; scroll.StopMovement(); }
        }
        public void Refresh()
        {
            try
            {
                Initialize(); referenceArt.ValidateFor(medicalData.SymptomProfile);
                var seen = new HashSet<string>();
                for (int i = 0; i < medicalData.Sicknesses.Count; i++)
                {
                    var disease = medicalData.Sicknesses[i];
                    if (disease == null || string.IsNullOrWhiteSpace(disease.Id) || !seen.Add(disease.Id))
                        throw new InvalidOperationException("Casebook disease catalogue contains an empty or duplicate disease ID.");
                    if (i >= rows.Count) rows.Add(Instantiate(rowPrefab, scroll.content, false));
                    rows[i].gameObject.SetActive(true);
                    rows[i].Bind(disease, i + 1, medicalData.SymptomProfile, referenceArt, medicalData.PillProfile, clues);
                }
                for (int i = medicalData.Sicknesses.Count; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
                scroll.gameObject.SetActive(true); errorText.gameObject.SetActive(false);
                countText.text = string.Format(countFormat, medicalData.Sicknesses.Count);
                Canvas.ForceUpdateCanvases(); FitRows(); Canvas.ForceUpdateCanvases();
                scroll.StopMovement(); scroll.verticalNormalizedPosition = lastScrollPosition;
            }
            catch (Exception exception)
            {
                if (scroll != null) scroll.gameObject.SetActive(false);
                if (errorText != null) { errorText.text = unavailableMessage; errorText.gameObject.SetActive(true); }
                Debug.LogException(exception, this);
            }
        }

        private void LateUpdate()
        {
            if (scroll != null && scroll.viewport != null && scroll.viewport.rect.size != viewportSize) FitRows();
        }
        private void FitRows()
        {
            viewportSize = scroll.viewport.rect.size;
            float height = Mathf.Max(minimumRowHeight, (viewportSize.y - listLayout.padding.vertical - listLayout.spacing * (visibleRows - 1)) / Mathf.Max(1, visibleRows));
            foreach (var row in rows)
            {
                var element = row.GetComponent<LayoutElement>();
                element.minHeight = element.preferredHeight = height;
                element.flexibleHeight = 0;
            }
            LayoutRebuilder.MarkLayoutForRebuild(scroll.content);
        }
        private void OnDestroy()
        {
            if (!initialized) return;
            closeButton.onClick.RemoveListener(Close); outsideButton.onClick.RemoveListener(Close);
        }
    }
}

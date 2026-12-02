using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    // CURRENT PATIENT card of the Doctor Book: the examined NPC's sepia portrait and the symptoms collected in
    // this consultation. Layout, fonts and colours are authored in DoctorBookPopup.prefab; this only fills data,
    // keeps the details block beside the (aspect-fitted) portrait and sizes the symptom grid cells.
    [DisallowMultipleComponent]
    public sealed class DoctorBookPatientCard : MonoBehaviour
    {
        [SerializeField] private RectTransform portraitFrame;
        [SerializeField] private Image portrait;
        [Tooltip("Title + symptom list; its left edge follows the portrait frame.")]
        [SerializeField] private RectTransform details;
        [SerializeField, Min(0)] private float detailsGap = 10;
        [Tooltip("Holds padding/spacing for the bullets; the card places them itself (grid disabled at runtime).")]
        [SerializeField] private GridLayoutGroup symptomGrid;
        [Tooltip("Horizontal ScrollRect on the symptom area: two columns are visible, more columns slide left/right.")]
        [SerializeField] private ScrollRect symptomScroll;
        [SerializeField, Min(1)] private int visibleColumns = 2;
        [Tooltip("Bullets never get smaller than this to squeeze long names; their column widens and the panel slides.")]
        [SerializeField, Min(1)] private int readableFontSize = 18;
        [Tooltip("Inactive bullet template inside the grid; copies inherit its font, size and colour.")]
        [SerializeField] private Text symptomTemplate;
        [SerializeField, Min(1)] private int rowsPerColumn = 4;
        [Tooltip("Row height = font size x this (smaller = lines closer together).")]
        [SerializeField, Min(.8f)] private float rowHeightInFontSizes = 1f;
        [SerializeField] private string bulletFormat = "- {0}";
        private readonly List<Text> items = new List<Text>();
        private Vector2 fittedSize = new Vector2(-1, -1);
        private float fittedFrameRight = float.NaN;
        private int shown;

        internal int ShownCount => shown;
        internal IReadOnlyList<Text> Items => items;

        // names: collected symptom display names in collection order; null portrait hides the photo.
        public void Show(Sprite portraitSprite, IReadOnlyList<string> names)
        {
            if (portrait != null)
            {
                portrait.sprite = portraitSprite;
                portrait.enabled = portraitSprite != null;
                portrait.preserveAspect = true;
            }
            shown = 0;
            if (symptomGrid != null && symptomTemplate != null && names != null)
                foreach (string name in names)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (shown >= items.Count)
                    {
                        var copy = Instantiate(symptomTemplate, symptomTemplate.transform.parent, false);
                        copy.name = "Symptom " + (items.Count + 1);
                        items.Add(copy);
                    }
                    items[shown].text = string.Format(bulletFormat, name.Trim());
                    items[shown].gameObject.SetActive(true);
                    shown++;
                }
            for (int i = shown; i < items.Count; i++) items[i].gameObject.SetActive(false);
            if (symptomTemplate != null) symptomTemplate.gameObject.SetActive(false);
            fittedSize = new Vector2(-1, -1);
            Fit();
            if (symptomScroll != null) { symptomScroll.StopMovement(); symptomScroll.horizontalNormalizedPosition = 0; }
        }

        public void Clear() => Show(null, null);

        private void OnRectTransformDimensionsChange() => Fit();
        private void LateUpdate() => Fit();

        private void Fit()
        {
            if (portraitFrame != null && details != null)
            {
                // Portrait width follows its AspectRatioFitter; keep the details block just to its right.
                var card = (RectTransform)transform;
                float right = card.InverseTransformPoint(portraitFrame.TransformPoint(new Vector3(portraitFrame.rect.xMax, 0))).x - card.rect.xMin;
                if (!Mathf.Approximately(right, fittedFrameRight))
                {
                    fittedFrameRight = right;
                    details.anchorMin = new Vector2(0, details.anchorMin.y);
                    details.offsetMin = new Vector2(right + detailsGap, details.offsetMin.y);
                }
            }
            if (symptomGrid == null) return;
            var grid = (RectTransform)symptomGrid.transform;
            var size = grid.rect.size;
            if (size == fittedSize) return;
            fittedSize = size;
            LayOut(size);
        }

        // Bullets are placed here (the GridLayoutGroup only keeps the authored padding/spacing): columns of
        // rowsPerColumn, each 1/visibleColumns of the visible width; extra columns extend the scroll content to the
        // right. One font size for all (largest that fits every name in its column), rows as tall as the text.
        private void LayOut(Vector2 size)
        {
            if (symptomGrid.enabled) symptomGrid.enabled = false;
            var content = symptomScroll != null ? symptomScroll.content : (RectTransform)symptomGrid.transform;
            if (symptomTemplate == null) return;
            int max = symptomTemplate.resizeTextForBestFit ? symptomTemplate.resizeTextMaxSize : symptomTemplate.fontSize;
            int min = symptomTemplate.resizeTextForBestFit ? Mathf.Min(max, symptomTemplate.resizeTextMinSize) : max;
            var pad = symptomGrid.padding;
            float width = size.x - pad.horizontal, height = size.y - pad.vertical;
            int shownColumns = Mathf.Max(1, visibleColumns);
            float columnWidth = Mathf.Max(1, (width - symptomGrid.spacing.x * (shownColumns - 1)) / shownColumns);
            int columns = Mathf.Max(1, Mathf.CeilToInt(shown / (float)rowsPerColumn));
            var widths = new float[shown];
            float longest = 1;
            for (int i = 0; i < shown; i++) { widths[i] = OneLineWidth(items[i], max); longest = Mathf.Max(longest, widths[i]); }
            // Size: as large as fits every name in half the view, but never below the readable size; columns whose
            // names are still longer just get wider (the panel slides), so nothing wraps or shrinks further.
            int heightLimit = Mathf.FloorToInt(height / rowsPerColumn / rowHeightInFontSizes);
            int fitted = Mathf.Min(max, Mathf.FloorToInt(max * columnWidth / longest));
            fitted = Mathf.Max(fitted, Mathf.Min(readableFontSize, max));
            fitted = Mathf.Max(min, Mathf.Min(fitted, heightLimit));
            float scale = fitted / (float)max;
            float rowHeight = Mathf.Min(height / rowsPerColumn, fitted * rowHeightInFontSizes);
            var columnWidths = new float[columns];
            for (int c = 0; c < columns; c++) columnWidths[c] = columnWidth;
            for (int i = 0; i < shown; i++)
                columnWidths[i / rowsPerColumn] = Mathf.Max(columnWidths[i / rowsPerColumn], widths[i] * scale + 4f);

            content.anchorMin = content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 1);
            float contentWidth = pad.horizontal - symptomGrid.spacing.x;
            for (int c = 0; c < Mathf.Max(shownColumns, columns); c++) contentWidth += (c < columns ? columnWidths[c] : columnWidth) + symptomGrid.spacing.x;
            content.sizeDelta = new Vector2(contentWidth, size.y);
            if (symptomScroll != null) symptomScroll.horizontal = contentWidth > size.x + .5f;

            var columnX = new float[columns];
            float x = pad.left;
            for (int c = 0; c < columns; c++) { columnX[c] = x; x += columnWidths[c] + symptomGrid.spacing.x; }
            for (int i = 0; i < shown; i++)
            {
                int c = i / rowsPerColumn, r = i % rowsPerColumn;
                var item = items[i];
                var rect = item.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(columnWidths[c], rowHeight);
                rect.anchoredPosition = new Vector2(columnX[c], -pad.top - r * (rowHeight + symptomGrid.spacing.y));
                item.resizeTextForBestFit = false;
                item.fontSize = fitted;
                item.horizontalOverflow = HorizontalWrapMode.Overflow;
                item.verticalOverflow = VerticalWrapMode.Overflow;
                item.lineSpacing = 1;
            }
        }

        private static float OneLineWidth(Text item, int size)
        {
            var settings = item.GetGenerationSettings(new Vector2(float.MaxValue, 0));
            settings.fontSize = size;
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            return item.cachedTextGeneratorForLayout.GetPreferredWidth(item.text, settings) / Mathf.Max(.0001f, item.pixelsPerUnit);
        }
    }
}

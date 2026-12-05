using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    public sealed class NewspaperSettlement : MonoBehaviour
    {
        [SerializeField] private GameObject summary, reportHeadbar;
        [SerializeField] private Text totalLoss, totalEarn, balance, day;
        [SerializeField] private RectTransform flightLayer;
        [SerializeField] private Text flyingGoldPrefab;
        [SerializeField] private Color gainBalanceColor = new Color(.59f, .94f, .48f);
        [SerializeField] private Color lossBalanceColor = new Color(1f, .42f, .4f);
        [SerializeField, Min(0)] private float revealDelay = .18f, countSeconds = .65f, flightSeconds = .42f, balanceSeconds = .7f;
        [SerializeField, Min(0)] private float earnCountSeconds = 1.2f, earnReturnSeconds = .5f;
        [SerializeField, Min(1)] private float earnCountingScale = 1.3f;
        [SerializeField] private Color earnCountingColor = new Color(.25f, .85f, .12f);
        [Tooltip("TOTAL EARN color on a losing day (negative), the ink red of fines and failed rows.")]
        [SerializeField] private Color negativeEarnColor = new Color(.65f, .08f, .04f);

        private Color neutralBalanceColor;
        private Color neutralEarnColor;
        private Vector3 neutralEarnScale;
        private bool earnAppearanceCaptured;
        private bool paused, unfocused;

        public bool IsConfigured => summary != null && reportHeadbar != null && totalLoss != null && totalEarn != null &&
            balance != null && day != null && flightLayer != null && flyingGoldPrefab != null;

        private void Awake() => neutralBalanceColor = balance.color;

        public void Configure(DayTreatmentResult result, bool showHeadbar)
        {
            ResetEarnAppearance();
            summary.SetActive(result != null);
            reportHeadbar.SetActive(showHeadbar);
            if (result == null) return;

            // The day's fines (police, false report, walk-out, wrong medicine; see PatientTreatmentResult.FineGold) show here,
            // as "Fine".
            totalLoss.gameObject.SetActive(result.TotalLoss > 0);
            if (result.TotalLoss > 0) { totalLoss.text = $"Fine  -{result.TotalLoss}"; }
            // TOTAL EARN is the day's profit: earnings minus fines minus medicines (ReportedEarn, 2026-12-03). The balance still
            // moves by NetGold only (the real gold credited at Dinner; medicines were paid when given).
            totalEarn.text = showHeadbar && result.HasCompletedConsultations ? "0" : result.ReportedEarn.ToString();
            ApplyEarnRestColor(showHeadbar && result.HasCompletedConsultations ? 0 : result.ReportedEarn);
            if (showHeadbar)
            {
                // The balance animates to the gold after the day's earnings, which are credited for real when the
                // report closes (Dinner entry checkpoint, 2026-12-01). The day is still day N until End day.
                balance.text = result.GoldBefore.ToString();
                balance.color = neutralBalanceColor;
                day.text = $"DAY {result.Day}";
            }
        }

        public async Task PlayAsync(DayTreatmentResult result, IReadOnlyList<NewspaperPatientRow> rows, ScrollRect scroll, CancellationToken token)
        {
            var scrollbar = scroll.verticalScrollbar;
            bool scrollbarWasInteractable = scrollbar != null && scrollbar.interactable;
            bool wasVertical = scroll.vertical;
            var flights = new List<(Text label, Text source, Vector3 origin)>();
            // Gains fly into the report's Headbar as gold icons (with a puff at the amount); losses still fly as red text.
            var bar = reportHeadbar.GetComponentInChildren<Headbar>(true);
            int shown = result.GoldBefore, flying = 0;
            bool settled = false;
            void Show(int value)
            {
                shown = value;
                balance.text = shown.ToString();
            }
            void Landed(int share)
            {
                if (settled || balance == null) return;
                flying -= share;
                balance.color = gainBalanceColor;
                Show(shown + share);
            }
            scroll.StopMovement();
            if (scrollbar != null) scrollbar.interactable = false;
            scroll.vertical = false;
            try
            {
                await AnimateAsync(revealDelay, null, token);
                await AnimateAsync(countSeconds, fraction =>
                {
                    foreach (var row in rows) row.ShowGold(Interpolate(0, row.GoldDelta, fraction));
                }, token);

                // Reveal each group so every amount, including those below the fold, has a visible origin.
                int first = 0;
                while (first < rows.Count)
                {
                    RevealAmount(scroll, rows[first].GoldAmount);
                    int next = first, textDelta = 0;
                    while (next < rows.Count)
                    {
                        var amount = rows[next].GoldAmount;
                        var origin = TextCenter(amount);
                        var viewportPoint = scroll.viewport.InverseTransformPoint(origin);
                        if (next != first && !scroll.viewport.rect.Contains(viewportPoint)) break;
                        int delta = rows[next].GoldDelta;
                        if (delta == 0) { next++; continue; } // Failed patients earn nothing; no loss flies to the balance.
                        if (delta > 0 && bar != null)
                        {
                            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, origin);
                            bar.PlayUiPuff(screen);
                            if (bar.FlyIcons(CurrencyKind.Gold, delta, screen, Landed)) flying += delta;
                            else Show(shown + delta);
                            next++;
                            continue;
                        }
                        var fly = Instantiate(flyingGoldPrefab, flightLayer, false);
                        fly.text = amount.text;
                        fly.color = rows[next].GoldDelta > 0 ? gainBalanceColor : lossBalanceColor;
                        fly.rectTransform.position = origin;
                        amount.canvasRenderer.SetAlpha(0);
                        flights.Add((fly, amount, origin));
                        textDelta += delta;
                        next++;
                    }

                    var target = TextCenter(balance);
                    await AnimateAsync(flightSeconds, fraction =>
                    {
                        foreach (var flight in flights)
                            flight.label.rectTransform.position = Vector3.Lerp(flight.origin, target, fraction);
                    }, token);
                    if (textDelta != 0)
                    {
                        balance.color = textDelta > 0 ? gainBalanceColor : lossBalanceColor;
                        Show(shown + textDelta);
                    }
                    ClearFlights(flights);
                    first = next;
                }
                scroll.verticalNormalizedPosition = 1;

                // Let the last gold icons land (they spawn over 1-2 s), then settle any remainder such as passive gold.
                for (float waited = 0f; flying > 0 && waited < 5f; waited += Time.unscaledDeltaTime)
                    await Awaitable.NextFrameAsync(token);
                if (result.NetGold != 0) balance.color = result.NetGold > 0 ? gainBalanceColor : lossBalanceColor;
                if (shown != result.GoldAfter)
                {
                    int from = shown;
                    await AnimateAsync(balanceSeconds,
                        fraction => balance.text = Interpolate(from, result.GoldAfter, fraction).ToString(), token);
                }
                if (result.ReportedEarn != 0)
                {
                    totalEarn.rectTransform.localScale = neutralEarnScale * earnCountingScale;
                    totalEarn.color = earnCountingColor;
                    await AnimateAsync(earnCountSeconds,
                        fraction => totalEarn.text = Interpolate(0, result.ReportedEarn, fraction).ToString(), token);
                    await AnimateAsync(earnReturnSeconds, fraction =>
                    {
                        float eased = Mathf.SmoothStep(0, 1, fraction);
                        totalEarn.rectTransform.localScale = Vector3.Lerp(neutralEarnScale * earnCountingScale, neutralEarnScale, eased);
                        totalEarn.color = Color.Lerp(earnCountingColor, EarnRestColor(result.ReportedEarn), eased);
                    }, token);
                }
            }
            finally
            {
                settled = true;
                if (bar != null) bar.StopRewardFlights();
                ClearFlights(flights);
                if (scroll != null) scroll.vertical = wasVertical;
                if (scrollbar != null) scrollbar.interactable = scrollbarWasInteractable;
                if (balance != null) balance.text = result.GoldAfter.ToString();
                if (totalEarn != null)
                {
                    totalEarn.text = result.ReportedEarn.ToString();
                    ResetEarnAppearance();
                    ApplyEarnRestColor(result.ReportedEarn);
                }
            }
        }

        // A negative TOTAL EARN (a losing day) rests in the loss red, like the fines.
        private Color EarnRestColor(int earn) => earn < 0 ? negativeEarnColor : neutralEarnColor;
        private void ApplyEarnRestColor(int earn) => totalEarn.color = EarnRestColor(earn);

        private void ResetEarnAppearance()
        {
            if (!earnAppearanceCaptured)
            {
                neutralEarnColor = totalEarn.color;
                neutralEarnScale = totalEarn.rectTransform.localScale;
                earnAppearanceCaptured = true;
            }
            totalEarn.color = neutralEarnColor;
            totalEarn.rectTransform.localScale = neutralEarnScale;
        }

        private static void RevealAmount(ScrollRect scroll, Text amount)
        {
            Canvas.ForceUpdateCanvases();
            var viewport = scroll.viewport;
            var origin = viewport.InverseTransformPoint(TextCenter(amount));
            float extent = scroll.content.rect.height - viewport.rect.height;
            if (extent <= 0 || viewport.rect.Contains(origin)) return;
            float currentOffset = (1 - Mathf.Clamp01(scroll.verticalNormalizedPosition)) * extent;
            float targetY = viewport.rect.yMax - amount.rectTransform.rect.height * .5f - 5;
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((currentOffset + targetY - origin.y) / extent);
            Canvas.ForceUpdateCanvases();
        }

        private static Vector3 TextCenter(Text text)
        {
            var rect = text.rectTransform;
            float width = Mathf.Min(text.preferredWidth, rect.rect.width);
            int alignment = (int)text.alignment % 3;
            float left = rect.rect.xMin + (rect.rect.width - width) * alignment * .5f;
            return rect.TransformPoint(new Vector3(left + width * .5f, rect.rect.center.y));
        }

        private async Task AnimateAsync(float seconds, Action<float> draw, CancellationToken token)
        {
            for (float elapsed = 0; elapsed < seconds;)
            {
                draw?.Invoke(elapsed / seconds);
                await Awaitable.NextFrameAsync(token);
                if (!paused && !unfocused) elapsed += Time.unscaledDeltaTime;
            }
            token.ThrowIfCancellationRequested();
            draw?.Invoke(1);
        }

        private static int Interpolate(int from, int to, float t) =>
            (int)Math.Round(from + (to - (double)from) * t, MidpointRounding.AwayFromZero);

        private static void ClearFlights(List<(Text label, Text source, Vector3 origin)> flights)
        {
            foreach (var flight in flights)
            {
                if (flight.source != null) flight.source.canvasRenderer.SetAlpha(1);
                if (flight.label != null)
                {
                    flight.label.gameObject.SetActive(false);
                    Destroy(flight.label.gameObject);
                }
            }
            flights.Clear();
        }

        private void OnApplicationPause(bool value) => paused = value;
        private void OnApplicationFocus(bool focused) => unfocused = !focused;
    }
}

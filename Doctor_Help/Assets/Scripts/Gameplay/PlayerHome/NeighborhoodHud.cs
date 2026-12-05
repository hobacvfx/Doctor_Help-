using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoctorHelp
{
    public sealed class NeighborhoodHud : MonoBehaviour
    {
        [SerializeField] private GameObject rankingsPanel;
        [SerializeField] private Text mainObjectiveText, sideObjectiveTitle, sideObjectiveText;
        [SerializeField] private string q001Text, q002Text, q003Text, q004Text;
        [SerializeField] private string completedText = "All main quests completed.";
        [SerializeField] private string rewardFormat = "Reward: {0} Gold";
        [SerializeField] private Color rewardColor = new Color(1f, .78f, .25f);
        [SerializeField] private MainQuestRewardText mainQuestReward;
        [SerializeField, Min(0f)] private float questFadeSeconds = .5f;
        private Coroutine questTransition;
        private bool transitioningQuest, hasDisplayedQuest;
        private MainObjective displayedQuest;
        [SerializeField] private Button rankingsButton;
        [SerializeField] private Image rankingsButtonBackground;
        [SerializeField] private Color openButtonTint;
        [SerializeField] private ClinicRankingsCatalog catalog;
        [SerializeField] private RectTransform rankingRows;
        [SerializeField] private ClinicRankingRow rowPrefab;

        private static bool rankingsOpen;
        private readonly List<ClinicRankingRow> rows = new List<ClinicRankingRow>();
        private PlayerProfileService profile;
        private Color closedButtonTint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRankingsVisibility() => rankingsOpen = false;

        private void Awake()
        {
            closedButtonTint = rankingsButtonBackground.color;
        }

        private void OnEnable()
        {
            mainObjectiveText.canvasRenderer.SetAlpha(1f);
            hasDisplayedQuest = false;
            profile = PlayerProfileService.Instance;
            if (profile != null) profile.Changed += Refresh;
            RefreshMainObjective();
            RefreshSideObjectives();
            rankingsButton.onClick.AddListener(ToggleRankings);
            ApplyRankingsVisibility();
        }

        private void OnDisable()
        {
            rankingsButton.onClick.RemoveListener(ToggleRankings);
            if (profile != null) profile.Changed -= Refresh;
            if (questTransition != null) StopCoroutine(questTransition);
            questTransition = null;
            transitioningQuest = false;
            hasDisplayedQuest = false;
            mainObjectiveText.canvasRenderer.SetAlpha(1f);
        }

        public void SetSideObjectives(IEnumerable<string> objectives)
        {
            var lines = new List<string>();
            if (objectives != null)
                foreach (string objective in objectives)
                    if (!string.IsNullOrWhiteSpace(objective)) lines.Add(objective.Trim());

            sideObjectiveTitle.gameObject.SetActive(lines.Count > 0);
            sideObjectiveText.gameObject.SetActive(lines.Count > 0);
            sideObjectiveText.text = string.Join("\n", lines);
        }

        private void Refresh()
        {
            RefreshMainObjective();
            RefreshSideObjectives();
            RefreshRankings();
        }

        private void RefreshSideObjectives()
        {
            if (profile == null || !profile.IsLoaded) return;
            var quest = profile.WalterContract;
            SetSideObjectives(quest.state == WalterQuestState.Active
                ? new[] { $"Walter: Earn {WalterQuest.Target:N0} Gold ({quest.earned:N0}/{WalterQuest.Target:N0})\nDay {profile.CurrentDay - quest.acceptedDay + 1}/{WalterQuest.Days}" }
                : null);
        }

        private void RefreshMainObjective()
        {
            if (profile == null || !profile.IsLoaded) return;
            if (transitioningQuest) return;
            if (hasDisplayedQuest && displayedQuest != profile.CurrentMainObjective)
            {
                transitioningQuest = true;
                questTransition = StartCoroutine(TransitionMainQuest());
                return;
            }
            DrawMainObjective();
        }

        private IEnumerator TransitionMainQuest()
        {
            // Reward is part of this text mesh: both fade together, while the rest of the HUD stays visible.
            mainQuestReward.Show(0, false, null);
            yield return FadeMainQuest(1f, 0f);
            // Claiming already changed the profile. Keep its new sentence hidden until the last coin lands.
            while (profile != null && profile.MainQuestRewardAnimating) yield return null;
            DrawMainObjective();
            yield return FadeMainQuest(0f, 1f);
            transitioningQuest = false;
            questTransition = null;
            RefreshMainObjective(); // Apply any progress earned during the fade and enable claiming again.
        }

        private IEnumerator FadeMainQuest(float from, float to)
        {
            for (float elapsed = 0f; elapsed < questFadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                mainObjectiveText.canvasRenderer.SetAlpha(Mathf.Lerp(from, to, elapsed / questFadeSeconds));
                yield return null;
            }
            mainObjectiveText.canvasRenderer.SetAlpha(to);
        }

        private void DrawMainObjective()
        {
            if (profile == null || !profile.IsLoaded) return;
            displayedQuest = profile.CurrentMainObjective;
            hasDisplayedQuest = true;
            var objective = profile.CurrentMainObjective;
            string text = objective switch
            {
                MainObjective.Q001 => q001Text,
                MainObjective.Q002 => q002Text,
                MainObjective.Q003 => q003Text,
                MainObjective.Q004 => q004Text,
                _ => completedText
            };
            if (objective == MainObjective.Completed)
            {
                mainObjectiveText.text = "✓ " + text;
                mainQuestReward.Show(0, false, null);
                return;
            }
            int target = MainObjectives.Target(objective);
            if (target > 0) text += $" ({profile.MainObjectiveEarned}/{target})";
            if (profile.MainObjectiveReady) text = "✓ " + text;
            string reward = string.Format(rewardFormat, MainObjectives.Reward).Replace(' ', '\u00a0');
            mainObjectiveText.text = text + "    <color=#" + ColorUtility.ToHtmlStringRGB(rewardColor) + ">" + reward + "</color>";
            mainQuestReward.Show(reward.Length, profile.MainObjectiveReady && !profile.MainQuestRewardAnimating && !transitioningQuest, ClaimReward);
        }

        private void ClaimReward()
        {
            if (profile == null || !profile.IsLoaded) return;
            var screen = mainQuestReward.ScreenOrigin;
            if (transitioningQuest) return;
            if (!profile.ClaimMainQuestReward())
            {
                RefreshMainObjective();
                return;
            }
            var bar = Headbar.Current;
            if (bar == null) { profile.FinishMainQuestRewardFlight(); return; }
            bar.PlayUiPuff(screen);
            bar.FlyReward(CurrencyKind.Gold, MainObjectives.Reward, screen,
                completed: profile.FinishMainQuestRewardFlight);
        }

        private void ToggleRankings()
        {
            rankingsOpen = !rankingsPanel.activeSelf;
            ApplyRankingsVisibility();
        }

        private void ApplyRankingsVisibility()
        {
            rankingsPanel.SetActive(rankingsOpen);
            rankingsButtonBackground.color = rankingsOpen ? openButtonTint : closedButtonTint;
            RefreshRankings();
        }

        private void RefreshRankings()
        {
            if (!rankingsPanel.activeSelf || profile == null || !profile.IsLoaded) return;
            var standings = catalog.GetStandings(profile);
            for (int index = 0; index < standings.Count; index++)
            {
                if (index == rows.Count) rows.Add(Instantiate(rowPrefab, rankingRows, false));
                rows[index].Show(index + 1, standings[index]);
                rows[index].gameObject.SetActive(true);
            }
            for (int index = standings.Count; index < rows.Count; index++) rows[index].gameObject.SetActive(false);
        }
    }
}

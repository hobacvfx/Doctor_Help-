using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DoctorHelp
{
    internal sealed class WalterDialogueView : MonoBehaviour
    {
        [SerializeField] private GameObject conversation;
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private TMP_Text speech;
        [SerializeField] private Text secondaryLabel, rewardText, acceptLabel;
        [SerializeField] private RectTransform speechBubble;
        [SerializeField, Range(.3f, .8f)] private float maximumBubbleWidth = .60f;
        [SerializeField] private Vector2 bubblePadding = new(116f, 84f);
        [SerializeField] private NpcLipAnimation portraitLips;
        [SerializeField] private Button next, accept, secondary;
        [SerializeField] private Headbar headbar;
        [SerializeField] private Camera portraitCamera;
        [SerializeField] private Transform portraitStage;
        [SerializeField] private RawImage portrait;
        [SerializeField, Min(1)] private float charactersPerSecond = 30f;
        [SerializeField, TextArea] private string offer;
        [SerializeField, TextArea] private string reminder;
        [SerializeField, TextArea] private string completed;
        [SerializeField, TextArea] private string failed;
        [SerializeField, TextArea] private string thanked;

        private PlayerProfileService profile;
        private WalterQuestState state;
        private string[] lines;
        private int lineIndex;
        private float typed, previousTimeScale;
        private bool speaking, holdsPause;
        private RenderTexture portraitTexture;
        private float measuredBubbleWidth;

        private void OnEnable()
        {
            next.onClick.AddListener(Next);
            accept.onClick.AddListener(Accept);
            secondary.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            next.onClick.RemoveListener(Next);
            accept.onClick.RemoveListener(Accept);
            secondary.onClick.RemoveListener(Close);
            ResumeGameplay();
            portraitLips.SetTalking(false);
            portraitCamera.targetTexture = null;
            portrait.texture = null;
            if (portraitTexture != null) Destroy(portraitTexture);
            portraitTexture = null;
        }

        internal void Show(PlayerProfileService player)
        {
            if (gameObject.activeSelf) return;
            profile = player;
            var quest = player.WalterContract;
            state = quest.state;
            string dialogue = state switch
            {
                WalterQuestState.Available => offer,
                WalterQuestState.Active => string.Format(reminder, quest.earned,
                    WalterQuest.Days - (player.CurrentDay - quest.acceptedDay), WalterQuest.Target),
                WalterQuestState.ReadyToClaim => completed,
                WalterQuestState.Failed => failed,
                _ => thanked
            };
            lines = dialogue.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n');
            previousTimeScale = Time.timeScale;
            holdsPause = true;
            Time.timeScale = 0f;
            gameObject.SetActive(true);
            conversation.SetActive(true);
            UpdatePortraitScale();
            Canvas.ForceUpdateCanvases();
            UpdatePortraitTexture();
            rewardText.gameObject.SetActive(false);
            lineIndex = 0;
            BeginLine();
        }

        private void Update()
        {
            ScreenSafeArea.ApplyTo(safeArea);
            if (!speaking) return;
            typed += Time.unscaledDeltaTime * charactersPerSecond;
            speech.maxVisibleCharacters = Mathf.FloorToInt(typed);
            if (typed >= speech.textInfo.characterCount) FinishLine();
        }

        private void LateUpdate()
        {
            if (!conversation.activeSelf) return;
            UpdatePortraitScale();
            UpdatePortraitTexture();
            FitSpeechBubble();
        }

        private void UpdatePortraitTexture()
        {
            var rect = portrait.rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            int width = Mathf.Clamp(Mathf.RoundToInt(1024f * rect.width / rect.height), 64, 1024);
            if (portraitTexture != null && portraitTexture.width == width) return;
            portraitCamera.targetTexture = null;
            if (portraitTexture != null) Destroy(portraitTexture);
            portraitTexture = new RenderTexture(width, 1024, 16, RenderTextureFormat.ARGB32);
            portraitCamera.targetTexture = portraitTexture;
            portraitCamera.aspect = (float)width / 1024;
            portrait.texture = portraitTexture;
        }

        private void FitSpeechBubble()
        {
            float width = Mathf.Max(bubblePadding.x + 80f, safeArea.rect.width * maximumBubbleWidth);
            if (Mathf.Approximately(measuredBubbleWidth, width)) return;
            measuredBubbleWidth = width;
            Vector2 preferred = speech.GetPreferredValues(lines[lineIndex], width - bubblePadding.x, Mathf.Infinity);
            float fittedWidth = Mathf.Clamp(Mathf.Ceil(preferred.x) + bubblePadding.x, 160f, width);
            // Measure wrapping again at the actual width chosen for this line.
            preferred = speech.GetPreferredValues(lines[lineIndex], fittedWidth - bubblePadding.x, Mathf.Infinity);
            speechBubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                fittedWidth);
            speechBubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(preferred.y) + bubblePadding.y);
        }

        private void UpdatePortraitScale()
        {
            // CanvasScaler can resize the overlay hierarchy on high-DPI screens.
            // Keep the portrait rig and camera in the prefab's authored world units.
            Vector3 scale = portraitStage.parent.lossyScale;
            portraitStage.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        }

        private void BeginLine()
        {
            typed = 0f;
            speaking = true;
            speech.text = lines[lineIndex];
            speech.maxVisibleCharacters = 0;
            measuredBubbleWidth = 0;
            FitSpeechBubble();
            speech.ForceMeshUpdate();
            portraitLips.SetTalking(true);
            next.gameObject.SetActive(true);
            accept.gameObject.SetActive(false);
            secondary.gameObject.SetActive(false);
        }

        private void FinishLine()
        {
            speaking = false;
            speech.maxVisibleCharacters = int.MaxValue;
            portraitLips.SetTalking(false);
            bool last = lineIndex == lines.Length - 1;
            next.gameObject.SetActive(!last);
            accept.gameObject.SetActive(last && (state is WalterQuestState.Available or WalterQuestState.ReadyToClaim));
            secondary.gameObject.SetActive(last && state != WalterQuestState.ReadyToClaim);
            secondaryLabel.text = state == WalterQuestState.Available ? "Decline" : "Close";
            acceptLabel.text = state == WalterQuestState.ReadyToClaim ? "Claim" : "Accept";
        }

        private void Next()
        {
            if (speaking) FinishLine();
            else if (lineIndex + 1 < lines.Length)
            {
                lineIndex++;
                BeginLine();
            }
        }

        private void Accept()
        {
            if (state == WalterQuestState.Available && profile.AcceptWalterQuest()) Close();
            else if (state == WalterQuestState.ReadyToClaim && profile.ClaimWalterReward())
            {
                conversation.SetActive(false);
                ResumeGameplay();
                speaking = false;
                // Puff at the screen center, then the reward flies into the Headbar as gold icons.
                Vector2 origin = RectTransformUtility.WorldToScreenPoint(null, safeArea.TransformPoint(safeArea.rect.center));
                headbar.PlayRewardPuff(origin, Camera.main);
                headbar.FlyReward(CurrencyKind.Gold, WalterQuest.Reward, origin);
                Close();
            }
        }

        private void ResumeGameplay()
        {
            if (!holdsPause) return;
            holdsPause = false;
            Time.timeScale = previousTimeScale;
        }

        private void Close()
        {
            speaking = false;
            gameObject.SetActive(false);
        }
    }
}

using System.Collections;
using UnityEngine;

namespace DoctorHelp
{
    // Basement world button "Use" above the mini generator; opens the scene's Mini Generator minigame,
    // following the DartMinigameEntrance / ClinicShopEntrance pattern. Once the day's uses are spent
    // (PlayerProfileData.MiniGeneratorUsesPerDay), Use shows the "Out of uses" notice instead.
    [DisallowMultipleComponent]
    public sealed class MiniGeneratorEntrance : MonoBehaviour
    {
        [SerializeField] private DeskActionButton actionButton;
        [SerializeField] private MiniGeneratorMinigame minigame;
        [Tooltip("Shown when Use is pressed with no uses left today (scene instance of MiniGeneratorOutOfUsesNotice).")]
        [SerializeField] private XrayPowerNotice outOfUsesNotice;
        private Coroutine pendingOpen;
        private PlayerProfileService profile;
        internal DeskActionButton ActionButton => actionButton;

        private void Awake()
        {
            profile = PlayerProfileService.Instance;
            if (profile != null) profile.Changed += RefreshVisibility;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            if (actionButton != null) actionButton.gameObject.SetActive(profile != null && profile.IsLoaded);
        }

        private void OnEnable()
        {
            if (actionButton != null && minigame != null) actionButton.Clicked += ScheduleOpen;
        }

        private void OnDisable()
        {
            if (actionButton != null) actionButton.Clicked -= ScheduleOpen;
            if (pendingOpen != null) StopCoroutine(pendingOpen);
            pendingOpen = null;
        }

        private void ScheduleOpen()
        {
            if (pendingOpen != null || MiniGeneratorMinigame.Current != null) return;
            if (!minigame.CanStartRound)
            {
                if (outOfUsesNotice != null) outOfUsesNotice.Show();
                return;
            }
            pendingOpen = StartCoroutine(OpenAfterWorldClick());
        }

        private IEnumerator OpenAfterWorldClick()
        {
            // Let the world click finish before the minigame covers the basement; the Use press is not a tap.
            yield return null;
            pendingOpen = null;
            if (minigame != null) minigame.Open(actionButton.TargetCamera);
        }

        private void OnDestroy()
        {
            if (profile != null) profile.Changed -= RefreshVisibility;
        }
    }
}

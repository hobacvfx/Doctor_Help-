using System.Collections;
using UnityEngine;

namespace DoctorHelp
{
    // Basement world button "Use" above the mini generator; opens the scene's Mini Generator minigame,
    // following the DartMinigameEntrance / ClinicShopEntrance pattern.
    [DisallowMultipleComponent]
    public sealed class MiniGeneratorEntrance : MonoBehaviour
    {
        [SerializeField] private DeskActionButton actionButton;
        [SerializeField] private MiniGeneratorMinigame minigame;
        private Coroutine pendingOpen;
        private PlayerProfileService profile;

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
            if (pendingOpen == null && MiniGeneratorMinigame.Current == null) pendingOpen = StartCoroutine(OpenAfterWorldClick());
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

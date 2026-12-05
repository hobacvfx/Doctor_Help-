using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoctorHelp.Tests
{
    public sealed class MainQuestPlayTests
    {
        [UnityTest] public IEnumerator ClaimFromHudFliesIntoHeadbarAndUnlocksNextQuestOnce()
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Run in isolated main quest copy only.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool("DoctorHelp.PlayerHomePreview", true);
            yield return new EnterPlayMode();
            float deadline = Time.realtimeSinceStartup + 30;
            while ((PlayerProfileService.Instance == null || Object.FindFirstObjectByType<NeighborhoodHud>() == null ||
                Headbar.Current == null) && Time.realtimeSinceStartup < deadline) yield return null;
            var profile = PlayerProfileService.Instance;
            Assert.IsNotNull(profile); Assert.IsNotNull(Headbar.Current);
            var hud = Object.FindFirstObjectByType<NeighborhoodHud>(); Assert.IsNotNull(hud);
            var state = new PlayerProfileData { money = 20, currentDay = 2, firstDayIntroSeen = true };
            var receptionist = profile.ShopDefinitions.First(x => x != null && x.FurnitureSlot == ClinicDemand.ReceptionistSlot && x.FurnitureLevel == 2);
            state.shopItems.Add(new ShopItemStock { itemId = receptionist.Id, quantity = 1 });
            typeof(PlayerProfileService).GetField("session", BindingFlags.Instance|BindingFlags.NonPublic)
                .SetValue(profile, new PlayerProfileSession(state, _ => { }));
            typeof(NeighborhoodHud).GetMethod("Refresh", BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud, null);
            // Replacing the isolated fixture also uses the normal quest transition.
            yield return new WaitForSecondsRealtime(1.2f);
            var so = new SerializedObject(hud);
            var text = (Text)so.FindProperty("mainObjectiveText").objectReferenceValue;
            var reward = text.GetComponent<MainQuestRewardText>();
            var bar = Headbar.Current;
            var gold = (Text)new SerializedObject(bar).FindProperty("gold").objectReferenceValue;
            Assert.IsTrue(text.text.Contains("Go to your desk and work"));
            Assert.IsFalse(profile.ClaimMainQuestReward());
            var home = Object.FindFirstObjectByType<SceneGameplayUI>(); Assert.IsNotNull(home);
            // Exercise the real Work handler, including a first click before its cached gameLoop exists.
            // Detach travel in this fixture so the HUD remains available to test the claim flight.
            typeof(SceneGameplayUI).GetField("OpenRequested", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(home, null);
            typeof(SceneGameplayUI).GetField("gameLoop", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(home, null);
            typeof(SceneGameplayUI).GetMethod("OnOpen", BindingFlags.Instance|BindingFlags.NonPublic).Invoke(home, null);
            yield return null; Canvas.ForceUpdateCanvases();
            Assert.IsTrue(profile.MainObjectiveReady);
            var guide = Object.FindFirstObjectByType<FirstDayGuide>();
            Assert.IsNotNull(guide);
            yield return null;
            var arrow = (SpriteRenderer)typeof(FirstDayGuide).GetField("arrow", BindingFlags.Instance|BindingFlags.NonPublic).GetValue(guide);
            Assert.IsFalse(arrow.enabled, "Completed quest hides the yellow guide.");
            var canvas = text.canvas;
            reward.OnPointerClick(new PointerEventData(EventSystem.current) { position = reward.ScreenOrigin,
                button = PointerEventData.InputButton.Left,
                pointerPressRaycast = new RaycastResult { module = canvas.GetComponent<GraphicRaycaster>() } });
            Assert.AreEqual(70, profile.Money); Assert.IsTrue(profile.MainQuestRewardAnimating);
            Assert.IsTrue(text.text.Contains("Go to your desk and work"), "Previous sentence stays during flight.");
            Assert.AreEqual("20", gold.text, "Headbar holds the credited reward while icons travel.");
            Assert.IsFalse(profile.ClaimMainQuestReward(), "Double click cannot claim the next quest.");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.Greater(text.canvasRenderer.GetAlpha(), 0f);
            Assert.Less(text.canvasRenderer.GetAlpha(), 1f, "Old quest and reward are fading out.");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.AreEqual(0f, text.canvasRenderer.GetAlpha(), .01f, "Old quest/reward hidden after 0.5 seconds.");
            Assert.IsTrue(text.text.Contains("Go to your desk and work"));
            var flying = (System.Collections.ICollection)typeof(Headbar).GetField("flyingCoins", BindingFlags.Instance|BindingFlags.NonPublic).GetValue(bar);
            Assert.Greater(flying.Count, 0, "Actual coin images are flying.");
            deadline = Time.realtimeSinceStartup + 6;
            while (profile.MainQuestRewardAnimating && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(profile.MainQuestRewardAnimating); Assert.AreEqual("70", gold.text);
            deadline = Time.realtimeSinceStartup + 1f;
            while (!text.text.Contains("Make 200 Gold (0/200)") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(text.text.Contains("Make 200 Gold (0/200)"));
            Assert.Less(text.canvasRenderer.GetAlpha(), 1f, "New quest/reward begin transparent.");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.Greater(text.canvasRenderer.GetAlpha(), 0f);
            Assert.Less(text.canvasRenderer.GetAlpha(), 1f, "New quest/reward fade in over 0.5 seconds.");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.AreEqual(1f, text.canvasRenderer.GetAlpha(), .01f);
            profile.AddMoney(150); profile.AddMoney(-100); Assert.AreEqual(150, profile.MainObjectiveEarned);
            profile.AddMoney(50); Assert.IsTrue(profile.MainObjectiveReady);
            Assert.AreEqual(MainObjective.Q002, profile.CurrentMainObjective);
            Assert.IsTrue(profile.ClaimMainQuestReward()); profile.FinishMainQuestRewardFlight();
            Assert.AreEqual(MainObjective.Q003, profile.CurrentMainObjective);
            profile.AddElectricity(60); profile.TryUseElectricity(50); profile.AddElectricity(40);
            Assert.AreEqual(100, profile.MainObjectiveEarned); Assert.IsTrue(profile.MainObjectiveReady);
            Assert.IsTrue(profile.ClaimMainQuestReward()); profile.FinishMainQuestRewardFlight();
            Assert.AreEqual(MainObjective.Q004, profile.CurrentMainObjective); Assert.IsTrue(profile.MainObjectiveReady);
            Assert.IsTrue(profile.ClaimMainQuestReward()); profile.FinishMainQuestRewardFlight();
            Assert.AreEqual(MainObjective.Completed, profile.CurrentMainObjective); Assert.AreEqual(320, profile.Money);
            Assert.IsFalse(profile.ClaimMainQuestReward());
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsTrue(text.text.Contains("All main quests completed."));
            Assert.AreEqual(1f, text.canvasRenderer.GetAlpha(), .01f);
            // Disabling a fading HUD must cancel presentation and restore visibility on re-enable.
            var resetState = new PlayerProfileData { money = 20 };
            typeof(PlayerProfileService).GetField("session", BindingFlags.Instance|BindingFlags.NonPublic)
                .SetValue(profile, new PlayerProfileSession(resetState, _ => { }));
            typeof(NeighborhoodHud).GetMethod("Refresh", BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud, null);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.Less(text.canvasRenderer.GetAlpha(), 1f);
            hud.enabled = false; hud.enabled = true;
            Assert.AreEqual(1f, text.canvasRenderer.GetAlpha(), .01f);
            Assert.IsTrue(text.text.Contains("Go to your desk and work"));
            yield return new ExitPlayMode();
            SessionState.EraseBool("DoctorHelp.PlayerHomePreview");
        }
    }
}

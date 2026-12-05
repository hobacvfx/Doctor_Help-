using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoctorHelp.Tests
{
    public sealed class MainQuestTests
    {
        [Test] public void FirstQuestRequiresWorkInsteadOfDayTwo()
        {
            var p = new PlayerProfileData { currentDay = 2, money = 9000 };
            MainObjectives.Advance(p, 5);
            Assert.AreEqual(MainObjective.Q001, p.mainObjective); Assert.IsFalse(p.mainObjectiveReady);
            MainObjectives.WorkClicked(p); Assert.IsTrue(p.mainObjectiveReady);
            MainObjectives.Advance(p, 5); Assert.AreEqual(MainObjective.Q001, p.mainObjective);
        }
        [Test] public void ClaimCreditsOnceAndStartsGoldAtZero()
        {
            var p = new PlayerProfileData { money = 20 }; MainObjectives.WorkClicked(p);
            Assert.IsTrue(MainObjectives.Claim(p, 0)); Assert.AreEqual(70, p.money);
            Assert.AreEqual(MainObjective.Q002, p.mainObjective); Assert.AreEqual(0, p.mainObjectiveEarned);
            Assert.IsFalse(MainObjectives.Claim(p, 0)); Assert.AreEqual(70, p.money);
        }
        [Test] public void ExistingBalancesDoNotCompleteResourceQuests()
        {
            var p = new PlayerProfileData { money = 9999, electricity = 9999, mainObjective = MainObjective.Q002 };
            MainObjectives.Advance(p, 5); Assert.IsFalse(p.mainObjectiveReady);
            MainObjectives.RecordEarnings(p, CurrencyKind.Electricity, 1000);
            Assert.AreEqual(0, p.mainObjectiveEarned);
        }
        [Test] public void SpendingNeverSubtractsEarnedProgressAndExcessIsClamped()
        {
            var p = new PlayerProfileData { mainObjective = MainObjective.Q002 };
            MainObjectives.RecordEarnings(p, CurrencyKind.Gold, 150);
            MainObjectives.RecordEarnings(p, CurrencyKind.Gold, -100);
            Assert.AreEqual(150, p.mainObjectiveEarned); Assert.IsFalse(p.mainObjectiveReady);
            MainObjectives.RecordEarnings(p, CurrencyKind.Gold, int.MaxValue);
            Assert.AreEqual(200, p.mainObjectiveEarned); Assert.IsTrue(p.mainObjectiveReady);
            MainObjectives.Advance(p, 5); Assert.AreEqual(MainObjective.Q002, p.mainObjective);
        }
        [Test] public void ElectricityAccumulatesAcrossRoundsAndResetsWhenActivated()
        {
            var p = new PlayerProfileData { mainObjective = MainObjective.Q002, mainObjectiveEarned = 200, mainObjectiveReady = true };
            MainObjectives.RecordEarnings(p, CurrencyKind.Electricity, 100);
            MainObjectives.Claim(p, 0); Assert.AreEqual(MainObjective.Q003, p.mainObjective);
            Assert.AreEqual(0, p.mainObjectiveEarned);
            MainObjectives.RecordEarnings(p, CurrencyKind.Electricity, 60);
            MainObjectives.RecordEarnings(p, CurrencyKind.Gold, 500);
            MainObjectives.RecordEarnings(p, CurrencyKind.Electricity, 40);
            Assert.AreEqual(100, p.mainObjectiveEarned); Assert.IsTrue(p.mainObjectiveReady);
        }
        [Test] public void PreownedLevelTwoReceptionistCompletesFourthQuestImmediately()
        {
            var p = new PlayerProfileData { mainObjective = MainObjective.Q003, mainObjectiveEarned = 100, mainObjectiveReady = true };
            MainObjectives.Claim(p, 2);
            Assert.AreEqual(MainObjective.Q004, p.mainObjective); Assert.IsTrue(p.mainObjectiveReady);
            MainObjectives.Advance(p, 0); Assert.IsTrue(p.mainObjectiveReady);
        }
        [Test] public void LevelOneDoesNotCompleteFourthQuest()
        {
            var p = new PlayerProfileData { mainObjective = MainObjective.Q004 };
            MainObjectives.Advance(p, 1); Assert.IsFalse(p.mainObjectiveReady);
            MainObjectives.Advance(p, 2); Assert.IsTrue(p.mainObjectiveReady);
        }
        [Test] public void FinalRewardEndsOnlyTheFourConfiguredQuests()
        {
            var p = new PlayerProfileData { money = 10, mainObjective = MainObjective.Q004, mainObjectiveReady = true };
            Assert.IsTrue(MainObjectives.Claim(p, 2)); Assert.AreEqual(60, p.money);
            Assert.AreEqual(MainObjective.Completed, p.mainObjective); Assert.IsFalse(p.mainObjectiveReady);
            Assert.IsFalse(MainObjectives.Claim(p, 2)); Assert.IsTrue(p.IsValid());
        }
        [Test] public void OverflowDoesNotConsumeTheClaim()
        {
            var p = new PlayerProfileData { money = int.MaxValue - 49, mainObjectiveReady = true };
            Assert.IsFalse(MainObjectives.Claim(p, 0)); Assert.IsTrue(p.mainObjectiveReady);
            Assert.AreEqual(MainObjective.Q001, p.mainObjective);
        }
        [Test] public void ProgressAndUnclaimedRewardSurviveCopyAndJson()
        {
            var p = new PlayerProfileData { mainObjective = MainObjective.Q003 };
            MainObjectives.RecordEarnings(p, CurrencyKind.Electricity, 70);
            var copy = JsonUtility.FromJson<PlayerProfileData>(JsonUtility.ToJson(p.Copy()));
            Assert.AreEqual(70, copy.mainObjectiveEarned); Assert.IsTrue(copy.IsValid());
            MainObjectives.RecordEarnings(copy, CurrencyKind.Electricity, 30);
            copy = JsonUtility.FromJson<PlayerProfileData>(JsonUtility.ToJson(copy.Copy()));
            Assert.IsTrue(copy.mainObjectiveReady); Assert.AreEqual(MainObjective.Q003, copy.mainObjective);
        }
        [Test] public void FailedDinnerCheckpointDoesNotCountIncomeTwice()
        {
            bool fail = true;
            var p = new PlayerProfileData { mainObjective = MainObjective.Q002, money = 100 };
            var session = new PlayerProfileSession(p, _ => { if (fail) throw new IOException("Test failure"); });
            var result = new PendingDaySettlement { day = 1, totalEarn = 150, totalLoss = 10, netGold = 140 };
            Assert.Throws<IOException>(() => session.BeginDinner(result));
            Assert.AreEqual(0, session.WorkingProfile.mainObjectiveEarned);
            fail = false; session.BeginDinner(result); session.BeginDinner(result);
            Assert.AreEqual(150, session.WorkingProfile.mainObjectiveEarned);
            Assert.AreEqual(240, session.WorkingProfile.money);
        }
        [Test] public void HomeGuideReferencesTheMiniGeneratorAndReceptionist()
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Scene checks run in the isolated main quest validation copy.");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Player_Home.unity");
            var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NeighborhoodView>(true)).Single();
            var so = new SerializedObject(view);
            Assert.IsNotNull(so.FindProperty("miniGenerator").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("receptionistUpgrade").objectReferenceValue);
            var generator = (MiniGeneratorEntrance)so.FindProperty("miniGenerator").objectReferenceValue;
            Assert.IsNotNull(generator.ActionButton);
        }
        [TestCase(540,960)] [TestCase(360,800)]
        public void RewardGlyphsAreInlineClickableAndFitTheHud(int width, int height)
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Render checks run in the isolated main quest validation copy.");
            // EditMode only: render the actual prefab without bootstrapping or touching a player save.
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var hudRoot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/NeighborhoodHUD.prefab"));
            var hud = hudRoot.GetComponent<NeighborhoodHud>();
            var serialized = new SerializedObject(hud);
            var text = (Text)serialized.FindProperty("mainObjectiveText").objectReferenceValue;
            var reward = text.GetComponent<MainQuestRewardText>();
            Assert.IsNotNull(reward); Assert.IsTrue(text.raycastTarget);
            Assert.AreEqual(16, text.fontSize);
            Assert.AreEqual(16, hudRoot.transform.Find("Safe Area/HUD Stack/Objective and Trophy/Objective/Main Objective Heading").GetComponent<Text>().fontSize);
            Assert.IsTrue(hudRoot.GetComponent<Canvas>().pixelPerfect);
            Assert.AreEqual(1.1f, new SerializedObject(reward).FindProperty("completedScale").floatValue, .001f);
            var canvas = hudRoot.GetComponent<Canvas>();
            var camera = new GameObject("Validation Camera").AddComponent<Camera>();
            var target = new RenderTexture(width, height, 24); target.Create();
            camera.targetTexture = target; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f,.11f,.12f); camera.transform.position = new Vector3(0,0,-10);
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            var output = Path.GetFullPath("MainQuestValidation"); Directory.CreateDirectory(output);
            var suffix = "Reward:\u00a050\u00a0Gold";
            foreach (string key in new[] { "q001Text", "q002Text", "q003Text", "q004Text" })
            {
                string line = serialized.FindProperty(key).stringValue;
                if (key == "q002Text") line += " (200/200)";
                if (key == "q003Text") line += " (100/100)";
                text.text = "✓ " + line + "    <color=#FFC740>" + suffix + "</color>";
                bool clicked = false; reward.Show(suffix.Length, true, () => clicked = true);
                Canvas.ForceUpdateCanvases();
                using (var mesh = new VertexHelper())
                {
                    typeof(Text).GetMethod("OnPopulateMesh", BindingFlags.Instance|BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null).Invoke(text, new object[] { mesh });
                    Assert.Greater(mesh.currentVertCount, suffix.Length * 4);
                    // Before/after mesh bounds must have the same center (no left-edge shift).
                    var v = new UIVertex();
                    Vector2 lo = new Vector2(float.MaxValue,float.MaxValue), hi = -lo;
                    int start = mesh.currentVertCount - suffix.Length * 4;
                    for (int i = start; i < mesh.currentVertCount; i += 4)
                    {
                        mesh.PopulateUIVertex(ref v,i); var va = v.position;
                        mesh.PopulateUIVertex(ref v,i+2);
                        if ((va-v.position).sqrMagnitude < .001f) continue;
                        for (int j=i;j<i+4;j++) { mesh.PopulateUIVertex(ref v,j); lo=Vector2.Min(lo,v.position); hi=Vector2.Max(hi,v.position); }
                    }
                    var beforeCenter = (lo+hi)*.5f;
                    Assert.AreEqual(1, text.cachedTextGenerator.lineCount, key + " quest and reward stay on one line");
                    reward.ModifyMesh(mesh);
                    var centeredBounds = (Rect)typeof(MainQuestRewardText).GetField("rewardBounds", BindingFlags.Instance|BindingFlags.NonPublic).GetValue(reward);
                    Assert.Less(Vector2.Distance(beforeCenter,centeredBounds.center), .01f, key + " centered pulse");
                }
                var bounds = (Rect)typeof(MainQuestRewardText).GetField("rewardBounds", BindingFlags.Instance|BindingFlags.NonPublic).GetValue(reward);
                Assert.GreaterOrEqual(bounds.xMin, text.rectTransform.rect.xMin - .1f, key + " left edge");
                Assert.LessOrEqual(bounds.xMax, text.rectTransform.rect.xMax + .1f, key + " right edge");
                Assert.Greater(bounds.width, 70f, key); Assert.Less(bounds.width, text.rectTransform.rect.width + 1, key);
                Assert.GreaterOrEqual(bounds.yMin, text.rectTransform.rect.yMin - 10, key + " bottom");
                var point = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(bounds.center));
                Assert.IsTrue(reward.IsRaycastLocationValid(point, camera), key);
                reward.OnPointerClick(new PointerEventData(null) { position = point, button = PointerEventData.InputButton.Left,
                    pointerPressRaycast = new RaycastResult { module = hudRoot.GetComponent<GraphicRaycaster>() } });
                Assert.IsTrue(clicked, key + " click");
                Assert.IsFalse(reward.IsRaycastLocationValid(point, camera), key + " double claim blocked");
                reward.Show(suffix.Length, true, () => { }); Canvas.ForceUpdateCanvases(); camera.Render();
                var previous = RenderTexture.active; RenderTexture.active = target;
                var image = new Texture2D(width,height,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,width,height),0,0); image.Apply();
                File.WriteAllBytes(Path.Combine(output,key+"_"+width+"x"+height+".png"),image.EncodeToPNG());
                Object.DestroyImmediate(image); RenderTexture.active = previous;
            }
            camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target);
            Object.DestroyImmediate(hudRoot); Object.DestroyImmediate(camera.gameObject);
        }
    }
}

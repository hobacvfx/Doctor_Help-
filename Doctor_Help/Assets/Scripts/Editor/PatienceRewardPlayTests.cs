using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
namespace DoctorHelp.Tests
{
    public sealed class PatienceRewardPlayTests
    {
        private sealed class Ad : IFortuneWheelAd
        {
            public bool IsReady { get; set; } = true;
            internal int calls;
            internal TaskCompletionSource<bool> pending;
            public async Task<bool> ShowAsync(RewardedPlacement placement,CancellationToken token)
            {
                Assert.AreEqual(RewardedPlacement.PatientPatience,placement); calls++;
                pending = new TaskCompletionSource<bool>();
                using (token.Register(()=>pending.TrySetCanceled())) return await pending.Task;
            }
        }
        private static void Set(object instance,string field,object value) => instance.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(instance,value);
        private static T Field<T>(object instance,string field) => (T)instance.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(instance);
        private static void Invoke(object instance,string name) => instance.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(instance,null);
        private static void FocusPreview()
        {
            // Batch-mode has no focused OS window. Simulate foreground without changing runtime pause rules.
            foreach (var fade in Object.FindObjectsByType<SceneTransitionFade>(FindObjectsSortMode.None))
            { Set(fade,"unfocused",false); Set(fade,"paused",false); }
            var loop = Object.FindFirstObjectByType<DailyGameLoop>();
            if (loop != null) { Set(loop,"applicationUnfocused",false); Set(loop,"applicationPaused",false); }
            var spawn = Object.FindFirstObjectByType<PatientSpawnPoint>();
            if (spawn != null) Set(spawn,"unfocused",false);
        }
        [UnityTest] public IEnumerator RealOfficeOfferPausesAndRewardsOnlyCapturedConsultation()
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Use isolated project copy only.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); SessionState.SetBool("DoctorHelp.PlayerHomePreview",true);
            yield return new EnterPlayMode();
            float deadline = Time.realtimeSinceStartup + 40;
            var loop = Object.FindFirstObjectByType<DailyGameLoop>();
            while ((loop == null || loop.Step != DayStep.Preparation || loop.IsTransitioning || Object.FindFirstObjectByType<NeighborhoodHud>() == null) && Time.realtimeSinceStartup < deadline)
            { FocusPreview(); yield return null; loop = Object.FindFirstObjectByType<DailyGameLoop>(); }
            Assert.AreEqual(DayStep.Preparation,loop.Step); Assert.IsFalse(loop.IsTransitioning);
            var profile = PlayerProfileService.Instance; Assert.IsNotNull(profile);
            var data = new PlayerProfileData { money = 20,currentDay = 3,firstDayIntroSeen = true,dartTutorialSeen = true };
            Set(profile,"session",new PlayerProfileSession(data,_=>{}));
            var home = Object.FindFirstObjectByType<SceneGameplayUI>(); Assert.IsNotNull(home); Invoke(home,"OnOpen");
            deadline = Time.realtimeSinceStartup + 40;
            PatientSpawnPoint spawn = null;
            while ((spawn == null || spawn.CurrentPatient == null || !spawn.CurrentPatient.HasArrived || loop.IsTransitioning) && Time.realtimeSinceStartup < deadline)
            { FocusPreview(); yield return null; spawn = Object.FindFirstObjectByType<PatientSpawnPoint>(); }
            Assert.IsNotNull(spawn); Assert.IsNotNull(spawn.CurrentPatient); Assert.IsTrue(spawn.CurrentPatient.HasArrived);
            var patient = spawn.CurrentPatient; patient.IgnoresPatienceTimeout = false;
            var view = Object.FindFirstObjectByType<PatientPatienceView>(); Assert.IsNotNull(view);
            var ad = new Ad(); view.AdOverride = ad;
            Set(patient,"patienceSeconds",25d); yield return new WaitForSecondsRealtime(.08f);
            var so = new SerializedObject(view);
            var offerGo = (GameObject)so.FindProperty("adOffer").objectReferenceValue;
            var button = (Button)so.FindProperty("adButton").objectReferenceValue;
            var countdown = (Text)so.FindProperty("adCountdown").objectReferenceValue;
            var amount = (Text)so.FindProperty("amount").objectReferenceValue;
            var blocker = (GameObject)so.FindProperty("adInputBlocker").objectReferenceValue;
            Assert.IsFalse(offerGo.activeSelf,"Offer hidden above 20 seconds");
            Set(spawn,"paused",true); Set(patient,"patienceSeconds",18d);
            yield return new WaitForSecondsRealtime(.08f);
            Assert.IsTrue(offerGo.activeSelf, $"active={view.isActiveAndEnabled}, ready={patient.CanReceivePatienceReward}, arrived={patient.HasArrived}, running={Field<bool>(patient, "patienceRunning")}, seconds={patient.PatienceSecondsLeft}, alpha={Field<CanvasGroup>(view, "visibility").alpha}, started={Field<PatienceAdOffer>(view, "offer").Started}, remaining={Field<PatienceAdOffer>(view, "offer").Remaining}, depart={spawn.IsDeparting}"); Assert.AreEqual("00:18",countdown.text); Assert.AreEqual("18s",amount.text);
            Assert.IsTrue(button.interactable); Assert.IsNotNull(blocker);
            var dialogue = patient.GetComponent<NpcDialogue>();
            if (dialogue != null) { dialogue.CloseBox(); dialogue.enabled = false; }
            yield return new WaitForSecondsRealtime(.35f); // Appearance finishes before capturing the idle pose.
            foreach (var resolution in new[] { new Vector2Int(540,960),new Vector2Int(360,800) })
            { yield return Capture(view,resolution); }
            var controller=Object.FindFirstObjectByType<DoctorBookController>();Assert.IsNotNull(controller);
            var book=controller.Popup;book.Open();yield return new WaitForSecondsRealtime(.55f);
            var header=book.GetComponentsInChildren<PatientPatienceView>(true).Single();
            var headerSo=new SerializedObject(header);
            var headerAmount=(Text)headerSo.FindProperty("amount").objectReferenceValue;
            var headerCountdown=(Text)headerSo.FindProperty("adCountdown").objectReferenceValue;
            var headerButton=(Button)headerSo.FindProperty("adButton").objectReferenceValue;
            var headerOffer=(GameObject)headerSo.FindProperty("adOffer").objectReferenceValue;
            Assert.AreSame(patient.PatienceOffer,Field<PatienceAdOffer>(view,"offer"));
            Assert.AreSame(patient.PatienceOffer,Field<PatienceAdOffer>(header,"offer"));
            Assert.AreEqual(amount.text,headerAmount.text);Assert.AreEqual(countdown.text,headerCountdown.text);
            Assert.IsTrue(headerOffer.activeSelf);
            Assert.AreEqual(0,Field<CanvasGroup>(view,"visibility").alpha,"Hide world widget behind the book");
            Assert.IsFalse(Field<CanvasGroup>(view,"visibility").blocksRaycasts);
            Assert.AreEqual(1,Field<CanvasGroup>(header,"visibility").alpha);
            foreach(var resolution in new[]{new Vector2Int(540,960),new Vector2Int(360,800)}) yield return Capture(header,resolution,"DoctorBook_");
            // Opening a second view must not double the offer clock's tick rate.
            float beforeRemaining=patient.PatienceOffer.Remaining;float beforePatience=patient.PatienceSecondsLeft;
            Set(spawn,"paused",false);Set(spawn,"unfocused",false);yield return new WaitForSecondsRealtime(.25f);Set(spawn,"paused",true);
            float used=beforePatience-patient.PatienceSecondsLeft;
            Assert.Greater(used,0);Assert.Less(used,.45f);
            Assert.AreEqual(used,beforeRemaining-patient.PatienceOffer.Remaining,.06f,"One model tick with two active views");
            float remaining=patient.PatienceOffer.Remaining;
            book.Close();yield return new WaitForSecondsRealtime(.45f);book.Open();yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(remaining,patient.PatienceOffer.Remaining,.001f,"Reopening never resets the offer window");
            Assert.AreEqual(amount.text,headerAmount.text);Assert.AreEqual(countdown.text,headerCountdown.text);
            float left = patient.PatienceSecondsLeft; double clinic = loop.Clock.ElapsedSeconds;
            headerButton.onClick.Invoke(); button.onClick.Invoke();
            Assert.AreEqual(1,ad.calls); Assert.IsTrue(OfficeRewardedAdPause.Active); Assert.IsTrue(blocker.activeSelf);
            Set(spawn,"paused",false); Set(spawn,"unfocused",false);
            book.Close();yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(OfficeRewardedAdPause.Active,"Closing the popup must not release the scene ad owner's pause");
            Assert.IsTrue(blocker.activeSelf);
            Assert.AreEqual(left,patient.PatienceSecondsLeft,.01f); Assert.AreEqual(clinic,loop.Clock.ElapsedSeconds,.01);
            ad.pending.SetResult(false); yield return new WaitForSecondsRealtime(.08f);
            Assert.IsFalse(OfficeRewardedAdPause.Active); Assert.IsFalse(blocker.activeSelf);
            Assert.LessOrEqual(patient.PatienceSecondsLeft,left); Assert.Greater(patient.PatienceSecondsLeft,left-1);
            Assert.IsTrue(offerGo.activeSelf,"Closed without reward leaves the original window usable");
            Set(spawn,"paused",true); left = patient.PatienceSecondsLeft;
            book.Open();yield return new WaitForSecondsRealtime(.5f);
            headerButton.onClick.Invoke(); Assert.AreEqual(2,ad.calls); ad.pending.SetResult(true);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(left+40,patient.PatienceSecondsLeft,.01f); Assert.IsFalse(offerGo.activeSelf);
            Assert.IsFalse(headerOffer.activeSelf);Assert.AreEqual(amount.text,headerAmount.text);
            Assert.AreEqual((Image)headerSo.FindProperty("moodIcon").objectReferenceValue != null,true);
            book.Close();yield return new WaitForSecondsRealtime(.45f);
            Assert.IsFalse(OfficeRewardedAdPause.Active); Assert.AreEqual(20,profile.Money,"Patience reward does not credit currency/other placements");
            Assert.IsFalse(patient.TryAddRewardedPatience());
            var moodImage=(Image)so.FindProperty("moodIcon").objectReferenceValue;
            var fillImage=(Image)so.FindProperty("fill").objectReferenceValue;
            var bar=(RectTransform)so.FindProperty("barMotion").objectReferenceValue;
            foreach(var state in new[] { (seconds:31d,face:"happyFace",color:"happyColor"),(seconds:30d,face:"neutralFace",color:"neutralColor"),(seconds:14d,face:"angryFace",color:"angryColor") })
            {
                Set(patient,"patienceSeconds",state.seconds);yield return new WaitForSecondsRealtime(.12f);
                Assert.AreEqual(so.FindProperty(state.face).objectReferenceValue,moodImage.sprite);
                Assert.AreEqual(so.FindProperty(state.color).colorValue,fillImage.color);
                Assert.GreaterOrEqual(Field<float>(view,"shakeElapsed"),0,"A mood crossing starts the one-second shake");
                yield return new WaitForSecondsRealtime(1.05f);
                Assert.Less(Field<float>(view,"shakeElapsed"),0);Assert.Less(Vector2.Distance(Vector2.zero,bar.anchoredPosition),.001f,"Shake returns to authored pose");
                if(state.seconds==14) yield return Capture(view,new Vector2Int(540,960));
            }
            // Reuse the same prefab for a new consultation, then invalidate it while the ad is open.
            patient.Initialize(patient.Profile,patient.Definition); patient.BeginPatience();
            Set(patient,"patienceSeconds",18d); yield return new WaitForSecondsRealtime(.08f);
            Assert.IsTrue(offerGo.activeSelf); button.onClick.Invoke(); Assert.AreEqual(3,ad.calls);
            patient.Initialize(patient.Profile,patient.Definition); patient.BeginPatience();
            Set(patient,"patienceSeconds",30d); ad.pending.SetResult(true);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(30,patient.PatienceSecondsLeft,.01f,"Stale callback cannot reward reused consultation");
            // Cancel the view during an in-flight ad and verify the pause/input blocker are released.
            Set(patient,"patienceSeconds",18d); yield return new WaitForSecondsRealtime(.08f);
            button.onClick.Invoke(); Assert.IsTrue(OfficeRewardedAdPause.Active);
            view.enabled = false; yield return null;
            Assert.IsFalse(OfficeRewardedAdPause.Active); Assert.IsFalse(blocker.activeSelf);
            Assert.IsFalse(offerGo.activeSelf,"Disabled widget cannot leave a clickable ad offer");
            Assert.AreEqual(18,patient.PatienceSecondsLeft,.01f);
            view.enabled = true; yield return new WaitForSecondsRealtime(.08f);
            Assert.IsTrue(offerGo.activeSelf); button.onClick.Invoke();
            Assert.IsTrue(OfficeRewardedAdPause.Active);
            ad.pending.SetResult(false); yield return new WaitForSecondsRealtime(.08f);
            Assert.IsFalse(OfficeRewardedAdPause.Active); Assert.IsFalse(blocker.activeSelf);
            Assert.AreEqual(18,patient.PatienceSecondsLeft,.01f);
            yield return new ExitPlayMode(); SessionState.EraseBool("DoctorHelp.PlayerHomePreview");
        }
        private static IEnumerator Capture(PatientPatienceView view,Vector2Int resolution,string prefix="Office_")
        {
            var camera = Field<Camera>(view,"worldCamera"); var target = new RenderTexture(resolution.x,resolution.y,24); target.Create();
            var previous = camera.targetTexture; int oldMask = camera.cullingMask;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
            camera.targetTexture = target; camera.cullingMask |= 1<<5;
            foreach (var canvas in canvases) { canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera; canvas.planeDistance=1f; }
            yield return new WaitForSecondsRealtime(.08f); Canvas.ForceUpdateCanvases(); camera.Render();
            // Camera rendering can resolve canvas dimensions after LateUpdate; update against that final layout.
            Canvas.ForceUpdateCanvases(); Invoke(view,"LateUpdate"); camera.Render();
            string directory=Path.GetFullPath("PatienceValidation"); Directory.CreateDirectory(directory);
            var active=RenderTexture.active; RenderTexture.active=target;
            var image=new Texture2D(resolution.x,resolution.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,resolution.x,resolution.y),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(directory,prefix+(Field<PatienceAdOffer>(view,"offer").Consumed ? "RedMood" : "Offer")+"_"+resolution.x+"x"+resolution.y+".png"),image.EncodeToPNG());
            RenderTexture.active=active; Object.Destroy(image);
            var parent = Field<RectTransform>(view,"parentRect"); var widget = Field<RectTransform>(view,"widget");
            File.WriteAllText(Path.Combine(directory,"Layout_"+resolution.x+".txt"),
                $"parent={parent.rect}, widget={widget.localPosition}, scale={widget.localScale}, camera={camera.pixelRect}, canvas={view.GetComponentInParent<Canvas>().rootCanvas.pixelRect}");
            var corners = new Vector3[4]; Field<Text>(view,"adCountdown").rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var screen=RectTransformUtility.WorldToScreenPoint(camera,corner);
                Assert.GreaterOrEqual(screen.y,0,"Offer timer inside screen");
                Assert.LessOrEqual(screen.y,resolution.y,"Offer timer below screen top");
            }
            foreach(var canvas in canvases) { canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.worldCamera=null; }
            camera.targetTexture=previous;camera.cullingMask=oldMask;target.Release();Object.Destroy(target);yield return null;
        }
    }
}

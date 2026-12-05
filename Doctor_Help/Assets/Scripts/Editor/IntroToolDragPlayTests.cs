using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoctorHelp.Tests
{
    public sealed class IntroToolDragPlayTests
    {
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, Private).GetValue(o);
        static void Set(object o, string f, object v) => o.GetType().GetField(f, Private).SetValue(o, v);
        static void Call(object o, string m, params object[] args) => o.GetType().GetMethod(m, Private).Invoke(o, args);
        static void Focus()
        {
            foreach (var fade in Object.FindObjectsByType<SceneTransitionFade>(FindObjectsSortMode.None))
            { Set(fade,"unfocused",false); Set(fade,"paused",false); }
            var loop = Object.FindFirstObjectByType<DailyGameLoop>();
            if (loop != null) { Set(loop,"applicationUnfocused",false); Set(loop,"applicationPaused",false); }
            var spawn = Object.FindFirstObjectByType<PatientSpawnPoint>();
            if (spawn != null) Set(spawn,"unfocused",false);
        }
        [UnityTest]
        public IEnumerator DayOneTailAndBothToolGesturesWithRealSceneConsumers()
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Isolated project/private save only.");
            SetPortraitView();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool("DoctorHelp.PlayerHomePreview",true);
            yield return new EnterPlayMode();
            var loop = Object.FindFirstObjectByType<DailyGameLoop>();
            float until = Time.realtimeSinceStartup+45;
            while ((loop == null || loop.Step != DayStep.Preparation || loop.IsTransitioning || Object.FindFirstObjectByType<NeighborhoodHud>() == null) && Time.realtimeSinceStartup < until)
            { Focus(); yield return null; loop = Object.FindFirstObjectByType<DailyGameLoop>(); }
            Assert.IsNotNull(loop); Assert.AreEqual(DayStep.Preparation, loop.Step);
            var profile = PlayerProfileService.Instance;
            Set(profile,"session",new PlayerProfileSession(new PlayerProfileData { money=20, currentDay=3, firstDayIntroSeen=true, dartTutorialSeen=true },_=>{}));
            var player = Object.FindFirstObjectByType<PlayerHomeMovement>(); Assert.IsNotNull(player);
            var intro = Object.FindFirstObjectByType<FirstDayIntro>(); Assert.IsNotNull(intro);
            var spawnPosition = player.transform.position;
            Get<PlayerHomeCrowd>(intro,"crowd").Suppressed=true;
            player.BeginAutomaticWalk();
            player.PlaceAtEntrance(Get<Transform>(intro,"receptionSpot").position);
            var wife=Get<PlayerHomeCrowd>(intro,"crowd").CurrentReceptionist;
            Get<PlayerHomeCameraFollow>(intro,"cameraFollow").BeginTutorialFocus(wife!=null ? (player.transform.position+wife.transform.position)*.5f : player.transform.position,.01f);
            yield return new WaitForSecondsRealtime(.2f);
            var speaker = player.GetComponent<NpcDialogue>(); Assert.IsNotNull(speaker.HeadRenderer);
            var bubble = player.transform.Find("All/ChatBox"); var oldParent = bubble.parent;
            var originalPosition = bubble.localPosition; var originalRotation = bubble.localRotation; var originalScale = bubble.localScale;
            var rootRotation = player.transform.rotation;
            var mount = new PlayerCutsceneBubble();
            Directory.CreateDirectory("IntroToolDragValidation");
            foreach (var resolution in new[]{new Vector2Int(540,960),new Vector2Int(360,800)})
            foreach (float facing in new[] {0f,180f})
            {
                SetPortraitView(resolution.x,resolution.y);
                player.transform.rotation = Quaternion.Euler(0,facing,0);
                mount.Mount(player.transform,"Test day-one bubble",2.4f,40,anchorToHead:true);
                speaker.SpeakFor("Darling, today is the first day our clinic opens.",10,worldLift:3);
                yield return new WaitForSecondsRealtime(.8f);
                Call(speaker,"LateUpdate");
                var layout = Get<DialogueBubbleLayout>(speaker,"layout");
                var offset = Get<Vector2>(layout,"tailOffset");
                var tip = bubble.TransformPoint(new Vector3(offset.x,offset.y,0));
                var head = speaker.HeadRenderer.bounds;
                Assert.AreEqual(head.center.x,tip.x,.03f,$"Tail must follow head; head={head}, tip={tip}, box={bubble.position}, rot={bubble.rotation.eulerAngles}, scale={bubble.lossyScale}, custom={Get<float?>(speaker,"customHold")}, flag={speaker.AnchorScriptedTailToHead}");
                Assert.AreEqual(head.max.y+.15f,tip.y,.03f,"Legacy worldLift must not float the anchored tail above the player");
                Assert.IsTrue(bubble.right.x > 0,"Text stays readable when player faces left");
                until=Time.realtimeSinceStartup+5;
                while(!speaker.IsHolding && Time.realtimeSinceStartup<until)yield return null;
                Assert.IsTrue(speaker.IsHolding);
                yield return CaptureBubble(speaker,bubble,(int)facing,resolution);
                mount.Restore(); yield return null;
                Assert.AreEqual(oldParent,bubble.parent); Assert.AreEqual(originalPosition,bubble.localPosition);
                Assert.AreEqual(originalRotation,bubble.localRotation); Assert.AreEqual(originalScale,bubble.localScale);
                Assert.IsFalse(speaker.AnchorScriptedTailToHead);
            }
            player.transform.rotation=rootRotation; player.PlaceAtEntrance(spawnPosition); player.EndAutomaticWalk();
            var home = Object.FindFirstObjectByType<SceneGameplayUI>(); Call(home,"OnOpen");
            until=Time.realtimeSinceStartup+45; PatientSpawnPoint patients=null;
            while ((patients==null || patients.CurrentPatient==null || !patients.CurrentPatient.HasArrived || loop.IsTransitioning) && Time.realtimeSinceStartup<until)
            { Focus(); yield return null; patients=Object.FindFirstObjectByType<PatientSpawnPoint>(); }
            Assert.IsNotNull(patients?.CurrentPatient); Assert.IsTrue(patients.CurrentPatient.HasArrived);
            var patient=patients.CurrentPatient; patient.IgnoresPatienceTimeout=true;
            var selection=Object.FindFirstObjectByType<ExaminationToolSelection>(); Assert.IsNotNull(selection);
            selection.enabled=false; selection.SetAvailable(true);
            Assert.IsNotNull(Get<SpriteRenderer>(selection,"dragPreview"),"Drag preview belongs to the scene before Play");
            var camera=selection.TargetCamera;
            Vector2 target=camera.WorldToScreenPoint(patient.Heart.position);
            var heartbeat=Object.FindFirstObjectByType<HeartbeatExamination>();
            Set(heartbeat,"applicationUnfocused",false); Set(heartbeat,"applicationPaused",false);
            var thermometer=Object.FindFirstObjectByType<ThermometerExamination>();
            int cases=0;
            foreach(var kind in new[]{ExaminationToolKind.Xray,ExaminationToolKind.Thermometer,ExaminationToolKind.Stethoscope})
            {
                var tool=selection.GetTool(kind); Assert.IsNotNull(tool);
                Vector2 source=camera.WorldToScreenPoint(tool.HitArea.bounds.center);
                selection.ClearSelection(); selection.ProcessPointer(false,source,-1);
                selection.ProcessPointer(true,source,-1);
                Assert.AreEqual(kind,selection.Selected.Kind); Assert.IsFalse(selection.IsUsingTool,"Pressing a tool alone must not use it");
                selection.ProcessPointer(true,source+Vector2.one*2,-1); Assert.IsFalse(selection.IsUsingTool,"Touch jitter is not a drag");
                var empty=(Vector2)camera.WorldToScreenPoint(patient.Heart.position+Vector3.left*10);
                selection.ProcessPointer(true,empty,-1);Assert.IsFalse(selection.IsUsingTool,"Dragging outside patient only previews the tool");
                Assert.IsTrue(Get<SpriteRenderer>(selection,"dragPreview").gameObject.activeSelf);
                selection.ProcessPointer(true,target,-1); Assert.IsTrue(selection.IsUsingTool,"Direct drag to patient");
                Assert.IsFalse(Get<SpriteRenderer>(selection,"dragPreview").gameObject.activeSelf,"Real examination visual replaces preview");
                yield return new WaitForSecondsRealtime(.12f);
                if(kind==ExaminationToolKind.Thermometer) Assert.IsTrue(Get<bool>(thermometer,"measuring"));
                if(kind==ExaminationToolKind.Stethoscope) Assert.IsTrue(Get<bool>(heartbeat,"listening"));
                if(kind==ExaminationToolKind.Xray) Assert.IsTrue(selection.IsUsingXray);
                selection.ProcessPointer(false,target,-1); Assert.IsFalse(selection.IsUsingTool);
                yield return new WaitForSecondsRealtime(.08f);
                if(kind==ExaminationToolKind.Thermometer) Assert.IsFalse(Get<bool>(thermometer,"measuring"));
                if(kind==ExaminationToolKind.Stethoscope) Assert.IsFalse(Get<bool>(heartbeat,"listening"));
                // Legacy flow: the first tap selects; a separate press on the NPC starts use.
                selection.ClearSelection(); selection.ProcessPointer(false,source,-1); selection.ProcessPointer(true,source,-1); selection.ProcessPointer(false,source,-1);
                selection.ProcessPointer(true,target,-1); Assert.IsTrue(selection.IsUsingTool,"Legacy select then hold remains available");
                selection.ProcessPointer(false,target,-1);
                // Dragging an already selected tool must recover from the old tap-to-deselect rule.
                selection.ProcessPointer(true,source,17); Assert.IsNull(selection.Selected);
                selection.ProcessPointer(true,target,17); Assert.AreEqual(kind,selection.Selected.Kind); Assert.IsTrue(selection.IsUsingTool);
                selection.ProcessPointer(true,target,18); Assert.IsFalse(selection.IsUsingTool,"Other finger cannot inherit the gesture");
                selection.ProcessPointer(false,target,18);
                // Focus loss stops a direct drag; regaining focus with a finger down doesn't resume it.
                selection.ProcessPointer(true,source,17); selection.ProcessPointer(true,target,17);
                Call(selection,"OnApplicationFocus",false); selection.ProcessPointer(true,target,17); Assert.IsFalse(selection.IsUsingTool);
                Call(selection,"OnApplicationFocus",true); selection.ProcessPointer(true,target,17); Assert.IsFalse(selection.IsUsingTool);
                selection.ProcessPointer(false,target,17);
                // Leaving examination cannot carry a held finger into the next state.
                selection.ClearSelection(); selection.ProcessPointer(true,source,-1); selection.ProcessPointer(true,target,-1);
                selection.SetAvailable(false); selection.ProcessPointer(true,target,-1); Assert.IsFalse(selection.IsUsingTool); Assert.IsNull(selection.Selected);
                selection.SetAvailable(true); selection.ProcessPointer(false,target,-1); cases+=7;
            }
            // A pointer beginning on UI remains ineligible when dragged over the patient.
            var ui=new GameObject("UI gesture blocker",typeof(Canvas),typeof(GraphicRaycaster)); ui.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var image=new GameObject("Block",typeof(RectTransform),typeof(Image));image.transform.SetParent(ui.transform,false);
            var rect=(RectTransform)image.transform;rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=Vector2.zero;rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(100,100);
            Canvas.ForceUpdateCanvases(); yield return new WaitForSecondsRealtime(.08f);
            Assert.IsNotNull(UnityEngine.EventSystems.EventSystem.current,"Scene needs an EventSystem");
            var uiPoint=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            Assert.IsTrue((bool)selection.GetType().GetMethod("IsOverUI",Private).Invoke(selection,new object[]{uiPoint}),"UI test precondition: graphic must be raycastable");
            var steth=selection.GetTool(ExaminationToolKind.Stethoscope);Vector2 toolPoint=camera.WorldToScreenPoint(steth.HitArea.bounds.center);
            selection.ProcessPointer(false,toolPoint,-1);selection.ProcessPointer(true,toolPoint,-1);selection.ProcessPointer(false,toolPoint,-1);
            selection.ProcessPointer(true,uiPoint,-1);selection.ProcessPointer(true,target,-1);Assert.IsFalse(selection.IsUsingTool);cases++;
            Object.Destroy(ui); selection.ProcessPointer(false,target,-1);
            File.WriteAllText("IntroToolDragValidation/Result.txt",$"PASS: {cases} gesture scenarios across 3 real Office tools plus native thermometer/heartbeat consumers; day-one tail on both facing directions, readable text and restoration. Isolated Play Mode/private save. No Android hardware test.");
            yield return new ExitPlayMode(); SessionState.EraseBool("DoctorHelp.PlayerHomePreview");
        }
        static void SetPortraitView(int width=540,int height=960)
        {
            var asm=typeof(UnityEditor.Editor).Assembly;var sizesType=asm.GetType("UnityEditor.GameViewSizes");
            var sizes=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
            var method=sizesType.GetMethod("GetGroup");var group=method.Invoke(sizes,new[]{System.Enum.ToObject(method.GetParameters()[0].ParameterType,0)});
            var ctor=asm.GetType("UnityEditor.GameViewSize").GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).First(x=>x.GetParameters().Length==4);
            var size=ctor.Invoke(new[]{System.Enum.ToObject(ctor.GetParameters()[0].ParameterType,1),(object)width,height,"Intro tool drag preview"});
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});int count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
            var type=asm.GetType("UnityEditor.GameView");var game=EditorWindow.GetWindow(type);type.GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(game,count-1);
        }
        static IEnumerator CaptureBubble(NpcDialogue speaker,Transform bubble,int facing,Vector2Int resolution)
        {
            var camera=Camera.main;
            var rt=new RenderTexture(resolution.x,resolution.y,24);rt.Create();camera.targetTexture=rt;
            yield return new WaitForSecondsRealtime(.15f);
            Call(speaker,"LateUpdate");
            var sr=bubble.GetComponent<SpriteRenderer>();
            File.WriteAllText($"IntroToolDragValidation/PlayerTail_{facing}_{resolution.x}x{resolution.y}.txt",$"showing={speaker.IsShowing}, text={speaker.Text.text}, active={bubble.gameObject.activeInHierarchy}, enabled={sr.enabled}, forcedOff={sr.forceRenderingOff}, camera={camera.transform.position}, bubble={sr.bounds}, head={speaker.HeadRenderer.bounds}, screen={camera.WorldToScreenPoint(bubble.position)}, scale={bubble.lossyScale}");
            camera.Render(); var previous=RenderTexture.active;RenderTexture.active=rt;
            var image=new Texture2D(resolution.x,resolution.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,resolution.x,resolution.y),0,0);image.Apply();
            File.WriteAllBytes($"IntroToolDragValidation/PlayerTail_{facing}_{resolution.x}x{resolution.y}.png",image.EncodeToPNG());Object.Destroy(image);
            RenderTexture.active=previous;camera.targetTexture=null;rt.Release();Object.Destroy(rt);
        }
    }
}

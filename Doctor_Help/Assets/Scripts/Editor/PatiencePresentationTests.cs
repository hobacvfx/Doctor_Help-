using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
namespace DoctorHelp.Tests
{
    public sealed class PatiencePresentationTests
    {
        [TestCase(30.01f,0)] [TestCase(30f,1)] [TestCase(15f,1)] [TestCase(14.99f,2)] [TestCase(0f,2)]
        public void MoodUsesActualSecondsAtExactBoundaries(float seconds,int mood) => Assert.AreEqual(mood,PatientPatienceView.MoodForSeconds(seconds));
        private static PatienceOfferMotion NewMotion()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/PatienceTimeBonusButton.prefab"));
            var motion=root.GetComponent<PatienceOfferMotion>();motion.SetVisible(false,true);return motion;
        }
        [Test] public void NestedButtonPrefabAndColorMaterialAreWired()
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Resources/UI/PatientPatience.prefab");
            try
            {
                var so=new SerializedObject(root.GetComponent<PatientPatienceView>());
                var offer=(GameObject)so.FindProperty("adOffer").objectReferenceValue;
                Assert.AreEqual("Assets/Resources/UI/PatienceTimeBonusButton.prefab",AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(offer)));
                Assert.IsNotNull(offer.GetComponent<PatienceOfferMotion>());Assert.IsNotNull(so.FindProperty("barMotion").objectReferenceValue);
                Assert.AreEqual(1f,so.FindProperty("shakeSeconds").floatValue,.001f);
                Assert.AreNotEqual(so.FindProperty("happyFace").objectReferenceValue,so.FindProperty("neutralFace").objectReferenceValue);
                Assert.AreNotEqual(so.FindProperty("neutralFace").objectReferenceValue,so.FindProperty("angryFace").objectReferenceValue);
                var fill=(UnityEngine.UI.Image)so.FindProperty("fill").objectReferenceValue;
                Assert.AreEqual("DoctorHelp/UI/PatienceFillTint",fill.material.shader.name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        [Test] public void ShowAndHideFinishInPointThreeSecondsWithSquashAndOverlap()
        {
            var motion=NewMotion();
            try
            {
                motion.SetVisible(true);motion.Advance(.15f);
                Assert.AreEqual(PatienceOfferMotion.MotionPhase.Appearing,motion.Phase);
                Assert.AreNotEqual(motion.AnimatedTransform.localScale.x,motion.AnimatedTransform.localScale.y);
                Assert.Greater(motion.AnimatedTransform.localScale.y,1,"Spring overshoots then settles");
                motion.Advance(.15f);Assert.AreEqual(PatienceOfferMotion.MotionPhase.Idle,motion.Phase);
                Assert.Less(Vector3.Distance(Vector3.one,motion.AnimatedTransform.localScale),.001f);
                motion.SetVisible(false);motion.Advance(.2f);Assert.IsTrue(motion.gameObject.activeSelf);
                motion.SetVisible(false);motion.Advance(.11f);Assert.IsFalse(motion.gameObject.activeSelf,"Repeated refresh does not restart hide");
            }
            finally { Object.DestroyImmediate(motion.gameObject); }
        }
        [Test] public void IdlePulseIsOneToOnePointZeroSixAndHopsEveryTwoSeconds()
        {
            var motion=NewMotion();
            try
            {
                motion.SetVisible(true,true);
                for(int i=0;i<9;i++) { motion.Advance(.2f);var scale=motion.AnimatedTransform.localScale;Assert.GreaterOrEqual(scale.x,1);Assert.LessOrEqual(scale.x,1.061f);Assert.AreEqual(scale.x,scale.y,.001f); }
                motion.Advance(.4f);Assert.Greater(motion.AnimatedTransform.anchoredPosition.y,1,"First hop after two seconds");
                Assert.AreNotEqual(motion.AnimatedTransform.localScale.x,motion.AnimatedTransform.localScale.y);
                motion.Advance(.3f);Assert.AreEqual(0,motion.AnimatedTransform.anchoredPosition.y,.001f);
                motion.Advance(1.7f);Assert.Greater(motion.AnimatedTransform.anchoredPosition.y,1,"Second hop after four seconds");
            }
            finally { Object.DestroyImmediate(motion.gameObject); }
        }
        [Test] public void AnimationPreservesEditedRootPoseAndInterruptsCleanly()
        {
            var motion=NewMotion();var root=(RectTransform)motion.transform;
            try
            {
                root.anchoredPosition=new Vector2(37,91);root.localScale=new Vector3(1.2f,.9f,1);
                motion.SetVisible(true);motion.Advance(.1f);motion.SetVisible(false);motion.Advance(.1f);
                motion.SetVisible(true);motion.Advance(.31f);motion.Advance(2.2f);
                Assert.AreEqual(new Vector2(37,91),root.anchoredPosition);Assert.AreEqual(new Vector3(1.2f,.9f,1),root.localScale);
                motion.SetVisible(false,true);Assert.IsFalse(motion.gameObject.activeSelf);
                Assert.Less(Vector3.Distance(Vector3.one,motion.AnimatedTransform.localScale),.001f);
            }
            finally { Object.DestroyImmediate(motion.gameObject); }
        }
        [Test] public void RenderMotionPreview()
        {
            if(!Application.dataPath.Contains("DoctorHelp-MainQuests-")) Assert.Ignore("Render in isolated project only.");
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var camera=new GameObject("Motion preview camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);
            camera.backgroundColor=new Color(.10f,.12f,.13f);camera.clearFlags=CameraClearFlags.SolidColor;camera.cullingMask=~0;
            var target=new RenderTexture(320,200,24);target.Create();camera.targetTexture=target;
            var canvas=new GameObject("Motion preview",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer=5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;canvas.pixelPerfect=true;
            var motion=NewMotion();motion.transform.SetParent(canvas.transform,false);((RectTransform)motion.transform).anchoredPosition=Vector2.zero;
            string directory=System.IO.Path.GetFullPath("PatienceMotionPreview");System.IO.Directory.CreateDirectory(directory);
            try
            {
                motion.SetVisible(true);
                for(int frame=0;frame<=96;frame++)
                {
                    if(frame==87) motion.SetVisible(false);
                    motion.Advance(1f/30);Canvas.ForceUpdateCanvases();camera.Render();
                    var previous=RenderTexture.active;RenderTexture.active=target;
                    var image=new Texture2D(320,200,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,320,200),0,0);image.Apply();
                    if(frame==40)
                    {
                        var pixels=image.GetPixels32();var background=pixels[0];int distinct=0;
                        foreach(var pixel in pixels) if(Mathf.Abs(pixel.r-background.r)+Mathf.Abs(pixel.g-background.g)+Mathf.Abs(pixel.b-background.b)>40) distinct++;
                        Assert.Greater(distinct,100,"Preview must contain the rendered button");
                    }
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory,$"Motion_{frame:000}.png"),image.EncodeToPNG());
                    Object.DestroyImmediate(image);RenderTexture.active=previous;
                }
                Assert.AreEqual(PatienceOfferMotion.MotionPhase.Hidden,motion.Phase);
            }
            finally { Object.DestroyImmediate(motion.gameObject);Object.DestroyImmediate(canvas.gameObject);camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(camera.gameObject); }
        }
    }
}

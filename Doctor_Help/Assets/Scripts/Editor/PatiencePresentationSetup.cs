using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
namespace DoctorHelp.Editor
{
    public static class PatiencePresentationSetup
    {
        public const string ButtonPath = "Assets/Resources/UI/PatienceTimeBonusButton.prefab";
        private static Sprite Face(string name)
        {
            string path="Assets/Art/UI/PatientPatience/"+name+".png";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite; importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=100; importer.alphaIsTransparency=true; importer.mipmapEnabled=false;
            importer.maxTextureSize=128; importer.wrapMode=TextureWrapMode.Clamp;
            foreach(string platform in new[]{"Android","iPhone"}) importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name=platform,overridden=true,maxTextureSize=128,format=TextureImporterFormat.ASTC_4x4 });
            importer.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        private static RectTransform Container(string name,Transform parent,Vector2 size)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer=5;rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=size;return rect;
        }
        private static void Bind(SerializedObject so,string field,Object target)=>so.FindProperty(field).objectReferenceValue=target;
        [MenuItem("Tools/Doctor Help/UI/Upgrade Patience Animation and Moods")]
        public static void Upgrade()
        {
            var green=Face("PatienceHappyGreen");var yellow=Face("PatienceNeutralYellow");var red=Face("PatienceAngryRed");
            const string shaderPath="Assets/Art/UI/PatientPatience/PatienceFillTint.shader";
            AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
            const string materialPath="Assets/Art/UI/PatientPatience/PatienceFillTint.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null) { material=new Material(AssetDatabase.LoadAssetAtPath<Shader>(shaderPath));AssetDatabase.CreateAsset(material,materialPath); }
            const string path="Assets/Resources/UI/PatientPatience.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view=root.GetComponent<PatientPatienceView>();var so=new SerializedObject(view);
                var oldOffer=(GameObject)so.FindProperty("adOffer").objectReferenceValue;
                if(AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPath)==null)
                {
                    oldOffer.name="PatienceTimeBonusButton";
                    var rect=oldOffer.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(142,110);
                    var children=oldOffer.transform.Cast<Transform>().ToArray();
                    var motion=Container("Motion",rect,rect.sizeDelta);
                    foreach(var child in children) child.SetParent(motion,false);
                    var group=oldOffer.AddComponent<CanvasGroup>();group.interactable=group.blocksRaycasts=false;
                    var animation=oldOffer.AddComponent<PatienceOfferMotion>();var animationSo=new SerializedObject(animation);
                    Bind(animationSo,"motion",motion);Bind(animationSo,"interaction",group);animationSo.ApplyModifiedPropertiesWithoutUndo();
                    oldOffer.SetActive(true);
                    PrefabUtility.SaveAsPrefabAsset(oldOffer,ButtonPath);
                }
                Object.DestroyImmediate(oldOffer);
                var offer=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPath),root.transform);
                offer.SetActive(false);so.Update();
                Bind(so,"adOffer",offer);Bind(so,"adMotion",offer.GetComponent<PatienceOfferMotion>());
                Bind(so,"adButton",offer.GetComponentInChildren<Button>(true));Bind(so,"adCountdown",offer.GetComponentInChildren<Text>(true));
                var bar=so.FindProperty("barMotion").objectReferenceValue as RectTransform;
                if(bar==null)
                {
                    var children=root.transform.Cast<Transform>().Where(t=>t!=offer.transform).ToArray();
                    bar=Container("Patience Bar Motion",root.transform,root.GetComponent<RectTransform>().sizeDelta);
                    bar.SetAsFirstSibling();foreach(var child in children) child.SetParent(bar,false);
                }
                Bind(so,"barMotion",bar);Bind(so,"happyFace",green);Bind(so,"neutralFace",yellow);Bind(so,"angryFace",red);
                so.FindProperty("happyColor").colorValue=new Color(.42f,.68f,.34f);
                so.FindProperty("neutralColor").colorValue=new Color(1f,.77f,.22f);
                so.FindProperty("angryColor").colorValue=new Color(.88f,.26f,.22f);
                so.FindProperty("shakeSeconds").floatValue=1;so.FindProperty("shakeDistance").floatValue=4;
                so.ApplyModifiedPropertiesWithoutUndo();
                ((Image)so.FindProperty("fill").objectReferenceValue).material=material;
                ((Image)so.FindProperty("moodIcon").objectReferenceValue).sprite=green;
                ((Image)so.FindProperty("fill").objectReferenceValue).color=so.FindProperty("happyColor").colorValue;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();Debug.Log("[Patience] Nested editable time-bonus prefab, squash/stretch motion and three timed moods authored.");
        }
    }
}

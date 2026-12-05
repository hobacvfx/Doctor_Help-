using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
namespace DoctorHelp.Editor
{
    public static class PatienceUiSetup
    {
        private const string Art = "Assets/Art/UI/PatientPatience/";
        private static Sprite Sprite(string name, Vector4 border = default)
        {
            string path = Art + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100; importer.spriteBorder = border; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = name.Contains("Track") || name.Contains("Fill") ? 512 : name.Contains("Button") ? 256 : 128;
            foreach (string platform in new[] { "Android", "iPhone" })
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = platform, overridden = true,
                    maxTextureSize = importer.maxTextureSize, format = TextureImporterFormat.ASTC_4x4 });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static Image Image(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite)
        {
            var image = Rect(name,parent,position,size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.raycastTarget = false; return image;
        }
        private static Text Text(string name, Transform parent, Vector2 position, Vector2 size, Font font, int fontSize, string content)
        {
            var text = Rect(name,parent,position,size).gameObject.AddComponent<Text>();
            text.font = font; text.fontSize = fontSize; text.text = content; text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1,.92f,.76f); text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
        private static void Set(SerializedObject so, string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
        [MenuItem("Tools/Doctor Help/UI/Build Patient Patience and Rewarded Offer")]
        public static void Build()
        {
            var track = Sprite("PatienceTrack",new Vector4(52,14,52,14));
            var fill = Sprite("PatienceFill"); var face = Sprite("PatienceSmile");
            var buttonSprite = Sprite("PatienceAdButton",new Vector4(44,28,44,28));
            var tv = Sprite("PatienceTv"); var bonus = Sprite("PatienceTimeBonus");
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/UI/Newspaper/Fonts/OldStandardTT-Bold.ttf");
            const string prefabPath = "Assets/Resources/UI/PatientPatience.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var view = root.GetComponent<PatientPatienceView>();
                var rect = root.GetComponent<RectTransform>(); rect.sizeDelta = new Vector2(320,56);
                rect.localScale = Vector3.one;
                foreach (Transform child in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                var trackImage = Image("Patience brass track",rect,new Vector2(16,0),new Vector2(284,44),track);
                trackImage.type = UnityEngine.UI.Image.Type.Sliced; trackImage.pixelsPerUnitMultiplier = 2.5f;
                var fillImage = Image("Patience fill",rect,new Vector2(16,0),new Vector2(264,30),fill);
                fillImage.type = UnityEngine.UI.Image.Type.Filled; fillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImage.fillOrigin = 0;
                var smile = Image("Patience smile",rect,new Vector2(-132,0),new Vector2(56,56),face); smile.preserveAspect = true;
                var amount = Text("Patience seconds",rect,new Vector2(16,0),new Vector2(240,36),font,24,"45s");
                var offer = Rect("Rewarded +40 seconds",rect,new Vector2(20,66),new Vector2(142,52));
                var background = Image("Raised teal button",offer,Vector2.zero,new Vector2(142,52),buttonSprite);
                background.raycastTarget = true; background.type = UnityEngine.UI.Image.Type.Sliced; background.pixelsPerUnitMultiplier = 2.5f;
                var button = background.gameObject.AddComponent<Button>(); button.targetGraphic = background;
                var colors = button.colors; colors.pressedColor = new Color(.75f,.75f,.75f); colors.disabledColor = new Color(.65f,.65f,.65f,.8f); button.colors = colors;
                var tvImage = Image("TV Play",background.transform,new Vector2(-40,0),new Vector2(36,36),tv); tvImage.preserveAspect = true;
                var bonusImage = Image("Integrated +40s and tilted watch",background.transform,new Vector2(24,0),new Vector2(72,52),bonus); bonusImage.preserveAspect = true;
                var countdown = Text("Offer countdown MMSS",offer,new Vector2(0,41),new Vector2(100,24),font,18,"00:20");
                var group = root.GetComponent<CanvasGroup>(); group.alpha = 0; group.interactable = group.blocksRaycasts = true;
                var so = new SerializedObject(view);
                Set(so,"widget",rect); Set(so,"visibility",group); Set(so,"fill",fillImage); Set(so,"moodIcon",smile);
                Set(so,"happyFace",face); Set(so,"neutralFace",face); Set(so,"angryFace",face); Set(so,"amount",amount);
                Set(so,"adOffer",offer.gameObject); Set(so,"adButton",button); Set(so,"adCountdown",countdown);
                so.FindProperty("happyColor").colorValue = Color.white; so.FindProperty("neutralColor").colorValue = Color.white;
                so.FindProperty("angryColor").colorValue = Color.white;
                so.FindProperty("gap").floatValue = 28; so.FindProperty("topClearance").floatValue = 92;
                so.FindProperty("offerTopExtent").floatValue = 120;
                so.ApplyModifiedPropertiesWithoutUndo(); offer.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Office.unity",OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<PatientPatienceView>(true)).Single();
                var size = new SerializedObject(view.GetComponent<RectTransform>());
                PrefabUtility.RevertPropertyOverride(size.FindProperty("m_SizeDelta"), InteractionMode.AutomatedAction);
                var blocker = scene.GetRootGameObjects().FirstOrDefault(go=>go.name == "Patience Ad Input Blocker");
                if (blocker == null)
                {
                    blocker = new GameObject("Patience Ad Input Blocker",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                    SceneManager.MoveGameObjectToScene(blocker,scene);
                    var canvas = blocker.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 490;
                    var image = Image("Block Office interaction",blocker.transform,Vector2.zero,Vector2.zero,null);
                    image.color = new Color(0,0,0,.12f); image.raycastTarget = true;
                    image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one;
                    image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
                }
                blocker.SetActive(false);
                var so = new SerializedObject(view); Set(so,"adInputBlocker",blocker); so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            finally { EditorSceneManager.CloseScene(scene,true); }
            PatiencePresentationSetup.Upgrade();
            AssetDatabase.SaveAssets(); Debug.Log("[Patience UI] Small ASTC sprites, prefab and scene input blocker authored.");
        }
    }
}

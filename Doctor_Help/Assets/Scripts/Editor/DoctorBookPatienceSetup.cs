using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace DoctorHelp.Editor
{
    public static class DoctorBookPatienceSetup
    {
        private static void Bind(SerializedObject so,string name,Object value)=>so.FindProperty(name).objectReferenceValue=value;
        [MenuItem("Tools/Doctor Help/UI/Add Doctor Book Patience Header")]
        public static void Build()
        {
            const string path="Assets/Resources/UI/DoctorBookPopup.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var title=root.GetComponentsInChildren<UnityEngine.UI.Text>(true).FirstOrDefault(t=>t.text=="DOCTOR BOOK");
                Transform panel=title!=null ? title.transform.parent : root.transform.Find("Clipboard");
                if(title!=null) Object.DestroyImmediate(title.gameObject);
                var clip=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Brass Clip");
                if(clip!=null) Object.DestroyImmediate(clip.gameObject);
                var existing=root.GetComponentsInChildren<PatientPatienceView>(true).FirstOrDefault();
                if(existing==null)
                {
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/PatientPatience.prefab");
                    var header=(GameObject)PrefabUtility.InstantiatePrefab(asset,panel);
                    header.name="Current Patient Patience";existing=header.GetComponent<PatientPatienceView>();
                    var rect=header.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,.9425f);
                    rect.anchoredPosition=new Vector2(-12,-4);rect.localScale=Vector3.one*.8f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                }
                var so=new SerializedObject(existing);so.FindProperty("followPatient").boolValue=false;
                so.ApplyModifiedPropertiesWithoutUndo();
                var offer=(GameObject)so.FindProperty("adOffer").objectReferenceValue;
                offer.transform.localScale=Vector3.one*.9f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(offer.transform);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/Office.unity",OpenSceneMode.Additive);
            try
            {
                var controller=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<DoctorBookController>(true)).Single();
                var source=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<PatientPatienceView>(true)).Single(v=>new SerializedObject(v).FindProperty("followPatient").boolValue);
                var header=controller.Popup.GetComponentsInChildren<PatientPatienceView>(true).Single();
                var so=new SerializedObject(controller);Bind(so,"scenePatience",source);Bind(so,"bookPatience",header);so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            finally { EditorSceneManager.CloseScene(scene,true); }
            AssetDatabase.SaveAssets();Debug.Log("[Doctor Book] Title/clip removed, shared nested patience header and ad owner bound.");
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DoctorHelp.Editor
{
    public static class DeskPropLightingSetup
    {
        private const string Folder = "Assets/Art/Props";
        private const string Xray = "Assets/Prefabs/Desk/XrayStation.prefab";
        private const string Tray = "Assets/Prefabs/Desk/OfficeGivePillsButton.prefab";
        [MenuItem("Tools/Doctor Help/Art/Match Desk Prop Lighting")]
        public static void Build()
        {
            // Author only in the isolated copy; don't disturb an open/unsaved user scene.
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-"))
                throw new InvalidOperationException("Run desk authoring in the isolated preview project.");
            Capture("Before");
            var shader=Shader.Find("DoctorHelp/DeskContactShadow");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Desk shadow shader failed.");
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/DeskContactShadow.mat");
            if(material==null) { material=new Material(shader); AssetDatabase.CreateAsset(material,Folder+"/DeskContactShadow.mat"); }
            material.SetColor("_Color",new Color(0,0,0,.88f)); material.SetFloat("_Softness",.22f); EditorUtility.SetDirty(material);
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/DeskShadowQuad.asset");
            if(mesh==null)
            {
                mesh=new Mesh { name="Desk Shadow Quad" };
                mesh.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f),new Vector3(.5f,-.5f)};
                mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,Folder+"/DeskShadowQuad.asset");
            }
            Apply(Xray,new Color(.78f,.76f,.72f,1),new Vector2(-.12f,-1.19f),new Vector2(3.80f,.66f),mesh,material);
            Apply(Tray,new Color(.77f,.75f,.72f,1),new Vector2(-.12f,-1.37f),new Vector2(4.45f,.88f),mesh,material);
            AssetDatabase.SaveAssets();
            Capture("After");
            Debug.Log("[Desk Lighting] Authored two prefab shadows and subdued sprite tints; source art/colliders unchanged.");
        }
        private static void Apply(string path,Color tint,Vector2 position,Vector2 size,Mesh mesh,Material material)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var sprite=root.GetComponent<SpriteRenderer>();sprite.color=tint;
                var child=root.transform.Find("Table Contact Shadow");
                var shadow=child!=null ? child.gameObject : new GameObject("Table Contact Shadow",typeof(MeshFilter),typeof(MeshRenderer));
                shadow.transform.SetParent(root.transform,false);
                // Same order, behind the object by depth, but in front of the desk.
                shadow.transform.localPosition=new Vector3(position.x,position.y,.025f);
                shadow.transform.localRotation=Quaternion.identity;shadow.transform.localScale=new Vector3(size.x,size.y,1);
                shadow.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=shadow.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.sortingLayerID=sprite.sortingLayerID;renderer.sortingOrder=sprite.sortingOrder;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        private static void Capture(string label)
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/Office.unity");
            var camera=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera"));
            var directory=Path.GetFullPath("DeskLightingValidation");Directory.CreateDirectory(directory);
            // Frame the actual desk with the actual Office camera/materials. Hide inactive runtime UI previews.
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if(canvas.renderMode!=RenderMode.WorldSpace) canvas.gameObject.SetActive(false);
            foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(360,800)})
            {
                var target=new RenderTexture(size.x,size.y,24);target.Create();camera.targetTexture=target;
                var framing=camera.GetComponent<OrthographicSceneFraming>();
                if(framing!=null) framing.SendMessage("Awake",SendMessageOptions.DontRequireReceiver);
                camera.Render();
                var previous=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(directory,label+"_"+size.x+"x"+size.y+".png"),image.EncodeToPNG());
                Object.DestroyImmediate(image);RenderTexture.active=previous;camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);
            }
            // Preview visibility is never saved to the scene.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}

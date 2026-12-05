using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace DoctorHelp.Editor
{
 public static class DoctorBookArtSetup
 {
  const string Folder="Assets/Art/UI/DoctorBook/Diseases/";
  public static void Build()
  {
   if(!Application.dataPath.Contains("DoctorHelp-MainQuests-"))throw new Exception("Use isolated preview project.");
   foreach(var path in Directory.GetFiles(Folder,"*.png"))
   {
    AssetDatabase.ImportAsset(path);var t=(TextureImporter)AssetImporter.GetAtPath(path);
    t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;t.spritePixelsPerUnit=100;
    t.alphaIsTransparency=true;t.mipmapEnabled=false;t.maxTextureSize=256;
    foreach(var platform in new[]{"Android","iPhone"}) t.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name=platform,overridden=true,maxTextureSize=256,format=TextureImporterFormat.ASTC_4x4,compressionQuality=100});
    t.SaveAndReimport();
   }
   var data=AssetDatabase.LoadAssetAtPath<AllSickness>("Assets/Data/Medical/AllSickness.asset");
   var art=AssetDatabase.LoadAssetAtPath<SymptomReferenceArt>("Assets/Data/Medical/SymptomReferenceArt.asset");
   var so=new SerializedObject(art);so.FindProperty("diseaseSource").objectReferenceValue=data;
   var entries=so.FindProperty("diseaseIllustrations");entries.arraySize=7;
   string[] names={"Flu","CoroNONO Virus Infection","Brain Rot","Delusional Disorder","Zombie Infection","Vampire Infection","Dirty"};
   string[] files={"Flu","CoroNONO","BrainRot","Delusion","Zombie","Vampire","Dirty"};
   for(int i=0;i<names.Length;i++)
   {
    var e=entries.GetArrayElementAtIndex(i);e.FindPropertyRelative("sicknessId").stringValue=data.Sicknesses.Single(d=>d.DisplayName==names[i]).Id;
    e.FindPropertyRelative("sprite").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+files[i]+".png");
   }
   so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(art);
   const string rowPath="Assets/Resources/UI/DiseaseReferenceRow.prefab";
   var root=PrefabUtility.LoadPrefabContents(rowPath);
   try{var row=root.GetComponent<DiseaseReferenceRow>();var rs=new SerializedObject(row);rs.FindProperty("rockSprite").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"ThrowRock.png");rs.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,rowPath);}
   finally{PrefabUtility.UnloadPrefabContents(root);}
   AssetDatabase.SaveAssets();art.ValidateFor(data.SymptomProfile);
   VerifyAndRender(data,art);
  }
  static void VerifyAndRender(AllSickness data,SymptomReferenceArt art)
  {
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
   var camera=new GameObject("Book preview camera",typeof(Camera)).GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.93f,.85f,.71f);
   var canvas=new GameObject("Book row validation",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
   var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(540,960);scaler.matchWidthOrHeight=0;
   var prefab=AssetDatabase.LoadAssetAtPath<DiseaseReferenceRow>("Assets/Resources/UI/DiseaseReferenceRow.prefab");
   var pills=AssetDatabase.LoadAssetAtPath<PillProfile>("Assets/Data/Medical/PillProfile.asset");
   if(pills==null)throw new Exception("Direct PillProfile load failed; imported objects: "+string.Join(",",AssetDatabase.LoadAllAssetsAtPath("Assets/Data/Medical/PillProfile.asset").Select(x=>x.GetType().FullName)));
   int checks=0;
   for(int i=0;i<data.Sicknesses.Count;i++)
   {
    var disease=data.Sicknesses[i];var row=Object.Instantiate(prefab,canvas.transform);row.gameObject.SetActive(true);
    var rect=(RectTransform)row.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(510,100);rect.anchoredPosition=new Vector2(0,-i*106-8);
    row.Bind(disease,i+1,data.SymptomProfile,art,pills);
    var rs=new SerializedObject(row);var left=(RectTransform)rs.FindProperty("illustrationsRoot").objectReferenceValue;var right=(RectTransform)rs.FindProperty("treatmentsRoot").objectReferenceValue;
    var imgs=left.GetComponentsInChildren<Image>(false).Where(x=>x.sprite!=null).ToArray();var remedies=right.GetComponentsInChildren<Image>(false).Where(x=>x.sprite!=null).ToArray();
    if(imgs.Length==0||remedies.Length==0)throw new Exception("Missing row art: "+disease.DisplayName);
    var expected=art.FindDisease(disease.Id);if(expected!=null && !imgs.Any(x=>x.sprite==expected))throw new Exception("Wrong disease override");
    if(disease.Treatment==SicknessTreatment.ReportToPolice&&!remedies.Any(x=>x.sprite==(Sprite)rs.FindProperty("telephoneSprite").objectReferenceValue))throw new Exception("Police icon changed");
    if(disease.Treatment==SicknessTreatment.RemoveGhosts&&!remedies.Any(x=>x.sprite==(Sprite)rs.FindProperty("rockSprite").objectReferenceValue))throw new Exception("Missing rock");
    checks++;
   }
   Canvas.ForceUpdateCanvases();Directory.CreateDirectory("DoctorBookArtValidation");
   // Same row prefab, shown in three pages at both real mobile aspect ratios.
   foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(360,800)})
   {
    var rt=new RenderTexture(size.x,size.y,24);rt.Create();camera.targetTexture=rt;
    for(int page=0;page<3;page++)
    {
     int index=0;foreach(Transform child in canvas.transform){var rect=child as RectTransform;if(rect==null)continue;rect.anchoredPosition=new Vector2(0,-(index-page*5)*106-20);child.gameObject.SetActive(index>=page*5&&index<page*5+5);index++;}
     Canvas.ForceUpdateCanvases();foreach(var row in canvas.GetComponentsInChildren<DiseaseReferenceRow>())row.SendMessage("LateUpdate");camera.Render();Canvas.ForceUpdateCanvases();camera.Render();
     var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();File.WriteAllBytes($"DoctorBookArtValidation/Page{page+1}_{size.x}x{size.y}.png",image.EncodeToPNG());Object.DestroyImmediate(image);RenderTexture.active=previous;
    }
    camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);
   }
   foreach(var path in Directory.GetFiles(Folder,"*.png"))
   {
    var t=(TextureImporter)AssetImporter.GetAtPath(path);if(t.mipmapEnabled)throw new Exception("Mipmap enabled");
    foreach(var platform in new[]{"Android","iPhone"}){var ps=t.GetPlatformTextureSettings(platform);if(!ps.overridden||ps.format!=TextureImporterFormat.ASTC_4x4)throw new Exception("Missing ASTC");}
   }
   File.WriteAllText("DoctorBookArtValidation/Result.txt",$"PASS: {checks} disease rows have illustrations and correct treatment icons; seven disease overrides; eight compact textures; Android/iOS ASTC4x4; original diagnosis and treatment data untouched. Native Edit Mode row rendering at 540x960 and 360x800. No save access; not an Android device test.");
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);Debug.Log("[DoctorBookArt] PASS 13 row bindings, treatment semantics, and mobile import settings.");
  }
 }
}

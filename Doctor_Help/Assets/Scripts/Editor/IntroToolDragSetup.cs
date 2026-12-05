using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoctorHelp.Editor
{
    public static class IntroToolDragSetup
    {
        public static void Build()
        {
            if (!Application.dataPath.Contains("DoctorHelp-MainQuests-")) throw new Exception("Run in isolated preview copy.");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Office.unity");
            var selection = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ExaminationToolSelection>(true)).Single();
            var patients = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PatientSpawnPoint>(true)).Single();
            var parent = selection.transform;
            var child = parent.Find("Tool Drag Preview");
            var preview = child != null ? child.GetComponent<SpriteRenderer>() : new GameObject("Tool Drag Preview", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            preview.transform.SetParent(parent, false); preview.sortingOrder = 250;
            preview.sharedMaterial = selection.GetComponent<SpriteRenderer>().sharedMaterial;
            preview.color = new Color(1, 1, 1, .85f);
            preview.shadowCastingMode = ShadowCastingMode.Off; preview.receiveShadows = false;
            preview.gameObject.SetActive(false);
            var so = new SerializedObject(selection);
            so.FindProperty("patients").objectReferenceValue = patients;
            so.FindProperty("dragPreview").objectReferenceValue = preview;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            AssetDatabase.SaveAssets(); Debug.Log("[IntroToolDrag] Scene preview and patient references authored.");
        }
    }
}

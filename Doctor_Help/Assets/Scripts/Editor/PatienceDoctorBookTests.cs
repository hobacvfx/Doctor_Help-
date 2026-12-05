using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace DoctorHelp.Tests
{
    public sealed class PatienceDoctorBookTests
    {
        [Test] public void PopupReusesAnimatedPatiencePrefabWithoutTitleOrClip()
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Resources/UI/DoctorBookPopup.prefab");
            try
            {
                Assert.IsFalse(root.GetComponentsInChildren<Text>(true).Any(t=>t.text=="DOCTOR BOOK"));
                Assert.IsFalse(root.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Brass Clip"));
                var header=root.GetComponentsInChildren<PatientPatienceView>(true).Single();
                Assert.AreEqual("Assets/Resources/UI/PatientPatience.prefab",AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(header)));
                var so=new SerializedObject(header);Assert.IsFalse(so.FindProperty("followPatient").boolValue);
                Assert.IsNotNull(so.FindProperty("barMotion").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("adMotion").objectReferenceValue);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

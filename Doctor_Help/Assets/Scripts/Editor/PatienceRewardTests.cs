using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
namespace DoctorHelp.Tests
{
    public sealed class PatienceRewardTests
    {
        [Test] public void OfferOnlyStartsInFinalTwentySeconds()
        {
            var offer = new PatienceAdOffer(); offer.Tick(21,1); Assert.IsFalse(offer.Started);
            offer.Tick(20,1); Assert.IsTrue(offer.Available); Assert.AreEqual(20,offer.Remaining);
            offer.Tick(19,.5f); Assert.AreEqual(19.5f,offer.Remaining,.001f);
        }
        [Test] public void OfferHasItsOwnExpiryAndDoesNotRestart()
        {
            var offer = new PatienceAdOffer(); offer.Tick(20,0); offer.Tick(18,20);
            Assert.AreEqual(0,offer.Remaining); Assert.IsFalse(offer.Available);
            offer.Tick(15,0); Assert.IsFalse(offer.Available); Assert.IsFalse(offer.Begin());
        }
        [Test] public void FailedAdKeepsRemainingWindowInsteadOfResetting()
        {
            var offer = new PatienceAdOffer(); offer.Tick(20,0); offer.Tick(18,2);
            Assert.IsTrue(offer.Begin()); Assert.IsFalse(offer.Begin()); offer.Tick(18,100);
            Assert.AreEqual(18,offer.Remaining); offer.Finish(false); Assert.IsTrue(offer.Available);
            offer.Tick(17,1); Assert.AreEqual(17,offer.Remaining);
        }
        [Test] public void EarnedAdConsumesOfferForTheConsultation()
        {
            var offer = new PatienceAdOffer(); offer.Tick(19,0); Assert.IsTrue(offer.Begin());
            offer.Finish(true); offer.Finish(false); offer.Tick(19,0);
            Assert.IsTrue(offer.Consumed); Assert.IsFalse(offer.Available);
        }
        [TestCase(0,"00:00")] [TestCase(18,"00:18")] [TestCase(19.1f,"00:20")] [TestCase(60,"01:00")]
        public void OfferUsesMinutesSecondsWithNoUnit(float value,string expected) => Assert.AreEqual(expected,PatienceAdOffer.Countdown(value));
        private static PatientExaminationProfile Patient(float left)
        {
            var patient = new GameObject("Patience isolated test").AddComponent<PatientExaminationProfile>();
            typeof(PatientExaminationProfile).GetField("patienceSeconds",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(patient,(double)left);
            patient.BeginPatience(); return patient;
        }
        [Test] public void BonusIsExactlyFortySecondsAndCannotPayTwice()
        {
            var patient = Patient(18);
            try
            {
                Assert.IsTrue(patient.TryAddRewardedPatience()); Assert.AreEqual(58,patient.PatienceSecondsLeft);
                Assert.LessOrEqual(patient.Patience,100); Assert.IsFalse(patient.TryAddRewardedPatience());
                Assert.AreEqual(58,patient.PatienceSecondsLeft);
            }
            finally { Object.DestroyImmediate(patient.gameObject); }
        }
        [Test] public void ZeroPatienceAndFinishedDecisionCannotReceiveBonus()
        {
            var patient = Patient(0);
            try { Assert.IsFalse(patient.TryAddRewardedPatience()); }
            finally { Object.DestroyImmediate(patient.gameObject); }
            patient = Patient(18); patient.StopPatience();
            try { Assert.IsFalse(patient.TryAddRewardedPatience()); }
            finally { Object.DestroyImmediate(patient.gameObject); }
        }
        [Test] public void AdPauseLeaseIsNestedAndIdempotent()
        {
            int before = DeskActionButton.WorldBlockers;
            var a = new OfficeRewardedAdPause(); var b = new OfficeRewardedAdPause();
            Assert.IsTrue(OfficeRewardedAdPause.Active); a.Dispose(); a.Dispose();
            Assert.IsTrue(OfficeRewardedAdPause.Active); b.Dispose();
            Assert.IsFalse(OfficeRewardedAdPause.Active); Assert.AreEqual(before,DeskActionButton.WorldBlockers);
        }
        [Test] public void SmallSpritesAreAstcWithoutMipmaps()
        {
            foreach (string name in new[] { "PatienceTrack","PatienceFill","PatienceSmile","PatienceAdButton","PatienceTv","PatienceTimeBonus","PatienceHappyGreen","PatienceNeutralYellow","PatienceAngryRed" })
            {
                string path = "Assets/Art/UI/PatientPatience/"+name+".png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); Assert.IsNotNull(texture);
                int max = name.Contains("Track") || name.Contains("Fill") ? 512 : name.Contains("Button") ? 256 : 128;
                Assert.LessOrEqual(Math.Max(texture.width,texture.height),max,name);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path); Assert.IsFalse(importer.mipmapEnabled);
                foreach (string platform in new[] { "Android","iPhone" })
                { var settings = importer.GetPlatformTextureSettings(platform); Assert.IsTrue(settings.overridden); Assert.AreEqual(TextureImporterFormat.ASTC_4x4,settings.format); }
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/PatientPatience.prefab");
            var so = new SerializedObject(prefab.GetComponent<PatientPatienceView>());
            Assert.IsNotNull(so.FindProperty("adButton").objectReferenceValue);
            Assert.AreEqual("00:20",((Text)so.FindProperty("adCountdown").objectReferenceValue).text);
            Assert.IsTrue(((Text)so.FindProperty("amount").objectReferenceValue).text.EndsWith("s"));
        }
    }
}

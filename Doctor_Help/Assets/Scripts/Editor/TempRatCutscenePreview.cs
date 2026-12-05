// TEMPORARY test launcher for rat cutscenes. Delete after verification.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DoctorHelp.EditorTools
{
    internal static class TempRatCutscenePreview
    {
        [MenuItem("Tools/Temp/Rat Preview Day 2")] private static void Day2() => Run(2);
        [MenuItem("Tools/Temp/Rat Preview Day 5")] private static void Day5() => Run(5);

        private static void Run(int day)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            TutorialPreviewSession.Begin();
            var dir = TutorialPreviewSession.SaveDirectory;
            Directory.CreateDirectory(dir);
            var defaults = Resources.Load<PlayerStartingProfile>("PlayerStartingProfile");
            var data = defaults != null ? defaults.CreateProfile() : new PlayerProfileData();
            data.clinicName = "Preview";
            data.currentDay = day;
            data.firstDayIntroSeen = true;
            data.dartTutorialSeen = true;
            data.mainQuestTutorialSeen = true;
            data.dinnerStarterGranted = true;
            data.electricity = 100;
            File.WriteAllText(Path.Combine(dir, "player-profile.json"), JsonUtility.ToJson(data));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Player_Home.unity");
            EditorApplication.isPlaying = true;
        }
    }
}

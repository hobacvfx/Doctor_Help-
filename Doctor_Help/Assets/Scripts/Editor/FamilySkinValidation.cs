using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using DoctorHelp.DinnerSpinePresentation;

namespace DoctorHelp.Editor
{
    // Run only in a separate project copy. Never opens a player save or enters the normal boot flow.
    public static class FamilySkinValidation
    {
        private static int checks;
        private static readonly List<string> passed = new();
        private static void Check(bool value, string label)
        { if (!value) throw new Exception("[FamilySkins] FAIL: " + label); checks++; passed.Add("PASS " + label); }
        private static PlayerProfileSession Session(PlayerProfileData data = null, Action<PlayerProfileData> save = null) =>
            new PlayerProfileSession(data ?? new PlayerProfileData(), save ?? (_ => { }));
        private static void End(PlayerProfileSession session, DinnerCatalog catalog)
        {
            session.BeginDinner(new PendingDaySettlement { day = session.WorkingProfile.currentDay });
            session.EndDinnerDay(catalog, 3, 0, 0, _ => 1f);
        }
        [MenuItem("Tools/Doctor Help/Family/Validate Survival Skins (isolated copy)")]
        public static void Run()
        {
            if (!Application.dataPath.Contains("DoctorHelp-FamilySkins-"))
                throw new InvalidOperationException("Run this validation in the isolated FamilySkins project copy.");
            checks = 0; passed.Clear();
            string output = Path.GetFullPath("FamilySkinValidation"); Directory.CreateDirectory(output);
            try
            {
                Survival(); AssetsAndRender(output); DinnerAnimations(); WorkGate();
                File.WriteAllText(Path.Combine(output, "Validation.txt"), $"{checks} checks passed. Native Unity Edit Mode, prefab/animation sampling and renders. No real saves.\n" + string.Join("\n", passed));
            }
            catch (Exception ex)
            { File.WriteAllText(Path.Combine(output, "Validation.txt"), $"FAILED after {checks} checks: {ex}\n" + string.Join("\n", passed)); throw; }
            Debug.Log($"[FamilySkins] {checks} validation checks passed.");
        }
        private static void Survival()
        {
            var catalog = DinnerCatalog.Load(); Check(catalog != null, "Dinner catalog exists");
            var s = Session();
            for (int n = 1; n <= 4; n++)
            {
                s.WorkingProfile.playerHunger = 0; s.WorkingProfile.wifeHunger = 10;
                End(s, catalog);
                Check(s.WorkingProfile.playerStarvingDays == n, "Player starvation streak " + n);
                Check(s.WorkingProfile.playerDead == (n == 4), "Player dies only on fourth starvation checkpoint " + n);
                Check(!s.WorkingProfile.wifeDead, "Wife independent of Player death " + n);
            }
            var savedGhost = JsonUtility.FromJson<PlayerProfileData>(JsonUtility.ToJson(s.WorkingProfile));
            Check(savedGhost.IsValid() && savedGhost.playerDead && savedGhost.playerStarvingDays == 4, "Death and streak survive JSON roundtrip");
            Check(s.WorkingProfile.Copy().playerDead, "Copy preserves death");
            s = Session();
            for (int n = 0; n < 4; n++)
            {
                var d = s.WorkingProfile; d.playerHunger = n < 2 ? 0 : 10; d.playerHealth = n < 2 ? 10 : 0;
                d.wifeHunger = 10; End(s, catalog);
            }
            Check(!s.WorkingProfile.playerDead && s.WorkingProfile.playerStarvingDays == 0 && s.WorkingProfile.playerCriticalDays == 2,
                "Two Hunger days plus two Health days do not kill");
            s = Session();
            for (int n = 1; n <= 4; n++)
            { s.WorkingProfile.wifeHunger = 10; s.WorkingProfile.wifeHealth = 0; End(s, catalog); Check(s.WorkingProfile.wifeDead == (n == 4), "Wife critical streak " + n); }
            var state = new PlayerProfileData { playerHunger = 1, playerHealth = 1 };
            Check(state.Skin(DinnerMember.Player) == FamilySkin.Starving, "Starvation overrides Critical");
            state.playerHunger = 2;
            Check(state.Skin(DinnerMember.Player) == FamilySkin.VeryHungry, "Exactly 2 Hunger enters Very Hungry, ahead of Critical");
            state.playerHunger = 4.999f;
            Check(state.Skin(DinnerMember.Player) == FamilySkin.VeryHungry, "Below 5 Hunger is Very Hungry");
            state.playerHunger = 5;
            Check(state.Skin(DinnerMember.Player) == FamilySkin.Critical, "Exactly 5 Hunger reveals Critical skin");
            state.playerHealth = 2;
            Check(state.Skin(DinnerMember.Player) == FamilySkin.Normal, "Exactly 2 Health is not critical");
            state.playerDead = true;
            Check(state.Skin(DinnerMember.Player) == FamilySkin.Ghost, "Death overrides living skins");
            s = Session(); s.WorkingProfile.playerHunger = 0; End(s, catalog);
            s.WorkingProfile.playerHunger = 10; End(s, catalog);
            Check(s.WorkingProfile.playerStarvingDays == 0, "Recovery resets only the relevant streak");
            s = Session(); s.WorkingProfile.playerHunger = 3.3f; End(s, catalog);
            Check(s.WorkingProfile.playerStarvingDays == 0, "Hunger exactly 2 after decay is safe");
            // Food gains are applied before decay and before the consecutive-day test.
            s = Session(); s.WorkingProfile.playerHunger = 1.5f; s.WorkingProfile.playerStarvingDays = 3;
            s.BeginDinner(new PendingDaySettlement { day = 1 });
            var meal = catalog.Supplies.First(f => f.Kind == DinnerSupplyKind.Food && f.HungerGain >= 2f);
            s.WorkingProfile.dinner.playerPreparedFoodId = meal.Id;
            s.EndDinnerDay(catalog, 3, 0, 0, _ => 1);
            Check(!s.WorkingProfile.playerDead && s.WorkingProfile.playerStarvingDays == 0, "Prepared meal rescues streak before new-day decay");
            bool fail = false; int writes = 0;
            s = Session(save: _ => { writes++; if (fail) throw new IOException("isolated simulated failure"); });
            s.WorkingProfile.playerHunger = 0; s.WorkingProfile.playerStarvingDays = 3;
            s.BeginDinner(new PendingDaySettlement { day = 1 }); fail = true;
            try { s.EndDinnerDay(catalog, 3, 0, 0, _ => 1); } catch (IOException) { }
            Check(s.WorkingProfile.currentDay == 1 && s.WorkingProfile.playerStarvingDays == 3 && !s.WorkingProfile.playerDead,
                "Failed save rolls back day, streak and death together");
            fail = false; s.EndDinnerDay(catalog, 3, 0, 0, _ => 1);
            Check(s.WorkingProfile.currentDay == 2 && s.WorkingProfile.playerDead, "Retry commits death exactly once");
            int before = writes;
            try { s.EndDinnerDay(catalog, 3, 0, 0, _ => 1); } catch (InvalidOperationException) { }
            Check(writes == before && s.WorkingProfile.currentDay == 2, "Repeated End day cannot save/increment again");
            // Migration preserves schema 3 Dinner/stat/inventory state, grants no retrospective death.
            string dir = Path.GetFullPath("Library/FamilySkinMigrationTest"); Directory.CreateDirectory(dir);
            var old = new PlayerProfileData { schemaVersion = 3, playerHunger = 0, wifeHealth = 1 };
            old.dinner = new DinnerEvening { day = 1, settlement = new PendingDaySettlement { day = 1 } };
            File.WriteAllText(Path.Combine(dir, "player-profile.json"), JsonUtility.ToJson(old));
            var migrated = new PlayerProfileStore(dir).Load();
            Check(migrated.schemaVersion == 4 && migrated.playerHunger == 0 && migrated.wifeHealth == 1 && migrated.dinner.day == 1 &&
                !migrated.playerDead && !migrated.wifeDead && migrated.playerStarvingDays == 0, "Schema 3 migration preserves Dinner and stats without retroactive streak");
            File.WriteAllText(Path.Combine(dir, "player-profile.json"), "{\"schemaVersion\":99}");
            bool rejected = false; try { new PlayerProfileStore(dir).Load(); } catch (NotSupportedException) { rejected = true; }
            Check(rejected && File.ReadAllText(Path.Combine(dir, "player-profile.json")).Contains("99"), "Future-schema save remains untouched");
            var dead = Session(new PlayerProfileData { playerDead = true, dinner = new DinnerEvening { day = 1, settlement = new PendingDaySettlement { day = 1 } } });
            var prepare = typeof(PlayerProfileSession).GetMethod("TryPrepareDinnerFood", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(!(bool)prepare.Invoke(dead, new object[] { DinnerMember.Player, meal, null }), "Ordinary food cannot resurrect ghosts");
            var medicine = catalog.Supplies.First(f => f.Kind == DinnerSupplyKind.Medicine);
            var consume = typeof(PlayerProfileSession).GetMethod("TryConsumeDinnerSupply", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(!(bool)consume.Invoke(dead, new object[] { DinnerMember.Player, medicine, 8f, null }), "Ordinary medicine cannot resurrect ghosts");
            var invalid = new PlayerProfileData { playerStarvingDays = 4 };
            Check(!invalid.IsValid(), "Reject live profile with already lethal streak");
        }
        private static void AssetsAndRender(string output)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ghostMaterial = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath("9dfc825aed78fcd4ba02077103263b40"));
            foreach (string path in new[] { "Assets/2D_Assets/Player_avatar.prefab" }.Concat(Enumerable.Range(0, 6)
                .Select(l => $"Assets/2D_Assets/Staff/PlayerReceptionist/Receptionist_Lv{l}.prefab"))
                .Concat(new[] { "Assets/Prefabs/DinnerSpine/Player_avatar_Dinner.prefab", "Assets/Prefabs/DinnerSpine/Receptionist_Dinner.prefab" }))
            {
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var skin = actor.GetComponent<FamilySkinVisual>();
                Check(skin != null && skin.StarvingHead != null && skin.VeryHungryHead != null && skin.GhostVisual != null, "Authored skin refs: " + path);
                var clothing = (Transform[])typeof(FamilySkinVisual).GetField("outfits", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skin);
                var outfit = clothing.First(t => t != null);
                float normalWidth = outfit.localScale.x;
                var outfitSprite = outfit.GetComponent<SpriteRenderer>().sprite;
                skin.Apply(FamilySkin.VeryHungry); float hungryWidth = outfit.localScale.x;
                skin.Apply(FamilySkin.Starving); float starvingWidth = outfit.localScale.x;
                Check(normalWidth > hungryWidth && hungryWidth > starvingWidth, "Very Hungry body width is between normal and starving: " + path);
                Check(outfit.GetComponent<SpriteRenderer>().sprite == outfitSprite, "Upgrade outfit preserved: " + path);
                skin.Apply(FamilySkin.Normal);
                foreach (var component in actor.GetComponentsInChildren<Transform>(true))
                    Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject) == 0, "No missing scripts: " + component.name);
                UnityEngine.Object.DestroyImmediate(actor);
            }
            foreach (string name in new[] { "Player", "Wife" })
            foreach (string state in new[] { "Starving", "VeryHungry" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"{FamilySkinSetup.Art}/{name}_{state}Head.png");
                Check(!importer.mipmapEnabled && importer.GetPlatformTextureSettings("Android").format == TextureImporterFormat.ASTC_6x6 &&
                    importer.GetPlatformTextureSettings("iPhone").format == TextureImporterFormat.ASTC_6x6, "ASTC/no mipmaps " + name + "/" + state);
            }
            // Explicit order: enum values are preserved for prefab compatibility.
            var states = new[] { FamilySkin.Normal, FamilySkin.VeryHungry, FamilySkin.Starving, FamilySkin.Critical, FamilySkin.Ghost };
            var sheet = new Texture2D(states.Length * 360, 2 * 480, TextureFormat.RGBA32, false);
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < states.Length; col++)
            {
                string path = row == 0 ? "Assets/2D_Assets/Player_avatar.prefab" : "Assets/2D_Assets/Staff/PlayerReceptionist/Receptionist_Lv2.prefab";
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                foreach (var r in actor.GetComponentsInChildren<SpriteRenderer>(true)) r.sharedMaterial = ghostMaterial;
                foreach (var t in actor.GetComponentsInChildren<Transform>(true)) if (t.name == "ChatBox" || t.name == "TrieuTrung" || t.name == "NoiTang") t.gameObject.SetActive(false);
                var skin = actor.GetComponent<FamilySkinVisual>(); skin.Apply(states[col]);
                Check(skin.ShownSkin == states[col], "Skin applies " + row + "/" + col);
                Check(skin.GhostVisual.activeSelf == (states[col] == FamilySkin.Ghost), "Only dead actor shows ghost " + row + "/" + col);
                var head = actor.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Head");
                if (states[col] == FamilySkin.Starving) Check(head.sprite == skin.StarvingHead, "Starving sprite installed " + row);
                if (states[col] == FamilySkin.VeryHungry) Check(head.sprite == skin.VeryHungryHead, "Very Hungry sprite installed " + row);
                if (states[col] == FamilySkin.Critical) Check(head.sharedMaterial.GetColor("_Color").g > head.sharedMaterial.GetColor("_Color").r, "Critical face green " + row);
                Bounds bounds = new Bounds(actor.transform.position + Vector3.up * 2, new Vector3(5, 9, 0));
                var visible = actor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sprite != null).ToArray();
                if (visible.Length > 0) { bounds = visible[0].bounds; foreach (var r in visible.Skip(1)) bounds.Encapsulate(r.bounds); }
                var camera = new GameObject("Family Validation Camera").AddComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = bounds.size.y * .58f;
                camera.transform.position = bounds.center + Vector3.back * 30;
                camera.backgroundColor = new Color(.25f, .28f, .27f); camera.clearFlags = CameraClearFlags.SolidColor;
                var rt = new RenderTexture(360, 480, 24); camera.targetTexture = rt; camera.Render();
                var frame = new Texture2D(360, 480, TextureFormat.RGBA32, false); RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, 360, 480), 0, 0); frame.Apply();
                sheet.SetPixels(col * 360, (1 - row) * 480, 360, 480, frame.GetPixels());
                RenderTexture.active = null; camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(frame); UnityEngine.Object.DestroyImmediate(camera.gameObject); UnityEngine.Object.DestroyImmediate(actor);
            }
            sheet.Apply(); File.WriteAllBytes(Path.Combine(output, "FamilySkins_Overview.png"), sheet.EncodeToPNG());
            var comparison = new Texture2D(3 * 360, 2 * 480, TextureFormat.RGBA32, false);
            comparison.SetPixels(sheet.GetPixels(0, 0, 3 * 360, 2 * 480)); comparison.Apply();
            File.WriteAllBytes(Path.Combine(output, "VeryHungry_Comparison.png"), comparison.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(comparison); UnityEngine.Object.DestroyImmediate(sheet);
        }
        private static void DinnerAnimations()
        {
            foreach (bool wife in new[] { false, true })
            foreach (var state in new[] { FamilySkin.Starving, FamilySkin.VeryHungry, FamilySkin.Critical, FamilySkin.Ghost })
            foreach (int level in wife ? new[] { 0, 2, 5 } : new[] { 0 })
            {
                string path = wife ? "Assets/Prefabs/DinnerSpine/Receptionist_Dinner.prefab" : "Assets/Prefabs/DinnerSpine/Player_avatar_Dinner.prefab";
                var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var actor = root.GetComponent<DinnerSpineActor>();
                typeof(DinnerSpineActor).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(actor, null);
                if (wife) Check(actor.BindReceptionistAppearance(AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/2D_Assets/Staff/PlayerReceptionist/Receptionist_Lv{level}.prefab")), "Dinner wife binds level " + level + "/" + state);
                var skin = root.GetComponent<FamilySkinVisual>(); skin.Apply(state);
                if (state == FamilySkin.Ghost)
                {
                    Check(skin.GhostVisual.activeSelf && skin.GhostVisual.GetComponentInChildren<Animator>().enabled, "Ghost idle enabled in Dinner " + wife + "/" + level);
                    Check(!actor.TryPlayEat(), "Ghost cannot start Eat " + wife + "/" + level);
                    UnityEngine.Object.DestroyImmediate(root); continue;
                }
                Check(actor.TryPlayEat(), "Eat starts with skin " + state + "/wife=" + wife + "/level=" + level);
                Check(!actor.TryPlayEat(), "No duplicate Eat " + state + "/" + level);
                actor.SpineAnimation.AnimationState.Update(1.3f); actor.SpineAnimation.AnimationState.Apply(actor.SpineAnimation.Skeleton); actor.RefreshJawPose();
                var head = root.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Head" && r.gameObject.activeInHierarchy);
                var upper = head.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Upper Head");
                Check(upper.gameObject.activeInHierarchy && upper.enabled, "Split head visible while eating " + state + "/" + level);
                if (state == FamilySkin.Starving)
                    Check(upper.sprite.texture == skin.StarvingHead.texture, "Eating retains gaunt head texture " + wife + "/" + level);
                else if (state == FamilySkin.VeryHungry)
                    Check(upper.sprite.texture == skin.VeryHungryHead.texture, "Eating retains Very Hungry head texture " + wife + "/" + level);
                else Check(upper.sharedMaterial.GetColor("_Color").g > upper.sharedMaterial.GetColor("_Color").r, "Eating retains green face " + wife + "/" + level);
                // Automatic Complete callbacks are covered by the actual Play Mode fixture. In Edit Mode,
                // renderer visibility/editor ticks may reset the track, so verify explicit cancellation here.
                actor.PlayIdle();
                Check(!actor.IsEating && head.enabled, "Idle cancels Eat and restores head " + state + "/" + wife + "/" + level);
                skin.Apply(FamilySkin.Normal);
                Check(head.sprite != skin.StarvingHead && head.sprite != skin.VeryHungryHead, "Recovery restores original face " + wife + "/" + level);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        private static void WorkGate()
        {
            TutorialPreviewSession.Begin();
            var root = new GameObject("Isolated Family Work Check");
            try
            {
                var profile = root.AddComponent<PlayerProfileService>();
                if (!profile.IsLoaded) typeof(PlayerProfileService).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(profile, null);
                var working = Session();
                typeof(PlayerProfileService).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(profile, working);
                Check(profile.CanWork, "Alive player may Work");
                working.WorkingProfile.playerDead = true;
                Check(!profile.CanWork, "Dead player cannot Work");
                var view = root.AddComponent<SceneGameplayUI>();
                bool opened = false; view.OpenRequested += () => opened = true;
                typeof(SceneGameplayUI).GetMethod("OnOpen", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                Check(!opened, "UI refuses Work event while dead");
                working.WorkingProfile.playerDead = false;
                typeof(SceneGameplayUI).GetMethod("OnOpen", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                Check(opened, "Alive UI still opens clinic");
                var data = working.WorkingProfile;
                data.playerHunger = 1.8f; data.playerHealth = 0;
                var food = DinnerCatalog.Load().Supplies.First(f => f.HungerGain >= 2f);
                data.dinner = new DinnerEvening { day = data.currentDay, settlement = new PendingDaySettlement { day = data.currentDay }, playerPreparedFoodId = food.Id };
                Check(profile.FamilyAppearance(DinnerMember.Player, true) == FamilySkin.VeryHungry, "Food preview changes Starving to Very Hungry ahead of Critical");
                Check(data.playerHunger == 1.8f && data.playerStarvingDays == 0, "Food skin preview changes neither stat nor survival counter");
                data.dinner.playerPreparedFoodId = "";
                Check(profile.FamilyAppearance(DinnerMember.Player, true) == FamilySkin.Starving, "Returning prepared food restores Starving skin");
                data.playerHunger = 5; data.playerHealth = 10;
                Check(profile.FamilyAppearance(DinnerMember.Player) == FamilySkin.Normal, "Very Hungry ends at Hunger 5");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); TutorialPreviewSession.End(); }
        }
    }
}

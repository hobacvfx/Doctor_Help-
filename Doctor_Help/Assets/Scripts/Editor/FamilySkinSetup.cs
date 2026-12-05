using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DoctorHelp.Editor
{
    // Explicit authoring tool, never a runtime migration. Run in an isolated project and review the saved prefabs.
    public static class FamilySkinSetup
    {
        public const string Art = "Assets/Art/Characters/FamilySkins";
        public static void BuildAndValidate() { Build(); FamilySkinValidation.Run(); }
        [MenuItem("Tools/Doctor Help/Family/Author Survival Skins")]
        public static void Build()
        {
            Directory.CreateDirectory(Art);
            Author("Assets/2D_Assets/Player_avatar.prefab", DinnerMember.Player, "Player");
            for (int level = 0; level <= 5; level++)
                Author($"Assets/2D_Assets/Staff/PlayerReceptionist/Receptionist_Lv{level}.prefab", DinnerMember.Wife, "Wife");
            // Dinner variants are independently authored prefabs, not all Unity variants inherit the root component.
            Author("Assets/Prefabs/DinnerSpine/Player_avatar_Dinner.prefab", DinnerMember.Player, "Player");
            Author("Assets/Prefabs/DinnerSpine/Receptionist_Dinner.prefab", DinnerMember.Wife, "Wife");
            AssetDatabase.SaveAssets();
            Debug.Log("[FamilySkins] Prefabs and ASTC textures authored.");
        }
        private static Sprite Head(string name, string state = "Starving")
        {
            string path = $"{Art}/{name}_{state}Head.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            var raw = new Texture2D(2, 2); raw.LoadImage(File.ReadAllBytes(path));
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = raw.height / 3.84f; importer.spritePivot = new Vector2(.5f, .5f);
            importer.spriteBorder = Vector4.zero; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            foreach (var platform in new[] { "Android", "iPhone" })
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                { name = platform, overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
            UnityEngine.Object.DestroyImmediate(raw);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        private static Sprite Slice(Sprite head, bool upper, string name)
        {
            string path = $"{Art}/{name}_{(upper ? "UpperHead" : "LowerJaw")}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            int seam = Mathf.RoundToInt(head.rect.height * 134f / 384f);
            var rect = upper ? new Rect(0, seam, head.rect.width, head.rect.height - seam) : new Rect(0, 0, head.rect.width, seam);
            var pivot = upper ? new Vector2(.5f, (head.pivot.y - seam) / rect.height) : new Vector2(.5f, 1f);
            var sprite = Sprite.Create(head.texture, rect, pivot, head.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name + (upper ? "_UpperHead" : "_LowerJaw");
            AssetDatabase.CreateAsset(sprite, path);
            return sprite;
        }
        private static void Author(string path, DinnerMember member, string name)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var transforms = root.GetComponentsInChildren<Transform>(true);
                var all = transforms.First(t => t.name == "All");
                var head = all.GetComponentsInChildren<SpriteRenderer>(true).First(t => t.name == "Head");
                var neck = all.GetComponentsInChildren<SpriteRenderer>(true).First(t => t.name == "Neck");
                var outfits = all.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.name.Contains("Outfit") || r.transform.parent != null && r.transform.parent.name == "Outfit")
                    .Select(r => r.transform).Distinct().ToArray();
                var ghost = root.transform.Find("Family Ghost");
                if (ghost == null)
                {
                    ghost = new GameObject("Family Ghost").transform; ghost.SetParent(root.transform, false);
                    Bounds bounds = head.bounds;
                    foreach (var outfit in outfits) bounds.Encapsulate(outfit.GetComponent<SpriteRenderer>().bounds);
                    ghost.localPosition = root.transform.InverseTransformPoint(bounds.center);
                    var idle = new GameObject("Ghost Idle"); idle.transform.SetParent(ghost, false);
                    var renderer = idle.AddComponent<SpriteRenderer>();
                    renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2D_Assets/Ghost.png");
                    renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath("9dfc825aed78fcd4ba02077103263b40"));
                    renderer.sortingLayerID = head.sortingLayerID; renderer.sortingOrder = head.sortingOrder;
                    float height = bounds.size.y / Mathf.Abs(root.transform.lossyScale.y);
                    ghost.localScale = Vector3.one * (height / renderer.sprite.bounds.size.y);
                    idle.AddComponent<Animator>().runtimeAnimatorController =
                        AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/2D_Assets/Ghost_Sprite.controller");
                }
                ghost.gameObject.SetActive(false);
                var thin = Head(name);
                var component = root.GetComponent<FamilySkinVisual>() ?? root.AddComponent<FamilySkinVisual>();
                component.Configure(member, all, head, neck, outfits, thin, Slice(thin, true, name), Slice(thin, false, name), ghost.gameObject);
                var hungry = Head(name, "VeryHungry");
                component.ConfigureVeryHungry(hungry, Slice(hungry, true, name + "_VeryHungry"), Slice(hungry, false, name + "_VeryHungry"));
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

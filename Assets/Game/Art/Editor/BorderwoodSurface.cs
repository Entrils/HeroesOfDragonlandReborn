using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Art.Editor
{
    // Bake the authored road segments once. Red is distance to the nearest centreline in 4 m units.
    public static class BorderwoodSurface
    {
        private const int Size = 1024;
        internal const string Folder = "Assets/Art/Borderwood/";
        private const string Root = "Borderwood | horizon and landmarks";
        private static Texture2D BakeTracks(MeshRenderer[] tracks)
        {
            string path = Folder + "BorderwoodRoutes.asset";
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!map)
            {
                map = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp };
                AssetDatabase.CreateAsset(map, path);
            }
            const float scale = 110f / Size;
            var pixels = new Color32[Size * Size];
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + .5f) * scale, v = (z + .5f) * scale;
                float coarse = Mathf.PerlinNoise(u * .18f, v * .18f);
                float fine = Mathf.PerlinNoise(u * 1.26f, v * 1.26f);
                pixels[z * Size + x] = new Color(1, coarse, fine, 1);
            }
            foreach (var r in tracks)
            {
                var t = r.transform;
                var p = t.position;
                Vector3 dir = t.forward;
                var b = r.bounds;
                if (b.size.sqrMagnitude < .01f) throw new InvalidOperationException("Missing track bounds.");
                int Index(float s) => Mathf.Clamp((int)((s + 55) / scale), 0, Size - 1);
                float length = t.lossyScale.z * r.GetComponent<MeshFilter>().sharedMesh.bounds.extents.z;
                for (int z = Index(b.min.z - 4); z <= Index(b.max.z + 4); z++)
                for (int x = Index(b.min.x - 4); x <= Index(b.max.x + 4); x++)
                {
                    Vector3 delta = new((x + .5f) * scale - 55 - p.x, 0, (z + .5f) * scale - 55 - p.z);
                    float along = Mathf.Clamp(Vector3.Dot(dir, delta), -length, length);
                    float distance = (delta - dir * along).magnitude;
                    int i = z * Size + x;
                    pixels[i].r = (byte)Mathf.Min(pixels[i].r, Mathf.RoundToInt(distance * 63.75f));
                }
            }
            map.SetPixels32(pixels);
            map.Apply();
            EditorUtility.SetDirty(map);
            return map;
        }

        private static Material Surface(Shader shader, bool details)
        {
            string path = Folder + (details ? "BorderwoodAccents.mat" : "BorderwoodGround.mat");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Detail", details ? 1 : 0);
            if (details) mat.EnableKeyword("_DETAIL");
            else mat.DisableKeyword("_DETAIL");
            void Bind(string key, string texture, string suffix = "BaseColor")
            {
                string name = "T_" + texture + "_" + suffix;
                string source = AssetDatabase.FindAssets(name + " t:Texture2D", new[]{"Assets/Art"})
                    .Select(AssetDatabase.GUIDToAssetPath).Single(x => x.EndsWith("/" + name + ".png"));
                mat.SetTexture(key, AssetDatabase.LoadAssetAtPath<Texture2D>(source));
            }
            Bind("_Rock", "BS_HighlandGravel");
            if (!details)
            {
                Bind("_Paving", "BS_BattlefieldPaving");
                Bind("_Forest", "AF_ForestFloor");
                Bind("_Earth", "AF_DirtPath");
                Bind("_Ash", "BS_CorruptedAsh");
                Bind("_DirtNormal", "AF_DirtPath", "Normal");
                Bind("_StoneNormal", "BS_BattlefieldPaving", "Normal");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        [MenuItem("Heroes of Dragonland/Map/Refresh Borderwood dressing")]
        public static void RefreshDressing()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != "Assets/Scenes/DragonlandBattlefield.unity" || scene.isDirty)
                throw new InvalidOperationException("Open the saved DragonlandBattlefield in Edit Mode.");
            var terrain = scene.GetRootGameObjects().Single(x => x.name.StartsWith("Battlefield | Borderwood"));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "BorderwoodSurface.shader");
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "BorderwoodRoutes.asset");
            if (!map || !map.isReadable || !shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Check the track mask and BorderwoodSurface shader.");
            var root = terrain.transform.Find(Root);
            if (!root || root.GetComponentsInChildren<MeshFilter>().Count(f => f.name.StartsWith("BW_")) != 7)
                throw new InvalidOperationException("Expected the existing seven Borderwood meshes.");
            var ground = Surface(shader, false);
            ground.SetTexture("_Track", map);
            AssetDatabase.SaveAssetIfDirty(ground);
            var details = AssetDatabase.LoadAssetAtPath<Material>(Folder + "BorderwoodAccents.mat");
            BorderwoodLandmarks.Generate(root, terrain.GetComponentsInChildren<MeshRenderer>(true), map, details, true);
        }

        [MenuItem("Heroes of Dragonland/Map/Rebuild Borderwood landscape")]
        public static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != "Assets/Scenes/DragonlandBattlefield.unity" || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open DragonlandBattlefield alone in Edit Mode.");
            var terrain = scene.GetRootGameObjects().Single(x => x.name.StartsWith("Battlefield | Borderwood"));
            var models = terrain.GetComponentsInChildren<MeshRenderer>(true);
            var tracks = models.Where(x => x.name == "SM_CartTrack").ToArray();
            if (tracks.Length == 0) throw new InvalidOperationException("No M100 cart tracks.");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "BorderwoodSurface.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Check BorderwoodSurface shader.");
            var soil = Surface(shader, false);
            var details = Surface(shader, true);
            var mask = BakeTracks(tracks);
            soil.SetTexture("_Track", mask);
            var root = terrain.transform.Find(Root);
            if (!root)
            {
                root = new GameObject(Root).transform;
                root.SetParent(terrain.transform, false);
            }
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.localScale = Vector3.one;
            var scale = root.lossyScale;
            root.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
            BorderwoodLandmarks.Generate(root, models, mask, details);
            foreach (var r in models)
            {
                if (!r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue;
                if (r.name == "Ground" && r.transform.parent == terrain.transform) r.sharedMaterial = soil;
                else if (f.sharedMesh.name.StartsWith("BW_Terrain_M57_") || r.name == "SM_CartTrack" ||
                    r.name.StartsWith("SM_AF_ForestFloorTile") || r.name.StartsWith("SM_AF_DirtPathTile"))
                    r.enabled = false;
                else continue;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                EditorUtility.SetDirty(r);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Borderwood landscape baked from {tracks.Length} road segments. Review the scene before saving.");
        }
    }
}

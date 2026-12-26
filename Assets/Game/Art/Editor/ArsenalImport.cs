using System.Collections.Generic;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HeroesOfDragonland.Art.Editor
{
    // No skeletons, clips, embedded materials or collision on socket-mounted ironwork.
    internal sealed class ArsenalImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Art/Arsenal/Resources/Arsenal/", System.StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.useFileScale = true;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = importer.importLights = importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }
    }

    public sealed class ArsenalValidation : IPreprocessBuildWithReport
    {
        public int callbackOrder => 1;
        public void OnPreprocessBuild(BuildReport report) => CheckAssets();

        [MenuItem("Tools/Heroes of Dragonland/Validate Arsenal")]
        public static void CheckAssets()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Game/Data/Items/TestItemCatalog.asset");
            var meshes = new HashSet<string>();
            var icons = new HashSet<(string,int)>();
            foreach (var item in catalog.Items)
            {
                if (!item.IsArsenal) continue;
                if (meshes.Add(item.ArsenalModel))
                {
                    ValidateMesh("Arsenal/" + item.ArsenalModel);
                    ValidateMesh("Arsenal/Distance/" + item.ArsenalModel + "LOD");
                }
                var atlas = Resources.Load<Texture2D>(item.ArsenalAtlas);
                if (!atlas || atlas.width * 3 != atlas.height * item.IconColumns || item.IconCell < 0 || item.IconCell >= 3 * item.IconColumns ||
                    !icons.Add((item.ArsenalAtlas, item.IconCell)))
                    throw new BuildFailedException("Invalid or duplicated arsenal icon for " + item.name);
            }
            if (meshes.Count != 45 || icons.Count != 270)
                throw new BuildFailedException("Arsenal catalog is incomplete.");
            foreach (var name in new[] { "ForgedMetal", "Cinders", "RelicLight" })
            {
                var shader = Resources.Load<Shader>("Arsenal/" + name);
                if (!shader || ShaderUtil.ShaderHasError(shader)) throw new BuildFailedException("Check shader " + name);
            }
            Debug.Log("Arsenal OK. 45 layered models with distance meshes, 270 icons and all three shaders.");
        }

        private static void ValidateMesh(string path)
        {
            var model = Resources.Load<GameObject>(path);
            if (!EquipmentVisualSafety.CanSpawn(model, out string reason))
                throw new BuildFailedException(path + " " + reason);
            var layers = new HashSet<int>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)
                    || mesh.bounds.size.magnitude is < .001f or > 3.5f)
                    throw new BuildFailedException(path + " requires vertex colours and metre-scale bounds.");
                if (!filter.name.StartsWith("Rank") || filter.name.Length < 6 || !layers.Add(filter.name[4] - '0'))
                    throw new BuildFailedException(path + " has an invalid or duplicate rarity layer.");
            }
            if (!layers.SetEquals(new[] { 0, 1, 2, 3, 4, 5 }))
                throw new BuildFailedException(path + " requires six rarity layers.");
        }
    }
}

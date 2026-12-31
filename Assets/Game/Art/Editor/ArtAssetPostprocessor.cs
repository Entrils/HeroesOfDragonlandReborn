using System;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.Art.Editor
{
    // First-import defaults only. Tracked .meta settings and artist-approved overrides survive reimports.
    public sealed class ArtAssetPostprocessor : AssetPostprocessor
    {
        private const string CastleGuardModel = "Assets/Art/Characters/Models/SK_CastleGuard.fbx";
        private const string KingModelPrefix = "Assets/Art/Characters/Models/SK_FortressKing_";

        private void OnPostprocessModel(GameObject model)
        {
            if (assetPath == "Assets/Art/Borderwood/SM_EclipseGatehouse.fbx")
            {
                // The study includes a fixed pitch-black centre post. The live gate is destructible.
                context.DependsOnSourceAsset("Assets/Game/Art/Editor/BorderwoodDressing.cs");
                context.DependsOnSourceAsset("Assets/Game/Art/Editor/BorderwoodMeshDetail.cs");
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                    BorderwoodDressing.ClearGateInsert(filter.sharedMesh);
                return;
            }
            if (assetPath.StartsWith("Assets/Art/Borderwood/", StringComparison.Ordinal)
                && ((ModelImporter)assetImporter).generateMeshLods)
            {
                context.DependsOnSourceAsset("Assets/Game/Art/Editor/BorderwoodMeshDetail.cs");
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    BorderwoodMeshDetail.PreserveSections(skin.sharedMesh);
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                    BorderwoodMeshDetail.PreserveSections(filter.sharedMesh);
            }
            string beast = assetPath switch
            {
                "Assets/Art/Borderwood/SK_BrownBear_Dusk.fbx" or "Assets/Art/Borderwood/SK_BrownBear_DuskLarge.fbx" => "BrownBear",
                "Assets/Art/Borderwood/SK_TimberWolf_Dusk.fbx" or "Assets/Art/Borderwood/SK_TimberWolf_DuskLarge.fbx" => "TimberWolf",
                _ => null
            };
            if (beast != null)
            {
                BindBeastCoat(model, beast);
                return;
            }

            string team = assetPath switch
            {
                KingModelPrefix + "TeamA.fbx" => "TeamA",
                KingModelPrefix + "TeamB.fbx" => "TeamB",
                _ => null
            };
            if (team == null) return;

            string materialPath = $"Assets/Art/Materials/ModelPack/M_FortressKing_{team}.mat";
            context.DependsOnArtifact(materialPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            var stem = "SK_FortressKing_" + team;
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var close = Array.Find(renderers, renderer => renderer.name == stem + "_Surface");
            var field = Array.Find(renderers, renderer => renderer.name == stem + "_Field");
            if (!material || !close || !field)
                throw new InvalidOperationException($"Missing royal armour mesh or material for {team}.");

            close.sharedMaterial = material;
            field.sharedMaterial = material;
            var group = model.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.18f, new Renderer[] { close }), new LOD(0, new Renderer[] { field }) });
            group.RecalculateBounds();
        }

        private void BindBeastCoat(GameObject model, string species)
        {
            string path = $"Assets/Art/Materials/ModelPack/M_{species}.mat";
            context.DependsOnArtifact(path);
            var atlas = AssetDatabase.LoadAssetAtPath<Material>(path);
            var parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = Array.Find(parts, r => r.name == species + "_Surface");
            var locks = Array.Find(parts, r => r.name == "Dusk_Locks");
            if (!atlas || !body || !locks)
                throw new InvalidOperationException($"Missing {species} atlas, skin or coat.");

            // The Dusk skin retains the original UV atlas, including teeth, eyes and paws.
            // Facial details and ribbons use their own UVs and materials.
            var slots = new Material[body.sharedMesh.subMeshCount];
            Array.Fill(slots, atlas);
            body.sharedMaterials = slots;

            // Blender exports FibreTone in sRGB. Vertex attributes bypass the sRGB
            // sampler conversion that Unity applies to the matching body texture.
            var mesh = locks.sharedMesh;
            var colors = mesh.colors32;
            if (colors.Length != mesh.vertexCount)
                throw new InvalidOperationException($"Missing FibreTone on {species}.");
            if (PlayerSettings.colorSpace != ColorSpace.Linear) return;
            for (int i = 0; i < colors.Length; i++)
                colors[i] = ((Color)colors[i]).linear;
            mesh.colors32 = colors;
        }

        private bool IsModel => assetPath.StartsWith("Assets/Art/", StringComparison.Ordinal)
            && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
            && !assetPath.StartsWith("Assets/Art/Models/", StringComparison.Ordinal);
        private void OnPreprocessModel()
        {
            if (!IsModel || !assetImporter.importSettingsMissing) return;
            ConfigureModel((ModelImporter)assetImporter, assetPath);
        }
        public static void ConfigureModel(ModelImporter importer, string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool animated = !name.StartsWith("SM_", StringComparison.Ordinal);
            importer.preserveHierarchy = animated;
            importer.optimizeGameObjects = false;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importCameras = false; importer.importLights = false;
            importer.addCollider = false; importer.isReadable = false;
            importer.materialImportMode = path == CastleGuardModel
                ? ModelImporterMaterialImportMode.ImportStandard
                : ModelImporterMaterialImportMode.None;
            if (path == CastleGuardModel)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importAnimation = animated;
            importer.animationType = !animated ? ModelImporterAnimationType.None
                : path.StartsWith("Assets/Art/Characters/", StringComparison.Ordinal) ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
            if (path.StartsWith("Assets/Art/Borderwood/", StringComparison.Ordinal))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.importAnimation = false;
                if (animated) importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                if (animated && !name.StartsWith("SK_Scout_") && !name.Contains("Bear") && !name.Contains("Wolf"))
                    importer.animationType = ModelImporterAnimationType.Human;
            }
            importer.generateSecondaryUV = !animated && path.StartsWith("Assets/Art/Environment/", StringComparison.Ordinal);
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (assetPath.StartsWith("Assets/Art/Borderwood/", StringComparison.Ordinal))
            {
                if (material.name == "Dusk_Locks pigment")
                {
                    // The fibre ribbons carry the artist's root-to-tip colour on their vertices.
                    material.shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
                    material.SetColor("_BaseColor", Color.white);
                    material.SetColor("_SpecColor", Color.black);
                    material.SetFloat("_Smoothness", .12f);
                    material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                    return;
                }
                var color = material.color;
                var metal = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;
                var gloss = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : .28f;
                material.shader = Shader.Find("Universal Render Pipeline/Lit");
                bool actor = System.IO.Path.GetFileName(assetPath).StartsWith("SK_", StringComparison.Ordinal);
                material.SetColor("_BaseColor", actor ? color.gamma : color);
                material.SetFloat("_Metallic", metal);
                material.SetFloat("_Smoothness", gloss);
                return;
            }
            if (assetPath != CastleGuardModel)
                return;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null && material.shader != shader)
            {
                Color color = material.color;
                material.shader = shader;
                material.SetColor("_BaseColor", color);
            }

            (float metallic, float smoothness) = material.name switch
            {
                "Guard_BlackenedSteel" => (0.76f, 0.65f),
                "Guard_BurnishedSteel" => (0.8f, 0.72f),
                "Guard_AntiqueBrass" => (0.72f, 0.66f),
                "Guard_Chainmail" => (0.58f, 0.43f),
                "Guard_Leather" => (0f, 0.32f),
                "Guard_Oxblood" => (0f, 0.18f),
                _ => (0f, 0.1f)
            };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat(material.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", smoothness);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/Textures/", StringComparison.Ordinal) || !assetImporter.importSettingsMissing) return;
            ConfigureTexture((TextureImporter)assetImporter, assetPath);
        }
        public static void ConfigureTexture(TextureImporter importer, string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool normal = name.EndsWith("_Normal", StringComparison.OrdinalIgnoreCase);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = name.EndsWith("_BaseColor", StringComparison.OrdinalIgnoreCase) || name.EndsWith("_Emission", StringComparison.OrdinalIgnoreCase);
            importer.mipmapEnabled = true; importer.isReadable = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
        }
    }
}

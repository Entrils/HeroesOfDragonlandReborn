using System;
using System.Linq;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.World.Camps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.World.Editor
{
    internal static class TutorialPresentationSetup
    {
        private const string Data = "Assets/Game/Data/";
        private const string Tutorial = Data + "Tutorial/";
        private const string Battlefield = Data + "Battlefield/";
        private const string Scout = "Assets/Art/Characters/Prefabs/PV_BorderScout.prefab";

        [MenuItem("Dragonland/Setup/Refresh Training Presentation")]
        public static void RefreshScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before updating training.");
            var scene = SceneManager.GetSceneByPath(TutorialProgress.ScenePath);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (alreadyOpen && scene.isDirty)
                throw new InvalidOperationException("Save Training Grounds before updating it.");
            if (!alreadyOpen)
                scene = EditorSceneManager.OpenScene(TutorialProgress.ScenePath, OpenSceneMode.Additive);
            try
            {
                var player = scene.GetRootGameObjects().Select(root => root.GetComponent<PlayerController>()).First(value => value != null);
                ConfigurePlayer(player.gameObject);
                ConfigureCamp(Load<CampDefinition>(Tutorial + "TrainingCamp.asset"));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (!alreadyOpen && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
            }
        }

        internal static void ConfigurePlayer(GameObject player)
        {
            var old = player.GetComponentInChildren<CharacterVisual>(true);
            var visual = old != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject) == Scout
                ? old : ((GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Scout), player.transform))
                    .GetComponentInChildren<CharacterVisual>(true);
            foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
                if (renderer.transform.parent == player.transform && renderer.name == "Trainee body") renderer.enabled = false;

            var source = Load<GameObject>(Battlefield + "BattlefieldPlayer.prefab").GetComponent<CharacterEquipmentVisual>();
            var equipment = GetOrAdd<CharacterEquipmentVisual>(player);
            Set(equipment, "visual", visual);
            Set(equipment, "visualCatalog", source.Catalog);
            var hair = new SerializedObject(source).FindProperty("hairRenderer").objectReferenceValue as Renderer;
            Set(equipment, "hairRenderer", hair == null ? null : visual.GetComponentsInChildren<Renderer>(true)
                .FirstOrDefault(candidate => candidate.name == hair.name));
            Set(GetOrAdd<LocalCharacterVisual>(player), "visual", visual);
            ConfigureTrainingEffects(player);
            if (old != null && old != visual)
                Undo.DestroyObjectImmediate(PrefabUtility.GetNearestPrefabInstanceRoot(old.gameObject) ?? old.gameObject);
        }

        internal static void ConfigureCamp(CampDefinition camp)
        {
            var data = new SerializedObject(camp);
            var enemies = data.FindProperty("enemies");
            enemies.arraySize = 1;
            var member = enemies.GetArrayElementAtIndex(0);
            member.FindPropertyRelative("count").intValue = 1;
            member.FindPropertyRelative("prefab").objectReferenceValue = CampWolf();
            member.FindPropertyRelative("definition").objectReferenceValue = Load<EnemyDefinition>(Data + "Enemies/Wolf.asset");
            data.FindProperty("chestPrefab").objectReferenceValue = ChestPrefab();
            data.ApplyModifiedPropertiesWithoutUndo();
            if (!camp.TryValidate(out var error)) throw new InvalidOperationException(error);
        }

        private static EnemyBrain CampWolf()
        {
            const string path = Tutorial + "TrainingCampWolf.prefab";
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (saved != null) return saved.GetComponent<EnemyBrain>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Game/AI/Prefabs/TestBandit.prefab"));
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                instance.name = "TrainingCampWolf";
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                instance.GetComponent<EnemyDebugVisual>().enabled = false;
                var source = Load<GameObject>(Battlefield + "LowWolf.prefab").GetComponent<EnemyModelAnimation>();
                var sourceAnimator = (Animator)new SerializedObject(source).FindProperty("animator").objectReferenceValue;
                var model = AddProductionModel(sourceAnimator.gameObject, instance.transform);
                var animation = instance.AddComponent<EnemyModelAnimation>();
                EditorUtility.CopySerialized(source, animation);
                Set(animation, "animator", model.GetComponent<Animator>());
                Set(instance.GetComponent<EnemyBrain>(), "definition", Load<EnemyDefinition>(Data + "Enemies/Wolf.asset"));
                return Save(instance, path).GetComponent<EnemyBrain>();
            }
            finally { Object.DestroyImmediate(instance); }
        }

        internal static LootChest ChestPrefab()
        {
            const string path = Tutorial + "TrainingLootChest.prefab";
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (saved != null) return saved.GetComponent<LootChest>();
            var instance = new GameObject("TrainingLootChest");
            try
            {
                var source = Load<GameObject>(Battlefield + "LowChest.prefab");
                EditorUtility.CopySerialized(source.GetComponent<BoxCollider>(), instance.AddComponent<BoxCollider>());
                var chest = instance.AddComponent<LootChest>();
                Set(chest, "lootTable", Load<Items.LootTable>(Data + "TestChestLoot.asset"));
                var model = AddProductionModel(source.transform.Find("Production visual").gameObject, instance.transform);
                var visual = instance.AddComponent<LootChestVisual>();
                EditorUtility.CopySerialized(source.GetComponent<LootChestVisual>(), visual);
                Set(visual, "lidPivot", model.transform.Find("CampChest_Lid"));
                Set(visual, "label", null);
                return Save(instance, path).GetComponent<LootChest>();
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static GameObject AddProductionModel(GameObject source, Transform parent)
        {
            var modelAsset = PrefabUtility.GetCorrespondingObjectFromSource(source);
            if (modelAsset == null) throw new InvalidOperationException("Production model is missing its source prefab.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, parent);
            model.name = source.name;
            model.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            model.transform.localScale = source.transform.localScale;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var sourceRenderer = source.GetComponentsInChildren<Renderer>(true).Single(candidate => candidate.name == renderer.name);
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
            }
            return model;
        }

        private static GameObject Save(GameObject instance, string path) =>
            PrefabUtility.SaveAsPrefabAsset(instance, path) ?? throw new InvalidOperationException("Cannot save " + path);

        internal static void ConfigureTrainingEffects(GameObject player)
        {
            var ability = player.GetComponent<HeroesOfDragonland.Abilities.AbilityPresentation>();
            if (!ability) return;
            var pool = player.scene.GetRootGameObjects().Select(root => root.GetComponent<VfxPool>()).FirstOrDefault(p => p);
            if (!pool)
            {
                var root = new GameObject("Training VFX");
                Undo.RegisterCreatedObjectUndo(root, "Add training effects");
                SceneManager.MoveGameObjectToScene(root, player.scene);
                pool = GetOrAdd<VfxPool>(root);
            }
            Set(pool, "catalog", Load<VfxCatalog>(HeroesOfDragonland.Art.Editor.GameplayVfxSetup.CatalogPath));
            Set(GetOrAdd<ActorVfxPresentation>(player), "localPool", pool);
            var data = new SerializedObject(ability);
            data.FindProperty("externalVfx").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T GetOrAdd<T>(GameObject owner) where T : Component =>
            owner.TryGetComponent<T>(out var existing) ? existing : Undo.AddComponent<T>(owner);

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing " + path);

        private static void Set(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

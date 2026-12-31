using System;
using System.Linq;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.UI;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.World.Editor
{
    public static class TutorialCourseSetup
    {
        [MenuItem("Dragonland/Setup/Refresh Training Course")]
        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            var scene = SceneManager.GetSceneByPath(TutorialProgress.ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(TutorialProgress.ScenePath, OpenSceneMode.Additive);
            if (scene.isDirty) throw new InvalidOperationException("Save TrainingGrounds first.");
            try
            {
                Install(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save training.");
            }
            finally { if (opened && !scene.isDirty) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static void Install(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var objects = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => objects.Single(t => t.name == name);
            var flow = roots.Select(r => r.GetComponent<TutorialFlow>()).Single(f => f);
            var player = roots.Select(r => r.GetComponent<PlayerController>()).Single(p => p);
            var settings = Load<PanelSettings>("Game/Data/MultiplayerFortress/GameplayHudPanel.asset");
            void Window<T>(string name, float order) where T : Component
            {
                var component = flow.GetComponentInChildren<T>(true);
                if (!component)
                {
                    var child = new GameObject(name);
                    child.transform.SetParent(flow.transform, false);
                    child.AddComponent<UIDocument>();
                    component = child.AddComponent<T>();
                }
                var document = component.GetComponent<UIDocument>();
                document.panelSettings = settings;
                document.sortingOrder = order;
            }
            Window<GameplayHudView>("Gameplay HUD", 0);
            Window<InventoryEquipmentPresenter>("Inventory and Equipment UI", 10);
            Window<SessionSkillsPanel>("Session Skills UI", 11);
            Set(player.GetComponent<SessionSkills>(), "tree", Load<SkillTreeDefinition>("Game/Data/Skills/SessionSkillTree.asset"));
            Set(flow, "balance", Load<MatchBalanceConfig>("Game/Data/Battlefield/MatchBalance.asset"));
            Set(flow, "scroll", Load<ItemDefinition>("Game/Data/Items/TowerScroll.asset"));
            var home = flow.GetComponentInChildren<TeamSpawnArea>();
            if (!home)
            {
                var baseRoot = new GameObject("Training base");
                baseRoot.transform.SetParent(flow.transform, false);
                baseRoot.transform.position = new Vector3(0, 0, 3.5f);
                home = baseRoot.AddComponent<TeamSpawnArea>();
            }
            var zone = new SerializedObject(home);
            zone.FindProperty("team").intValue = (int)TeamId.TeamA;
            zone.FindProperty("size").vector2Value = new Vector2(24, 17);
            zone.ApplyModifiedPropertiesWithoutUndo();
            Set(flow, "home", home);
            var service = flow.GetComponent<GameAudioService>() ?? flow.gameObject.AddComponent<GameAudioService>();
            Set(service, "catalog", AssetDatabase.LoadAssetAtPath<AudioCatalog>(HeroesOfDragonland.Art.Editor.AudioSystemSetup.CatalogPath));
            Set(service, "listener", Find("Training camera"));
            if (!flow.GetComponent<AudioPreferences>()) flow.gameObject.AddComponent<AudioPreferences>();
            var arena = flow.GetComponent<TutorialArena>() ?? flow.gameObject.AddComponent<TutorialArena>();
            Set(arena, "sun", Find("Sun").GetComponent<Light>());
            Set(arena, "courtyard", Find("Courtyard"));
            Set(arena, "boundary", Find("Camp boundary"));
            Set(arena, "stone", Load<Material>("Art/Borderwood/BorderwoodAccents.mat"));
            Set(arena, "terrain", Load<Material>("Art/Borderwood/BorderwoodGround.mat"));
            void Prop(string key, string name) => Set(arena, key, Load<GameObject>("Art/Environment/Prefabs/" + name + ".prefab"));
            var data = new SerializedObject(arena);
            var guides = data.FindProperty("wallGuides");
            var walls = new[] { "East wall", "West wall", "Rear wall", "Far wall", "Fortress west wall", "Fortress east wall" };
            guides.arraySize = walls.Length;
            for (int i = 0; i < walls.Length; i++)
                guides.GetArrayElementAtIndex(i).objectReferenceValue = Find(walls[i]).GetComponent<Renderer>();
            data.ApplyModifiedPropertiesWithoutUndo();
            Prop("tree", "AncientForest/SM_AF_TreeAncient01");
            Prop("grass", "AncientForest/SM_AF_GrassClump01");
            Prop("rocks", "AncientForest/SM_AF_Rock02");
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/" + path) ?? throw new InvalidOperationException(path);

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

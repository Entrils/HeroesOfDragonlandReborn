using System;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.UI;
using HeroesOfDragonland.World.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        if (Application.isPlaying) throw new Exception("Use Edit Mode.");
        Validate("Assets/Game/Data/Battlefield/BattlefieldPlayer.prefab", "Assets/Scenes/DragonlandBattlefield.unity");
        Validate(SessionSkillsSceneBuilder.PlayerPath, MultiplayerFortressSceneBuilder.ScenePath);
        if (Resources.Load<StyleSheet>("Dragonland/SkillTree") == null) throw new Exception("Missing skill stylesheet.");
        result.Log("PASS: battlefield and fortress trees, 21 definitions, 5 active skills, 4 specializations and UI references.");
    }

    private static void Validate(string path, string scenePath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || prefab.GetComponent<SessionSkills>() == null || prefab.GetComponent("NetworkSessionSkills") == null
            || prefab.GetComponent("NetworkSessionProgression") == null || prefab.GetComponent<SessionProgression>() == null)
            throw new Exception("Missing skill/progression components on the spawn prefab.");
        var tree = new SerializedObject(prefab.GetComponent<SessionSkills>()).FindProperty("tree").objectReferenceValue as SkillTreeDefinition;
        if (tree == null || tree.Count != 21 || !tree.IsValid()) throw new Exception("Invalid tree on " + path);
        int active = 0;
        for (int i = 0; i < tree.Count; i++)
        {
            var skill = tree.GetNode(i);
            if (skill.Kind == SkillKind.Active) active++;
            if (skill.IsSpecialization != (i >= 17) || i >= 17 && (int)skill.Branch != i - 17)
                throw new Exception("Invalid specialization index " + i);
        }
        if (active != 5) throw new Exception("Unexpected hotbar size.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        int count = 0;
        try
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var panel in root.GetComponentsInChildren<SessionSkillsPanel>(true))
                {
                    count++;
                    var bootstrap = panel.GetComponentInParent<MultiplayerBootstrap>();
                    if (bootstrap == null || bootstrap.GetComponent<LocalGameplayInputGate>() == null
                        || bootstrap.GetComponent<SessionSkillsAcceptanceProbe>() == null
                        || new SerializedObject(panel).FindProperty("bootstrap").objectReferenceValue != bootstrap)
                        throw new Exception("Skill panel must reference its bootstrap, gate and opt-in test probe.");
                    var player = new SerializedObject(bootstrap).FindProperty("playerPrefab").objectReferenceValue as Component;
                    if (player == null || AssetDatabase.GetAssetPath(player) != path
                        || player.GetComponent("NetworkSessionSkills") == null)
                        throw new Exception("Scene must spawn the authored skill prefab.");
                    var document = panel.GetComponent<UIDocument>();
                    if (document.panelSettings == null || document.panelSettings.themeStyleSheet == null || document.sortingOrder != 11)
                        throw new Exception("Missing skill theme or overlay order.");
                }
            if (count != 1) throw new Exception("Expected exactly one skill panel.");
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}

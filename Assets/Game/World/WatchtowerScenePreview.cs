#if UNITY_EDITOR
using HeroesOfDragonland.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    // Draw only in Scene view. NetworkMatch owns the actual towers, damage and navigation.
    [InitializeOnLoad]
    internal static class WatchtowerScenePreview
    {
        private const string Blue = "Heroes of Dragonland/Map/Frame Blue Watchtower";
        private const string Red = "Heroes of Dragonland/Map/Frame Red Watchtower";
        private static readonly Mesh[] meshes = new Mesh[2];
        private static Material masonry;

        static WatchtowerScenePreview()
        {
            SceneView.beforeSceneGui += Draw;
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Release();
            };
        }

        [MenuItem(Blue, true), MenuItem(Red, true)]
        private static bool OnBattlefield() =>
            SceneManager.GetActiveScene().path == TutorialProgress.BattlefieldPath &&
            PrefabStageUtility.GetCurrentPrefabStage() == null;

        private static Vector3 Position(bool blue) =>
            Vector3.forward * (blue ? WatchtowerRules.Flank : -WatchtowerRules.Flank);

        [MenuItem(Blue)] private static void FrameBlue() => Frame(true);
        [MenuItem(Red)] private static void FrameRed() => Frame(false);

        private static void Frame(bool blue)
        {
            var view = EditorWindow.GetWindow<SceneView>();
            view.LookAt(Position(blue) + Vector3.up * 4, Quaternion.Euler(12, blue ? -24 : 156, 0), 6, false, true);
            view.Repaint();
        }

        private static void Draw(SceneView view)
        {
            if (Event.current.type != EventType.Repaint || EditorApplication.isPlayingOrWillChangePlaymode ||
                !OnBattlefield()) return;
            if (!masonry)
            {
                var outworks = Resources.Load<GameObject>("BorderwoodOutworks");
                if (outworks) masonry = outworks.GetComponentInChildren<MeshRenderer>()?.sharedMaterial;
                if (!masonry) return;
            }
            for (int i = 0; i < meshes.Length; i++)
            {
                bool blue = i == 0;
                if (!meshes[i])
                {
                    var form = new WatchtowerGeometry();
                    form.Build(blue, false);
                    meshes[i] = WatchtowerView.Bake(form, "Watchtower preview");
                    meshes[i].hideFlags = HideFlags.HideAndDontSave;
                }
                var rotation = blue ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
                Graphics.RenderMesh(new RenderParams(masonry) { camera = view.camera }, meshes[i], 0,
                    Matrix4x4.TRS(Position(blue), rotation, Vector3.one));
            }
        }

        private static void Release()
        {
            foreach (var mesh in meshes) if (mesh) Object.DestroyImmediate(mesh);
            masonry = null;
        }
    }
}
#endif

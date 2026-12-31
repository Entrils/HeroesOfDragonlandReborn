#if UNITY_EDITOR || DEBUG
using System.Collections;
using System.IO;
using System.Linq;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HeroesOfDragonland.UI
{
    // An opt-in diagnostic session only. Its windows include intentional rendering changes.
    public sealed partial class PlaytestDiagnostics
    {
        private IEnumerator AuditGeometry()
        {
            while (Recording && previousPhase != MatchPhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(3);
            var view = Camera.main;
            if (!Recording || !view || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline)
                yield break;
            var data = view.GetUniversalAdditionalCameraData();
            var shadows = data.renderShadows;
            var bias = QualitySettings.lodBias;
            var threshold = QualitySettings.meshLodThreshold;
            var cascades = pipeline.shadowCascadeCount;
            var shadowDistance = pipeline.shadowDistance;
            var skins = FindObjectsByType<SkinnedMeshRenderer>().Where(r => r.enabled && !r.forceRenderingOff).ToArray();
            var directory = Path.GetDirectoryName(Application.consoleLogPath);
            Debug.Log($"[Geometry] camera={view.name} position={view.transform.position} skins={skins.Length} bias={bias} threshold={threshold} cascades={cascades} shadows={shadows}");
            try
            {
                yield return Measure("full", directory);
                data.renderShadows = false;
                yield return Measure("no-shadows");
                foreach (var skin in skins) if (skin) skin.forceRenderingOff = true;
                yield return Measure("no-shadows-no-skins");
                data.renderShadows = shadows;
                yield return Measure("no-skins");
                foreach (var skin in skins) if (skin) skin.forceRenderingOff = false;
                // Isolate geometry and shadow coverage. Keep textures, scaling and AA identical.
                foreach (var tier in new[] { 0, 1, 2, 3 })
                {
                    Presentation.VideoRuntime.ApplyGeometry(Profiles.VideoDetail.Preset(tier), pipeline);
                    yield return Measure("geometry-" + tier, directory);
                }
            }
            finally
            {
                foreach (var skin in skins) if (skin) skin.forceRenderingOff = false;
                QualitySettings.lodBias = bias;
                QualitySettings.meshLodThreshold = threshold;
                if (pipeline)
                {
                    pipeline.shadowCascadeCount = cascades;
                    pipeline.shadowDistance = shadowDistance;
                }
                if (data) data.renderShadows = shadows;
            }
            yield return Measure("restored");
            yield return Viewpoint(view, directory, "crossing", new Vector3(-12, 4, 0), new Vector3(12, 1, 0));
            yield return Viewpoint(view, directory, "flank", new Vector3(-10, 4, 32), new Vector3(0, 3, 40.5f));
            yield return Viewpoint(view, directory, "approach", new Vector3(17, 3, 0), new Vector3(30, 2, 0));
            yield return null;
            Debug.Log("[Geometry] DONE");
        }

        private IEnumerator Viewpoint(Camera view, string directory, string label, Vector3 position, Vector3 lookAt)
        {
            // Render a diagnostic angle without changing the follow target or the gameplay input.
            var rotation = Quaternion.LookRotation(lookAt - position);
            var original = new Pose(view.transform.position, view.transform.rotation);
            void Before(ScriptableRenderContext context, Camera camera)
            {
                if (camera != view) return;
                original = new Pose(camera.transform.position, camera.transform.rotation);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
            void After(ScriptableRenderContext context, Camera camera)
            {
                if (camera == view) camera.transform.SetPositionAndRotation(original.position, original.rotation);
            }
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
            try { yield return Measure(label, directory); }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Before;
                RenderPipelineManager.endCameraRendering -= After;
            }
        }

        private IEnumerator Measure(string mode, string directory = null)
        {
            for (int i = 0; i < 10; ++i) yield return null;
            var samples = new long[21];
            for (int i = 0; i < samples.Length; ++i)
            {
                yield return null;
                if (triangles.Valid && triangles.Count > 0) samples[i] = triangles.LastValue;
            }
            System.Array.Sort(samples);
            Debug.Log($"[Geometry] mode={mode} median={samples[10]} p95={samples[19]}");
            if (!string.IsNullOrEmpty(directory))
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, mode + ".png"));
        }
    }
}
#endif

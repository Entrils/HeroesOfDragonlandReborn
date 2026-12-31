using System;
using System.Linq;
using HeroesOfDragonland.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Art.Editor
{
    public static class BorderwoodDressingValidation
    {
        private static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException("Borderwood: " + reason);
        }

        [MenuItem("Heroes of Dragonland/Map/Validate M121 dressing (Play Mode)")]
        public static void Run()
        {
            var scene = SceneManager.GetActiveScene();
            Check(Application.isPlaying && scene.name == "DragonlandBattlefield", "Start the battlefield in Play Mode.");
            var terrain = scene.GetRootGameObjects().Single(x => x.name.StartsWith("Battlefield | Borderwood"));
            var ground = terrain.transform.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            Check(ground.shader.isSupported && !ShaderUtil.ShaderHasError(ground.shader), "Surface shader");
            foreach (var key in new[] { "_Track", "_StoneNormal", "_DirtNormal" })
                Check(ground.HasProperty(key) && ground.GetTexture(key), key);
            var gates = terrain.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "SM_EclipseGatehouse").ToArray();
            Check(gates.Length == 2, "Both gatehouses required");
            foreach (var gate in gates) CheckPassage(gate);
            var root = terrain.transform.Find("Borderwood | horizon and landmarks");
            int vertices = 0;
            foreach (string half in new[] { "East", "West" })
            foreach (string part in new[] { "Keep", "North", "South" })
            {
                string id = "BW_" + half + part;
                var node = root.Find(id);
                Check(node && !node.TryGetComponent<Collider>(out _), id + " must be visual only");
                var mesh = node.GetComponent<MeshFilter>().sharedMesh;
                Check(mesh && mesh.vertexCount > 0 && node.GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_DETAIL"), id);
                vertices += mesh.vertexCount;
            }
            // The camera creates transient lights with DontSave, excluded from FindObjectsByType.
            var fires = scene.GetRootGameObjects().Where(o => o.name == "Gate firelight")
                .Select(o => o.GetComponent<Light>()).ToArray();
            Check(fires.Length == BorderwoodFires.Count, "Gate light count");
            for (int i = 0; i < BorderwoodFires.Count; i++)
            {
                var p = BorderwoodFires.Gate(i);
                var light = fires.Single(l => Vector3.Distance(l.transform.position, p + Vector3.up * .12f) < .01f);
                Check(light.shadows == LightShadows.None && Mathf.Abs(p.z) > 3.75f, "Keep passage clear");
                Check((BorderwoodFires.Gate(i ^ 3) + p - Vector3.up * (2 * p.y)).sqrMagnitude < .001f, "Paired sockets");
            }
            Check(RenderSettings.fog && RenderSettings.fogStartDistance >= 20 && RenderSettings.fogEndDistance > 80, "Combat visibility");
            Debug.Log($"[M121] PASS. Six scenery meshes, {vertices} vertices, {fires.Length} sconces, route and normal maps.");
        }

        private static void CheckPassage(MeshFilter gate)
        {
            var mesh = gate.sharedMesh;
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var positions = new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(positions);
            Check(mesh.lodCount >= 2, "Reimport SM_EclipseGatehouse.fbx to generate the cleared arch at every distance.");
            for (int lod = 0; lod < mesh.lodCount; lod++)
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                using var indices = new Unity.Collections.NativeArray<int>((int)mesh.GetLod(sub, lod).indexCount, Unity.Collections.Allocator.Temp);
                data[0].GetIndices(indices, sub, lod, true);
                foreach (int i in indices)
                {
                    var p = gate.transform.TransformPoint(positions[i]);
                    Check(Mathf.Abs(p.z) > 2.5f || p.y > 3.5f, "Reimport SM_EclipseGatehouse.fbx to clear the static gate insert.");
                }
            }
        }
    }
}

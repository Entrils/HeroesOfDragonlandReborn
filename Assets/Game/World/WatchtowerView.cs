using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // One static draw per tower and one reusable flight mesh. No gameplay colliders on the art.
    internal sealed class WatchtowerView : MonoBehaviour
    {
        private MeshFilter body;
        private Mesh standing, fallen, projectile;
        private Transform shaft;
        private Vector3 end;

        internal void Build(Material material, bool blue)
        {
            body = Part("Fortified keep", material);
            if (blue) body.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var form = new WatchtowerGeometry();
            form.Build(blue, false);
            standing = Bake(form, "Watchtower");
            form = new WatchtowerGeometry();
            form.Build(blue, true);
            fallen = Bake(form, "Broken masonry");
            form = new WatchtowerGeometry();
            form.Arrow();
            var flight = Part("Watchtower arrow", material);
            projectile = flight.sharedMesh = Bake(form, "Iron arrow");
            shaft = flight.transform;
            StopArrow();
        }

        private MeshFilter Part(string title, Material material)
        {
            var part = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part.GetComponent<MeshFilter>();
        }

        internal static Mesh Bake(WatchtowerGeometry data, string title)
        {
            var vertices = new Vector3[data.Points.Count];
            var colors = new Color32[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var point = data.Points[i];
                vertices[i] = new Vector3(point.X, point.Y, point.Z);
                uint c = data.Tints[i];
                colors[i] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));
            }
            var mesh = new Mesh { name = title, vertices = vertices, colors32 = colors };
            mesh.SetTriangles(data.Faces, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void SetStanding(bool intact)
        {
            body.sharedMesh = intact ? standing : fallen;
            if (!intact) StopArrow();
        }

        internal void Launch(Vector3 start, Vector3 target)
        {
            if ((target - start).sqrMagnitude < .001f) return;
            end = target;
            shaft.SetPositionAndRotation(start, Quaternion.LookRotation(end - start));
            shaft.gameObject.SetActive(true);
            enabled = true;
        }

        private void Update()
        {
            shaft.position = Vector3.MoveTowards(shaft.position, end, Time.deltaTime * WatchtowerRules.ArrowSpeed);
            if (shaft.position == end) StopArrow();
        }

        internal void StopArrow()
        {
            shaft.gameObject.SetActive(false);
            enabled = false;
        }

        private void OnDestroy()
        {
            if (standing) Destroy(standing);
            if (fallen) Destroy(fallen);
            if (projectile) Destroy(projectile);
        }
    }
}

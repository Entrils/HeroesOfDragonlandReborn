using HeroesOfDragonland.Multiplayer;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.World
{
    // Dress the existing baked arena without changing the combat lanes or the gate blockers.
    public sealed class TutorialArena : MonoBehaviour
    {
        [SerializeField] private GameObject tree, grass, rocks;
        [SerializeField] private Material stone, terrain;
        [SerializeField] private Transform courtyard, boundary;
        [SerializeField] private Light sun;
        [SerializeField] private Renderer[] wallGuides;
        private Mesh masonry;
        internal Transform Tower { get; private set; }
        internal Vector3 Landing => Tower.position + Tower.forward * WatchtowerRules.LandingDistance + Vector3.up * .03f;

        private void Awake()
        {
            Tower = new GameObject("Training watchtower").transform;
            Tower.SetParent(transform, false);
            Tower.SetPositionAndRotation(new Vector3(-8.5f, 0, 15), Quaternion.Euler(0, 90, 0));
            // The blue mesh turns 180 degrees in WatchtowerView.
            var visual = new GameObject("Blue standard").transform;
            visual.SetParent(Tower, false);
            visual.localRotation = Quaternion.Euler(0, 180, 0);
            var view = visual.gameObject.AddComponent<WatchtowerView>();
            view.Build(stone, true);
            view.SetStanding(true);
            var solid = Tower.gameObject.AddComponent<CapsuleCollider>();
            solid.center = Vector3.up * 3.1f;
            solid.height = 7.3f;
            solid.radius = WatchtowerRules.Radius;
            var obstacle = Tower.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = Vector3.up * 3;
            obstacle.height = 6;
            obstacle.radius = solid.radius;
            obstacle.carving = true;
            foreach (int side in new[] { -1, 1 })
            {
                var keep = gameObject.AddComponent<BoxCollider>();
                keep.center = TutorialRamparts.KeepCenter(side);
                keep.size = new Vector3(4, 7, 4);
            }
            if (Application.isBatchMode) return;

            sun.color = new Color(1, .84f, .65f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.47f, .56f, .66f);
            RenderSettings.fogDensity = .018f;
            courtyard.GetComponent<Renderer>().sharedMaterial = terrain;
            boundary.GetComponent<Renderer>().enabled = false;

            foreach (var guide in wallGuides) guide.enabled = false;
            masonry = new TutorialRamparts().Build();
            var walls = new GameObject("Training ramparts", typeof(MeshFilter), typeof(MeshRenderer));
            walls.transform.SetParent(transform, false);
            walls.GetComponent<MeshFilter>().sharedMesh = masonry;
            walls.GetComponent<MeshRenderer>().sharedMaterial = stone;
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 9; i++)
                {
                    int z = i * 4 - 3;
                    Prop(tree, new Vector3(side * (15 + i % 3), 0, z), i * 137, Vector3.one * (1.2f + i % 4 * .27f));
                    Prop(rocks, new Vector3(side * 14.6f, 0, z), i * 42, Vector3.one * 2.2f);
                }
                for (int i = 0; i < 6; i++)
                {
                    int x = i * 4 - 10;
                    Prop(tree, new Vector3(x, 0, 13 + side * (21 + i % 2)), i * 97, Vector3.one * (1.4f + i % 3 * .4f));
                }
                for (int i = 0; i < 38; i++)
                {
                    float x = 2.6f + Mathf.PerlinNoise(i * .83f, 3) * 8.6f;
                    Prop(grass, new Vector3(x * side, 0, -3 + i * .87f), i * 123, Vector3.one * (.55f + i % 5 * .18f));
                }
            }
        }

        private void OnDestroy()
        {
            if (masonry) Destroy(masonry);
        }

        private void Prop(GameObject source, Vector3 position, float angle, Vector3 scale)
        {
            var model = source.GetComponentInChildren<MeshFilter>();
            var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.transform.SetPositionAndRotation(position, Quaternion.Euler(0, angle, 0));
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = model.sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = model.GetComponent<Renderer>().sharedMaterials;
        }
    }
}

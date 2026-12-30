using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    // One slot on the round owner, no standalone network identity or client hit RPC.
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider), typeof(NavMeshObstacle), typeof(MeshFilter))]
    public sealed class BreakableCover : MonoBehaviour, IDamageable
    {
        [SerializeField] private int slot;
        [SerializeField] private byte durability;
        [SerializeField] private Mesh chipped, rubble, shard;
        private MeshFilter filter;
        private BoxCollider solid;
        private NavMeshObstacle obstacle;
        private Mesh intact;
        private StructureDamageView wear;
        private NetworkMatch match;
        private GameAudioService audioService;
        private byte damage;
        private float effectEnd;
        private RenderParams fragments;
        public int Slot => slot;
        public int Durability => durability;
        public bool IsAlive => damage < durability;
        public int Remaining => durability - damage;

#if UNITY_EDITOR
        public void Configure(int index, byte strength, Mesh worn, Mesh ruins, Mesh fragment)
        {
            slot = index; durability = strength; chipped = worn; rubble = ruins; shard = fragment;
        }
#endif
        internal void Bind(NetworkMatch owner, GameAudioService audio)
        {
            match = owner;
            audioService = audio;
            filter = GetComponent<MeshFilter>();
            intact = filter.sharedMesh;
            solid = GetComponent<BoxCollider>();
            wear = StructureDamageView.Attach(this, audio, null, solid.size);
            obstacle = GetComponent<NavMeshObstacle>();
            enabled = false; // Update only runs during a short burst of local fragments.
        }

        public float TakeDamage(float amount, GameObject source)
            => match != null && IsAlive ? match.StrikeCover(this, amount, source) : 0;

        internal void Apply(byte value, bool feedback)
        {
            if (value == damage) return;
            bool struck = value > damage;
            damage = value;
            solid.enabled = obstacle.enabled = IsAlive;
            filter.sharedMesh = !IsAlive ? rubble : damage * 2 >= durability ? chipped : intact;
            wear?.Apply((float)Remaining / durability, feedback && struck);
            enabled = false;
            if (!struck || !feedback || Application.isBatchMode) return;
            if (audioService != null && IsAlive) audioService.Play(AudioCue.Hit,
                transform.position + solid.center, this);
            fragments = new RenderParams(GetComponent<MeshRenderer>().sharedMaterial)
            {
                worldBounds = new Bounds(transform.position, Vector3.one * 8),
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off
            };
            effectEnd = Time.time + .68f;
            enabled = true;
        }

        private void Update()
        {
            float t = .68f - (effectEnd - Time.time);
            if (t >= .68f) { enabled = false; return; }
            int count = IsAlive ? 4 : 15;
            for (int i = 0; i < count; i++)
            {
                float angle = 2.4f * i + slot;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float y = solid.center.y + (1.7f + .47f * (i % 5)) * t - 8.5f * t * t;
                if (y < 0) continue;
                var pos = transform.position + dir * (t * (1.3f + i % 3 * .66f)) + Vector3.up * y;
                var turn = Quaternion.Euler(i * 35 + 500 * t, 80 * i, 690 * t);
                float size = (IsAlive ? .45f : 1f) * (1 - t);
                Graphics.RenderMesh(fragments, shard, 0, Matrix4x4.TRS(pos, turn, Vector3.one * size));
            }
        }
    }
}

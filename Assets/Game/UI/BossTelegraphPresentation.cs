using HeroesOfDragonland.AI;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkEnemy))]
    public sealed class BossTelegraphPresentation : MonoBehaviour
    {
        private NetworkEnemy enemy;
        private NetworkCharacterStats stats;
        private LineRenderer outline, countdown, safe;
        private Material material;
        private Renderer body;
        private MaterialPropertyBlock tint;
        private const int Segments = 64;
        private void Awake()
        {
            body = transform.Find("Body")?.GetComponent<Renderer>(); tint = new MaterialPropertyBlock();
            enemy = GetComponent<NetworkEnemy>(); stats = GetComponent<NetworkCharacterStats>();
            material = new Material(Shader.Find("Sprites/Default"));
            outline = CreateLine("Boss attack warning", true);
            countdown = CreateLine("Boss windup progress", false);
            safe = CreateLine("Warden safe center", true);
        }
        private LineRenderer CreateLine(string label, bool loop)
        {
            var visual = new GameObject(label);
            visual.transform.SetParent(transform, false);
            var line = visual.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.loop = loop;
            line.enabled = false;
            return line;
        }
        private void LateUpdate()
        {
            outline.enabled = countdown.enabled = safe.enabled = false;
            if (enemy.Object == null || !enemy.Object.IsValid || stats.Dead || !NetworkMatch.AllowsGameplay(enemy.Runner)) return;
            var set = enemy.PresentedAttackSet;
            if (set == null || set.Count == 0) return;
            if (body != null && enemy.Definition.Boss != null)
            {
                body.GetPropertyBlock(tint);
                tint.SetColor("_BaseColor", enemy.BossPhase == BossPhase.FinalStand ? new Color(1, .39f, .045f)
                    : enemy.BossPhase == BossPhase.PhaseTwo ? new Color(.6f, .12f, .08f) : enemy.BossPhase == BossPhase.Transition ? new Color(1, .55f, .08f) : new Color(.3f, .36f, .4f));
                body.SetPropertyBlock(tint);
            }
            if (enemy.BossPhase == BossPhase.Transition && enemy.Definition.Boss != null)
            {
                outline.enabled = true; outline.positionCount = Segments + 1;
                outline.startWidth = outline.endWidth = .07f;
                outline.startColor = outline.endColor = new Color(.15f, .84f, .94f, .5f);
                float progress = Mathf.Clamp01(1 - enemy.BossTransitionRemaining / enemy.Definition.Boss.TransitionDuration);
                countdown.enabled = true;
                countdown.positionCount = Segments + 1;
                countdown.startWidth = countdown.endWidth = .18f;
                countdown.startColor = countdown.endColor = Color.Lerp(new Color(1, .8f, .25f), new Color(1, .23f, .06f), progress);
                // A close countdown ring distinguishes the phase change from a damaging stomp.
                for (int i = 0; i <= Segments; i++)
                {
                    float angle = i * 360f / Segments;
                    Vector3 middle = transform.position + Vector3.up * .13f;
                    outline.SetPosition(i, middle + Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward * 1.65f);
                    countdown.SetPosition(i, middle + Quaternion.AngleAxis(angle * progress, Vector3.up) * Vector3.forward * 1.65f);
                }
                return;
            }
            if (enemy.AttackSequence == 0) return;
            double time = enemy.HasStateAuthority ? enemy.Runner.LocalRenderTime : enemy.Runner.RemoteRenderTime;
            float age = (float)(time - enemy.AttackStartTick * (double)enemy.Runner.DeltaTime);
            var attack = set.Get(enemy.AttackIndex);
            if (age < 0 || age >= attack.Windup || (enemy.AttackEndTick != 0 && time >= enemy.AttackEndTick * (double)enemy.Runner.DeltaTime)) return;
            outline.enabled = true;
            outline.startWidth = outline.endWidth = Mathf.Lerp(.09f, .24f, age / attack.Windup);
            outline.startColor = outline.endColor = Color.Lerp(new Color(1, .65f, .05f), Color.red, age / attack.Windup);
            countdown.enabled = true;
            countdown.positionCount = Segments + 1;
            countdown.startWidth = countdown.endWidth = .09f;
            countdown.startColor = countdown.endColor = new Color(1, .9f, .52f, .85f);
            float front = Mathf.Lerp(attack.InnerRadius, attack.Radius, age / attack.Windup);
            if (attack.InnerRadius > 0)
            {
                safe.enabled = true;
                safe.positionCount = Segments + 1;
                safe.startWidth = safe.endWidth = .16f;
                safe.startColor = safe.endColor = new Color(.2f, 1, .75f);
            }
            bool circle = attack.Angle >= 359;
            outline.positionCount = Segments + 1 + (circle ? 0 : 1);
            Vector3 center = enemy.AttackOrigin + Vector3.up * .12f;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = -attack.Angle * .5f + attack.Angle * i / Segments;
                Vector3 ray = Quaternion.AngleAxis(angle, Vector3.up) * enemy.AttackForward;
                outline.SetPosition(i, center + ray * attack.Radius);
                if (safe.enabled) safe.SetPosition(i, center + ray * attack.InnerRadius);
                countdown.SetPosition(i, center + ray * front);
            }
            if (!circle) outline.SetPosition(Segments + 1, center);
        }
        private void OnDisable() { if (outline != null) outline.enabled = countdown.enabled = safe.enabled = false; }
        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}

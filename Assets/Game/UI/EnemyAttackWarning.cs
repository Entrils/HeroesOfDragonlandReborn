using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Each actor reuses a single line. Only accepted attack data controls the direction.
    internal sealed class EnemyAttackWarning
    {
        private readonly LineRenderer line;
        private readonly Material material;
        private readonly RaycastHit[] obstacles = new RaycastHit[12];

        internal EnemyAttackWarning(Transform actor)
        {
            var visual = new GameObject("Enemy attack warning");
            visual.transform.SetParent(actor, false);
            line = visual.AddComponent<LineRenderer>();
            material = new Material(Shader.Find("Sprites/Default"));
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.enabled = false;
        }

        internal void Hide() => line.enabled = false;
        internal void Dispose() => Object.Destroy(material);

        private void Show(int count, float width, Color color, bool loop = false)
        {
            line.loop = loop;
            line.positionCount = count;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.enabled = true;
        }

        internal void Rush(Vector3 start, Vector3 offset)
        {
            start += Vector3.up * .1f;
            Vector3 tip = start + offset;
            Vector3 wing = Vector3.Cross(Vector3.up, offset.normalized) * .44f;
            Vector3 neck = tip - offset.normalized * .65f;
            Show(5, .095f, new Color(1, .66f, .12f));
            line.SetPosition(0, start);
            line.SetPosition(1, tip);
            line.SetPosition(2, neck + wing);
            line.SetPosition(3, tip);
            line.SetPosition(4, neck - wing);
        }

        internal void Maul(Vector3 origin, Vector3 direction, float radius, float progress)
        {
            Show(26, .055f + progress * .1f, Color.Lerp(new Color(1, .6f, .05f), Color.red, progress), true);
            Vector3 center = origin + Vector3.up * .1f;
            line.SetPosition(0, center);
            for (int i = 0; i <= 24; i++)
                line.SetPosition(i + 1, center + Quaternion.AngleAxis(-60 + i * 5, Vector3.up) * direction * radius);
        }

        internal void Spell(Vector3 origin, Vector3 direction, float range, float progress)
        {
            Vector3 start = origin + Vector3.up;
            int count = Physics.SphereCastNonAlloc(start, .15f, direction, obstacles, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!obstacles[i].transform.IsChildOf(line.transform.parent))
                    range = Mathf.Min(range, obstacles[i].distance);
            Show(2, .035f + progress * .075f, Color.Lerp(new Color(.65f, .25f, 1, .55f), new Color(1, .72f, 1), progress));
            line.SetPosition(0, start);
            line.SetPosition(1, start + direction * range);
        }
    }
}

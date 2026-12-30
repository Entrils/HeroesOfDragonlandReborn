using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // One amber circlet with three raised facets, attached to the avatar for brush culling.
    internal sealed class WardenAura : MonoBehaviour
    {
        private Material amber;
        private LineRenderer band;

        private void Awake()
        {
            amber = new Material(Shader.Find("Sprites/Default"));
            band = new GameObject("Warden crown").AddComponent<LineRenderer>();
            band.transform.SetParent(transform, false);
            band.sharedMaterial = amber;
            band.useWorldSpace = false;
            band.loop = true;
            band.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            band.receiveShadows = false;
            band.positionCount = 72;
            band.startWidth = band.endWidth = .035f;
            for (int i = 0; i < 72; i++)
            {
                float angle = i * Mathf.PI / 36;
                float crest = Mathf.Max(0, 1 - Mathf.Abs(i % 24 - 12) / 3f);
                band.SetPosition(i, new Vector3(Mathf.Sin(angle) * .54f, .16f * crest, Mathf.Cos(angle) * .54f));
            }
        }

        private void OnEnable() => band.enabled = true;
        private void OnDisable() { if (band) band.enabled = false; }
        private void OnDestroy() { if (amber) Destroy(amber); }

        private void Update()
        {
            float wave = Mathf.Sin(Time.time * 3);
            band.transform.localPosition = Vector3.up * (-.73f + wave * .07f);
            band.transform.localRotation = Quaternion.Euler(0, Time.time * 56, 0);
            band.startColor = band.endColor = new Color(1, .72f + wave * .15f, .18f, .88f);
        }
    }
}

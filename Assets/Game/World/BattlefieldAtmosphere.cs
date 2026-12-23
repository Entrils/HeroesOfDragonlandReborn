using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.World
{
    // RenderSettings belongs to the active scene. Never borrow the menu's sky during additive loading.
    internal sealed class BattlefieldAtmosphere : System.IDisposable
    {
        private readonly Camera camera;
        private readonly BattlefieldParticles particles;
        private readonly Light[] gateLights = new Light[4];
        private Material sky, originalSky;
        private Light sun;
        private Quaternion rotation;
        private Color sunlight, zenith, horizon, ground, fog;
        private float intensity, shadowStrength, fogEnd;
        private bool applied;

        internal BattlefieldAtmosphere(Camera camera)
        {
            this.camera = camera;
            particles = new BattlefieldParticles(camera);
            if (camera.gameObject.scene == SceneManager.GetActiveScene()) Apply();
        }

        private void Apply()
        {
            originalSky = RenderSettings.skybox;
            var panorama = Resources.Load<Texture2D>("BorderwoodDusk");
            if (originalSky != null && originalSky.HasProperty("_NightSky") && panorama != null)
            {
                sky = new Material(originalSky) { name = "Borderwood dusk", hideFlags = HideFlags.DontSave };
                sky.SetTexture("_NightSky", panorama);
                RenderSettings.skybox = sky;
            }
            else Debug.LogWarning("Battlefield dusk panorama or sky material is missing.", camera);

            sun = RenderSettings.sun;
            if (sun != null)
            {
                rotation = sun.transform.rotation;
                sunlight = sun.color;
                intensity = sun.intensity;
                shadowStrength = sun.shadowStrength;
                sun.transform.rotation = Quaternion.Euler(22, -107, 0);
                sun.color = new Color(1f, .85f, .61f);
                sun.intensity = 1.65f;
                sun.shadowStrength = .78f;
            }

            // The authored battlefield uses trilight and linear fog starting at 24 metres.
            zenith = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            fogEnd = RenderSettings.fogEndDistance;
            RenderSettings.ambientSkyColor = new Color(.40f, .49f, .56f);
            RenderSettings.ambientEquatorColor = new Color(.315f, .35f, .35f);
            RenderSettings.ambientGroundColor = new Color(.21f, .18f, .15f);
            RenderSettings.fogColor = new Color(.46f, .497f, .491f);
            RenderSettings.fogEndDistance = 117.5f;

            for (int i = 0; i < gateLights.Length; i++)
            {
                var obj = new GameObject("Gate firelight") { hideFlags = HideFlags.DontSave };
                SceneManager.MoveGameObjectToScene(obj, camera.gameObject.scene);
                obj.transform.position = BattlefieldParticles.Gate(i) + Vector3.up * .15f;
                var light = gateLights[i] = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = 4.2f;
                light.color = new Color(1f, .59f, .22f);
                light.intensity = 2.4f;
            }
            applied = true;
        }

        internal void Draw()
        {
            if (camera.gameObject.scene != SceneManager.GetActiveScene()) return;
            if (!applied) Apply();
            bool visible = camera.isActiveAndEnabled;
            for (int i = 0; i < gateLights.Length; i++)
            {
                var light = gateLights[i];
                if (light == null) continue;
                float distance = Vector3.Distance(light.transform.position, camera.transform.position);
                float fade = visible ? Mathf.Clamp01((22f - distance) / 6f) : 0f;
                light.enabled = fade > 0;
                if (light.enabled)
                    light.intensity = fade * (2.4f + .38f * Mathf.Sin(Time.time * 6f + i) + .17f * Mathf.Sin(Time.time * 15f + i));
            }
            if (visible) particles.Draw();
        }

        public void Dispose()
        {
            particles.Dispose();
            foreach (var light in gateLights)
                if (light != null) { light.enabled = false; Object.Destroy(light.gameObject); }
            if (sun != null)
            {
                sun.transform.rotation = rotation;
                sun.color = sunlight;
                sun.intensity = intensity;
                sun.shadowStrength = shadowStrength;
            }
            if (applied && camera != null && camera.gameObject.scene == SceneManager.GetActiveScene())
            {
                if (sky != null && RenderSettings.skybox == sky) RenderSettings.skybox = originalSky;
                RenderSettings.ambientSkyColor = zenith;
                RenderSettings.ambientEquatorColor = horizon;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.fogColor = fog;
                RenderSettings.fogEndDistance = fogEnd;
            }
            if (sky != null) Object.Destroy(sky);
        }
    }
}

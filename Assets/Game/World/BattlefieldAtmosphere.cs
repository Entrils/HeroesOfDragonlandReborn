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
        private readonly BattlefieldRain rain;
        private readonly Light[] gateLights = new Light[BorderwoodFires.Count];
        private Material sky, originalSky;
        private Light sun;
        private Quaternion rotation;
        private Color sunlight, zenith, horizon, ground, fog;
        private float intensity, shadowStrength, fogEnd;
        private bool applied;
        private float lastSeconds = -1;

        internal BattlefieldAtmosphere(Camera camera, Audio.GameAudioService audio)
        {
            this.camera = camera;
            particles = new BattlefieldParticles(camera);
            rain = new BattlefieldRain(camera, audio);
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
            }

            // The authored battlefield uses trilight and linear fog starting at 24 metres.
            zenith = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            fogEnd = RenderSettings.fogEndDistance;
            Illuminate(new BattlefieldWeather(0, 0));

            for (int i = 0; i < gateLights.Length; i++)
            {
                var obj = new GameObject("Gate firelight") { hideFlags = HideFlags.DontSave };
                SceneManager.MoveGameObjectToScene(obj, camera.gameObject.scene);
                obj.transform.position = BorderwoodFires.Gate(i) + Vector3.up * .12f;
                var light = gateLights[i] = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = 5.4f;
                light.color = new Color(1f, .56f, .22f);
                light.enabled = false;
            }
            applied = true;
        }

        private void Illuminate(BattlefieldWeather weather)
        {
            if (lastSeconds == weather.Seconds) return;
            lastSeconds = weather.Seconds;
            float day = weather.Daylight, warmth = weather.Twilight * (1 - weather.Cloud);
            float cover = weather.Cloud * .68f + weather.Mist * .28f;
            var haze = Color.Lerp(new Color(.16f, .235f, .36f), new Color(.55f, .66f, .77f), day);
            haze = Color.Lerp(haze, new Color(.9f, .54f, .37f), warmth * .65f);
            haze = Color.Lerp(haze, new Color(.45f, .54f, .61f), cover * .62f);
            var mistColor = Color.Lerp(new Color(.48f, .56f, .66f), new Color(.77f, .81f, .83f), day);
            haze = Color.Lerp(haze, mistColor, weather.Mist * .82f);
            if (sun != null)
            {
                sun.transform.rotation = weather.LightRotation;
                var key = Color.Lerp(new Color(.54f, .70f, 1f), new Color(1f, .95f, .84f), day);
                sun.color = Color.Lerp(key, new Color(1f, .60f, .32f), warmth);
                sun.intensity = Mathf.Lerp(.85f, 2.15f, day) * (1 - cover * .65f);
                sun.shadowStrength = (.48f + .3f * day) * (1 - cover * .8f);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.34f, .43f, .62f), new Color(.57f, .68f, .81f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.26f, .32f, .47f), new Color(.46f, .54f, .61f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.20f, .20f, .28f), new Color(.34f, .29f, .25f), day);
            RenderSettings.fogColor = haze;
            RenderSettings.fogEndDistance = 110 - 27 * weather.Mist - 20 * weather.Rain - 5 * weather.Cloud;
            if (sky == null) return;
            sky.SetColor("_Haze", haze);
            var direction = weather.LightRotation * Vector3.back;
            sky.SetVector("_KeyDirection", new Vector4(direction.x, direction.y, direction.z, weather.Mist));
            sky.SetVector("_Weather", new Vector4(day, warmth, weather.Cloud, weather.Seconds));
        }

        internal void Draw(BattlefieldWeather weather)
        {
            if (camera.gameObject.scene != SceneManager.GetActiveScene()) { rain.Silence(); return; }
            if (!applied) Apply();
            Illuminate(weather);
            bool visible = camera.isActiveAndEnabled;
            for (int i = 0; i < gateLights.Length; i++)
            {
                var light = gateLights[i];
                if (light == null) continue;
                float distance = Vector3.Distance(light.transform.position, camera.transform.position);
                float fade = visible ? Mathf.Clamp01((22f - distance) / 6f) : 0f;
                light.enabled = fade > 0;
                if (light.enabled)
                    light.intensity = fade * (Mathf.Lerp(8.4f, 4.2f, weather.Daylight) + .51f * Mathf.Sin(Time.time * 6f + i) + .24f * Mathf.Sin(Time.time * 15f + i));
            }
            if (visible)
            {
                particles.Draw(weather);
                rain.Draw(weather);
            }
            else rain.Silence();
        }

        public void Dispose()
        {
            particles.Dispose();
            rain.Dispose();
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

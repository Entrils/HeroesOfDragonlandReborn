using HeroesOfDragonland.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.World
{
    // One procedural draw around the active camera. No simulated colliders or per-drop objects.
    internal sealed class BattlefieldRain : System.IDisposable
    {
        private readonly Camera camera;
        private readonly GameAudioService audio;
        private readonly Material material;

        internal BattlefieldRain(Camera camera, GameAudioService audio)
        {
            this.camera = camera;
            this.audio = audio;
            var shader = Resources.Load<Shader>("BorderwoodRain");
            if (shader != null && shader.isSupported)
                material = new Material(shader) { hideFlags = HideFlags.DontSave };
            else Debug.LogWarning("Borderwood rain shader unavailable.", camera);
        }

        internal void Draw(BattlefieldWeather weather)
        {
            if (audio != null) audio.SetRain(weather.Rain);
            if (weather.Rain <= 0 || material == null) return;
            material.SetVector("_Shower", new Vector4(weather.Seconds, weather.Rain, weather.Daylight, 0));
            var draw = new RenderParams(material)
            {
                camera = camera,
                worldBounds = new Bounds(camera.transform.position, Vector3.one * 32),
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
            };
            Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 6 * 3200);
        }

        internal void Silence() { if (audio != null) audio.SetRain(0); }
        public void Dispose()
        {
            Silence();
            if (material != null) Object.Destroy(material);
        }
    }
}

#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    public static class BattlefieldWeatherValidation
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[M127] " + message);
        }

        [MenuItem("Heroes of Dragonland/Map/Validate M127 weather")]
        public static void Run()
        {
            foreach (var shader in new[] { Shader.Find("Heroes of Dragonland/Sky/Ashen Borderwood"),
                Resources.Load<Shader>("BorderwoodRain"), Resources.Load<Shader>("BorderwoodParticles") })
                Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Shader import");
            var lobby = BattlefieldWeather.ForMatch(null);
            Check(!lobby.Active && lobby.Rain == 0 && lobby.Mist == 0, "Dry lobby");
            Check(new BattlefieldWeather(110, 1).Rain == 1 && new BattlefieldWeather(110, 2).Mist == 1, "Round rotation");
            Check(new BattlefieldWeather(225, 1).Daylight == 0 && new BattlefieldWeather(585, 1).Daylight == 1,
                "Midnight and noon");
            for (int round = 1; round <= 2; round++)
            {
                var previous = new BattlefieldWeather(0, round);
                for (int i = 1; i <= 8 * BattlefieldWeather.CycleSeconds; i++)
                {
                    float t = i * .25f;
                    var sample = new BattlefieldWeather(t, round);
                    var replay = new BattlefieldWeather(t + BattlefieldWeather.CycleSeconds, round);
                    Check(sample.Hour >= 0 && sample.Hour < 24 && sample.Rain * sample.Mist == 0, "Weather range");
                    Check(Mathf.Abs(sample.Daylight - previous.Daylight) < .02f &&
                        Mathf.Abs(sample.Cloud - previous.Cloud) < .02f && Mathf.Abs(sample.Mist - previous.Mist) < .02f &&
                        Mathf.Abs(sample.Rain - previous.Rain) < .02f && Quaternion.Angle(previous.LightRotation, sample.LightRotation) < .4f,
                        "Abrupt transition");
                    Check(Mathf.Abs(sample.Hour - replay.Hour) < .001f && sample.Cloud == replay.Cloud &&
                        sample.Rain == replay.Rain && sample.Mist == replay.Mist, "Cycle repeat");
                    previous = sample;
                }
            }
            Debug.Log("[M127] PASS: three shaders, dry lobby, two rounds and 11520 weather samples.");
        }
    }
}
#endif

using HeroesOfDragonland.Profiles;
using UnityEngine;

namespace HeroesOfDragonland.Audio
{
    // One struck metal bell. The menu has an AudioListener but no battlefield mixer.
    internal static class QueueChime
    {
        internal static AudioClip Create()
        {
            const int rate = 24000;
            var samples = new float[rate];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float phase = t * 2f * Mathf.PI * 660f;
                samples[i] = Mathf.Min(1, t * 350) * Mathf.Min(1, (1 - t) * 10) *
                    (.48f * Mathf.Sin(phase) * Mathf.Exp(-4 * t)
                    + .24f * Mathf.Sin(phase * 2.71f) * Mathf.Exp(-7 * t)
                    + .14f * Mathf.Sin(phase * 4.18f) * Mathf.Exp(-16 * t));
            }
            var clip = AudioClip.Create("Match found", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal static void Play(AudioSource source)
        {
            var settings = LocalPlayerProfile.Current.Data.Settings;
            source.volume = settings.Volume(0) * settings.Volume(2);
            if (source.volume > 0) source.Play();
        }
    }
}

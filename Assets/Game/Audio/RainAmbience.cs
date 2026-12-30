using UnityEngine;

namespace HeroesOfDragonland.Audio
{
    internal static class RainAmbience
    {
        // A quiet bed of filtered noise with short, scattered drops. Generated once per battlefield.
        internal static AudioClip Create()
        {
            const int rate = 24000;
            var samples = new float[rate * 5];
            var random = new System.Random(127);
            float low = 0, mid = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float noise = (float)random.NextDouble() * 2 - 1;
                low += .027f * (noise - low);
                mid += .44f * (noise - mid);
                samples[i] = .34f * (mid - low) + .42f * low;
            }
            for (int i = 0; i < 430; i++)
            {
                int start = random.Next(samples.Length);
                float frequency = .28f + (float)random.NextDouble() * .8f;
                float gain = .035f + (float)random.NextDouble() * .095f;
                for (int j = 0; j < 256; j++)
                {
                    samples[(start + j) % samples.Length] += Mathf.Sin(j * frequency) * gain;
                    gain *= .978f;
                }
            }
            var clip = AudioClip.Create("Borderwood shower", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

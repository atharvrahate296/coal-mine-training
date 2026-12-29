using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Sounds of the scenario environments, generated in code because the project has no clips. The loops
    /// repeat exactly, so they do not click.
    /// </summary>
    public static class MineSounds
    {
        public const int Rate = 22050;

        internal static AudioClip Clip(List<Object> track, string name, float[] samples)
        {
            AudioClip clip = CmvrCaveKit.Track(track, AudioClip.Create(name, samples.Length, 1, Rate, false));
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Rushing air with the hum of a motor and the beat of the blades.</summary>
        public static float[] FanLoop()
        {
            float[] air = Noise(2, 0.16f, 0.012f);
            for (int i = 0; i < air.Length; i++)
            {
                float t = (float)i / Rate;
                float hum = Tone(50f, t) * 0.09f + Tone(100f, t) * 0.07f + Tone(175f, t) * 0.05f + Tone(350f, t) * 0.02f;
                air[i] = Mathf.Clamp(air[i] * (0.62f + 0.10f * Tone(7f, t)) + hum, -1f, 1f);
            }
            return air;
        }

        /// <summary>Two calm alternating tones, one second each.</summary>
        public static float[] AlarmLoop()
        {
            float[] samples = new float[Rate * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate, inTone = t % 1f;
                float edge = Mathf.Clamp01(Mathf.Min(inTone, 0.86f - inTone) / 0.04f);
                float hertz = t < 1f ? 620f : 495f;
                samples[i] = (Tone(hertz, t) * 0.30f + Tone(hertz * 2f, t) * 0.07f) * Mathf.SmoothStep(0f, 1f, edge);
            }
            return samples;
        }

        /// <summary>Short dry crackle of one spark burst.</summary>
        public static float[] Crackle()
        {
            float[] samples = Noise(1, 0.75f, 0.12f);
            Array.Resize(ref samples, (int)(Rate * 0.45f));
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float snaps = 0f;
                foreach (float at in new[] { 0f, 0.05f, 0.085f, 0.16f, 0.21f, 0.30f })
                    if (t >= at) snaps = Mathf.Max(snaps, Mathf.Exp(-(t - at) * 95f) * (1f - at * 2f));
                samples[i] = Mathf.Clamp(samples[i] * snaps * 1.4f, -1f, 1f);
            }
            return samples;
        }

        // Filtered noise whose end runs into its start.
        private static float[] Noise(int seconds, float bright, float dark)
        {
            int count = Rate * seconds, fade = Rate / 4;
            float[] raw = new float[count + fade];
            uint random = 24681357;
            float low = 0f, slow = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                random ^= random << 13;
                random ^= random >> 17;
                random ^= random << 5;
                float white = random / (float)uint.MaxValue * 2f - 1f;
                low += bright * (white - low);
                slow += dark * (white - slow);
                raw[i] = low - slow;
            }
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float blend = Mathf.Clamp01((float)i / fade);
                samples[i] = i < fade ? raw[i] * Mathf.Sqrt(blend) + raw[count + i] * Mathf.Sqrt(1f - blend) : raw[i];
            }
            return samples;
        }

        private static float Tone(float hertz, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * hertz * t);
        }
    }
}

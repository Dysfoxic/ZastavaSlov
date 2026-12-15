using System;
using UnityEngine;

namespace Zastava
{
    internal enum MobileUiSound { Stone, Paper, Contact, Materialize }

    internal sealed class MobileUiAudio : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip stone, paper, contact, materialize;
        private static readonly string PreferenceKey = "ZastavaSlov.UiSoundEnabled";

        public static bool Enabled => PlayerPrefs.GetInt(PreferenceKey, 1) != 0;

        public static MobileUiAudio Attach(GameObject target)
        {
            var audio = target.AddComponent<MobileUiAudio>();
            audio.source = target.AddComponent<AudioSource>();
            audio.source.playOnAwake = false;
            audio.source.spatialBlend = 0;
            audio.source.volume = 0.22f;
            audio.stone = Tone("rune-stone", 180, 0.095f, 0.35f);
            audio.paper = Noise("card-paper", 0.075f, 0.30f, 1200);
            audio.contact = Tone("surface-contact", 112, 0.11f, 0.40f);
            audio.materialize = Chime("materialize", 0.18f);
            return audio;
        }

        public static void Toggle()
        {
            PlayerPrefs.SetInt(PreferenceKey, Enabled ? 0 : 1);
            PlayerPrefs.Save();
        }

        public void Play(MobileUiSound kind)
        {
            if (!Enabled || source == null) return;
            AudioClip clip = kind == MobileUiSound.Stone ? stone
                : kind == MobileUiSound.Paper ? paper
                : kind == MobileUiSound.Contact ? contact : materialize;
            if (clip != null) source.PlayOneShot(clip);
        }

        private static AudioClip Tone(string name, float frequency, float duration, float strength)
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * duration);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Exp(-8f * t / duration) * Mathf.Sin(Mathf.PI * i / count);
                samples[i] = Mathf.Sin(2 * Mathf.PI * frequency * t) * envelope * strength
                    + Mathf.Sin(2 * Mathf.PI * frequency * 1.53f * t) * envelope * strength * 0.21f;
            }
            return Create(name, samples, rate);
        }

        private static AudioClip Noise(string name, float duration, float strength, float cutoff)
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * duration);
            var random = new System.Random(1407);
            var samples = new float[count];
            float filtered = 0;
            float alpha = Mathf.Clamp01(cutoff / rate * 6f);
            for (int i = 0; i < count; i++)
            {
                float white = (float)(random.NextDouble() * 2 - 1);
                filtered += (white - filtered) * alpha;
                float envelope = Mathf.Sin(Mathf.PI * i / count) * Mathf.Exp(-3f * i / count);
                samples[i] = filtered * envelope * strength;
            }
            return Create(name, samples, rate);
        }

        private static AudioClip Chime(string name, float duration)
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * duration);
            var samples = new float[count];
            foreach (float frequency in new[] { 392f, 523.25f, 659.25f })
            {
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Exp(-5f * t / duration) * Mathf.Sin(Mathf.PI * i / count);
                    samples[i] += Mathf.Sin(2 * Mathf.PI * frequency * t) * envelope * 0.13f;
                }
            }
            return Create(name, samples, rate);
        }

        private static AudioClip Create(string name, float[] samples, int rate)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    internal static class MobileUiMotion
    {
        private const string PreferenceKey = "ZastavaSlov.ReducedUiMotion";
        public static bool Reduced => PlayerPrefs.GetInt(PreferenceKey, 0) != 0;

        public static void Toggle()
        {
            PlayerPrefs.SetInt(PreferenceKey, Reduced ? 0 : 1);
            PlayerPrefs.Save();
        }

        public static float Duration(float full) => Reduced ? full * 0.42f : full;
        public static float Intensity => Reduced ? 0.35f : 1f;
    }
}

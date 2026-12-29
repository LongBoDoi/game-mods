using System;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// GAMBLER's roll as a sound, made here (no sound files): x0 a thud and a sad trombone, x1 a coin
    /// ding, x2 a party popper and a rising jingle, x3 a fanfare with four fireworks (whistle, boom,
    /// crackle) timed to <see cref="GamblerFx"/>'s rockets. Played through the game's sound-effects
    /// channel, so its volume setting applies.
    /// </summary>
    internal static class GamblerSound
    {
        private const int Rate = 44100;
        private const float Volume = 0.8f;
        internal static readonly float[] Lengths = { 2.3f, 1.0f, 1.6f, 3.0f };
        // The x3 rockets: when each goes up (it bursts Fuse seconds later). GamblerFx uses the same.
        internal static readonly float[] RocketAt = { 0.05f, 0.35f, 0.65f, 0.95f };
        internal const float Fuse = 0.5f;

        private const int Sine = 0, Bell = 1, Brass = 2, Muted = 3, Chip = 4, Whistle = 5;

        private static readonly AudioClip[] s_clips = new AudioClip[4];
        private static AudioSource s_source;
        private static AudioMixerGroup s_sfx;

        /// <summary>This machine: the sound of a roll of 0 to 3.</summary>
        internal static void Play(int roll)
        {
            if (roll < 0 || roll > 3) return;
            try
            {
                if (s_clips[roll] == null)
                {
                    float[] samples = Synth(roll);
                    AudioClip clip = AudioClip.Create("ChefSkills_Gambler_x" + roll, samples.Length, 1, Rate, false);
                    clip.SetData(samples, 0);
                    clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    s_clips[roll] = clip;
                }
                if (s_source == null)
                {
                    var go = new GameObject("ChefSkills_GamblerSound");
                    Object.DontDestroyOnLoad(go);
                    s_source = go.AddComponent<AudioSource>();
                    s_source.playOnAwake = false;
                    s_source.spatialBlend = 0f;
                }
                if (s_sfx == null)
                {
                    AudioManager manager = GameUtils.RequireManager<AudioManager>();
                    AudioMixerGroup[] groups = manager != null && manager.m_audioMixer != null ? manager.m_audioMixer.FindMatchingGroups("SFX") : null;
                    if (groups != null && groups.Length > 0) s_sfx = groups[0];
                }
                s_source.outputAudioMixerGroup = s_sfx;
                s_source.PlayOneShot(s_clips[roll], Volume);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không phát được âm thanh CON BẠC: " + error.Message);
            }
        }

        /// <summary>The samples (mono, 44.1 kHz, peak 0.9) of a roll's sound.</summary>
        internal static float[] Synth(int roll)
        {
            var rng = new System.Random(17 + roll);
            var b = new float[(int)(Rate * Lengths[roll])];
            switch (roll)
            {
                case 0:
                    // The number slamming down (GamblerFx: at 0.15 s), coins scattering, then "wah wah wah waaah".
                    Note(b, 0.13f, 0.35f, 110f, 45f, 1f, Sine, 0f);
                    Noise(b, rng, 0.13f, 0.25f, 0.5f, 0.92f, 18f);
                    Note(b, 0.20f, 0.18f, 2100f, 2100f, 0.12f, Bell, 0f);
                    Note(b, 0.27f, 0.18f, 2500f, 2500f, 0.1f, Bell, 0f);
                    Note(b, 0.36f, 0.18f, 1900f, 1900f, 0.1f, Bell, 0f);
                    Note(b, 0.40f, 0.30f, 311f, 294f, 0.55f, Muted, 0f);
                    Note(b, 0.72f, 0.30f, 294f, 277f, 0.55f, Muted, 0f);
                    Note(b, 1.04f, 0.30f, 277f, 262f, 0.55f, Muted, 0f);
                    Note(b, 1.36f, 0.85f, 262f, 247f, 0.55f, Muted, 0.03f);
                    break;
                case 1:
                    // A soft pop and a two-note coin ding.
                    Noise(b, rng, 0f, 0.03f, 0.3f, 0.5f, 80f);
                    Note(b, 0f, 0.5f, 988f, 988f, 0.6f, Bell, 0f);
                    Note(b, 0.09f, 0.75f, 1319f, 1319f, 0.6f, Bell, 0f);
                    break;
                case 2:
                    // A party popper, confetti rustling, a rising C-E-G-C and a bright chord.
                    Noise(b, rng, 0.02f, 0.09f, 0.8f, 0.2f, 40f);
                    Note(b, 0.02f, 0.08f, 400f, 150f, 0.5f, Sine, 0f);
                    Crackle(b, rng, 0.08f, 0.5f, 14, 0.12f);
                    Note(b, 0.08f, 0.14f, 523f, 523f, 0.35f, Chip, 0f);
                    Note(b, 0.15f, 0.14f, 659f, 659f, 0.35f, Chip, 0f);
                    Note(b, 0.22f, 0.14f, 784f, 784f, 0.35f, Chip, 0f);
                    Note(b, 0.29f, 0.2f, 1047f, 1047f, 0.35f, Chip, 0f);
                    Note(b, 0.38f, 1.1f, 1047f, 1047f, 0.3f, Bell, 0f);
                    Note(b, 0.38f, 1.1f, 1319f, 1319f, 0.3f, Bell, 0f);
                    Note(b, 0.38f, 1.1f, 1568f, 1568f, 0.3f, Bell, 0f);
                    Note(b, 0.5f, 0.3f, 2637f, 2637f, 0.15f, Bell, 0f);
                    Note(b, 0.6f, 0.3f, 3136f, 3136f, 0.15f, Bell, 0f);
                    break;
                case 3:
                    // Ta-ta-ta-taaa, the four fireworks, and a last "ching".
                    Note(b, 0f, 0.13f, 392f, 392f, 0.45f, Brass, 0f);
                    Note(b, 0.15f, 0.13f, 392f, 392f, 0.45f, Brass, 0f);
                    Note(b, 0.30f, 0.13f, 392f, 392f, 0.45f, Brass, 0f);
                    Note(b, 0.45f, 0.75f, 523f, 523f, 0.45f, Brass, 0.015f);
                    Note(b, 0.45f, 0.75f, 659f, 659f, 0.3f, Brass, 0.015f);
                    Note(b, 0.45f, 0.75f, 784f, 784f, 0.25f, Brass, 0.015f);
                    foreach (float at in RocketAt)
                    {
                        Note(b, at, Fuse, 1000f, 2400f, 0.1f, Whistle, 0f);
                        Note(b, at + Fuse, 0.7f, 90f, 35f, 0.9f, Sine, 0f);
                        Noise(b, rng, at + Fuse, 0.6f, 0.55f, 0.9f, 6f);
                        Crackle(b, rng, at + Fuse + 0.1f, 0.6f, 30, 0.15f);
                    }
                    Note(b, 1.6f, 1.2f, 1047f, 1047f, 0.2f, Bell, 0f);
                    Note(b, 1.6f, 1.2f, 1319f, 1319f, 0.2f, Bell, 0f);
                    Note(b, 1.6f, 1.2f, 1568f, 1568f, 0.2f, Bell, 0f);
                    Note(b, 1.6f, 1.2f, 2093f, 2093f, 0.2f, Bell, 0f);
                    break;
            }
            float peak = 0f;
            for (int i = 0; i < b.Length; i++) peak = Math.Max(peak, Math.Abs(b[i]));
            if (peak > 0f)
                for (int i = 0; i < b.Length; i++) b[i] *= 0.9f / peak;
            return b;
        }

        /// <summary>A note from <paramref name="f0"/> gliding to <paramref name="f1"/> Hz, in one of the voices.</summary>
        private static void Note(float[] b, float at, float len, float f0, float f1, float amp, int voice, float vibrato)
        {
            int start = (int)(at * Rate), n = (int)(len * Rate);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                int j = start + i;
                if (j >= b.Length) break;
                double t = (double)i / Rate, k = (double)i / n;
                double f = f0 * Math.Pow(f1 / f0, k);
                if (vibrato > 0f) f *= 1.0 + vibrato * Math.Sin(2.0 * Math.PI * 6.5 * t) * Math.Min(1.0, t * 3.0);
                phase += 2.0 * Math.PI * f / Rate;
                double tail = Math.Min(1.0, (len - t) / 0.04);
                double v;
                switch (voice)
                {
                    case Bell:
                        v = Math.Min(1.0, t * 400.0) * Math.Exp(-5.0 * t / len) *
                            (Math.Sin(phase) + 0.35 * Math.Sin(2.01 * phase) * Math.Exp(-4.0 * t) + 0.15 * Math.Sin(3.0 * phase) * Math.Exp(-8.0 * t));
                        break;
                    case Brass:
                    case Muted:
                    {
                        // A muted horn opens and closes on each note ("wah"); an open one stays bright.
                        double bright = voice == Muted ? 0.2 + 0.55 * Math.Sin(Math.PI * k) : 0.55 + 0.2 * Math.Min(1.0, t * 8.0);
                        v = 0;
                        double weight = 1.0;
                        for (int h = 1; h <= 7; h++, weight *= bright) v += weight / h * Math.Sin(h * phase);
                        v *= Math.Min(1.0, t / 0.025) * tail * 0.7;
                        break;
                    }
                    case Chip:
                        v = (Math.Sin(phase) + Math.Sin(3 * phase) / 3 + Math.Sin(5 * phase) / 5 + Math.Sin(7 * phase) / 7) *
                            Math.Min(1.0, t * 200.0) * Math.Exp(-3.0 * t / len) * tail;
                        break;
                    case Whistle:
                        v = Math.Sin(phase) * Math.Min(1.0, t / 0.05) * tail;
                        break;
                    default:
                        v = Math.Sin(phase) * Math.Min(1.0, t * 500.0) * Math.Exp(-5.0 * t / len) * tail;
                        break;
                }
                b[j] += (float)(amp * v);
            }
        }

        /// <summary>A burst of noise, low-passed by <paramref name="smooth"/> (0 bright, near 1 a rumble), dying away at <paramref name="decay"/>.</summary>
        private static void Noise(float[] b, System.Random rng, float at, float len, float amp, float smooth, float decay)
        {
            int start = (int)(at * Rate), n = (int)(len * Rate);
            // Keeps a low-passed noise as loud as the white one.
            double gain = Math.Sqrt((1.0 + smooth) / (1.0 - smooth));
            double low = 0;
            for (int i = 0; i < n; i++)
            {
                int j = start + i;
                if (j >= b.Length) break;
                double t = (double)i / Rate;
                low = low * smooth + (rng.NextDouble() * 2.0 - 1.0) * (1.0 - smooth);
                double env = Math.Min(1.0, t * 300.0) * Math.Exp(-t * decay) * Math.Min(1.0, (len - t) / 0.02);
                b[j] += (float)(amp * env * low * gain);
            }
        }

        /// <summary><paramref name="count"/> tiny clicks scattered over <paramref name="len"/> seconds.</summary>
        private static void Crackle(float[] b, System.Random rng, float at, float len, int count, float amp)
        {
            for (int c = 0; c < count; c++)
                Noise(b, rng, at + (float)rng.NextDouble() * len, 0.004f + 0.008f * (float)rng.NextDouble(),
                    amp * (0.4f + 0.6f * (float)rng.NextDouble()), 0f, 400f);
        }
    }
}

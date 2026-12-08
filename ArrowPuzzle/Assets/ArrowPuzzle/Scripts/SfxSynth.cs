using System;
using UnityEngine;

namespace ArrowPuzzle
{
    /// <summary>
    /// The game's sound effects, generated in code (no files). Every clip is scaled to its own peak and faded in and
    /// out, so it starts and ends at 0 (no clicks). Own Random: the game's UnityEngine.Random is untouched.
    /// Peaks are low enough that the Level complete layers (fanfare, cheer, pops, star, coin, music) do not clip.
    /// </summary>
    public static class SfxSynth
    {
        public const int Rate = 44100;
        const float Tau = 2f * Mathf.PI;
        const float FadeIn = 0.0015f, FadeOut = 0.008f; // s

        public static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ interface and board

        /// <summary>Button: a short soft pop with a tiny tick on top.</summary>
        public static float[] Click()
        {
            var d = Buffer(0.07f);
            var rng = new System.Random(3);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * Mathf.Lerp(720f, 330f, Mathf.Clamp01(t / 0.045f)) / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 62f) + Noise(rng) * 0.22f * Mathf.Exp(-t * 700f);
            }
            return Finish(d, 0.34f);
        }

        /// <summary>
        /// An arrow leaving the board: a bright whoosh (noise through a sweeping band) into a punchy rising pop.
        /// </summary>
        public static float[] Exit()
        {
            var d = Buffer(0.19f);
            var rng = new System.Random(23);
            const float popStart = 0.115f;
            float end = (d.Length - 1) / (float)Rate;
            float low1 = 0f, low2 = 0f, floor = 0f, phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float u = t / end;

                // whoosh: 7000 Hz -> 1800 Hz -> 6000 Hz, the rumble under 500 Hz taken out
                float cutoff = u < 0.5f ? Mathf.Lerp(7000f, 1800f, u * 2f) : Mathf.Lerp(1800f, 6000f, u * 2f - 1f);
                float a = Pole(cutoff);
                low1 += a * (Noise(rng) - low1);
                low2 += a * (low1 - low2);
                floor += Pole(500f) * (low2 - floor);
                float env = Mathf.Sin(Mathf.PI * u);
                float s = (low2 - floor) * env * env * 1.5f;

                // pop: 620 Hz -> 1250 Hz with its octave, instant attack
                if (t >= popStart)
                {
                    float p = t - popStart;
                    phase += Tau * Mathf.Lerp(620f, 1250f, Mathf.Clamp01(p / 0.04f)) / Rate;
                    float hit = Mathf.Clamp01(p / 0.002f) * Mathf.Exp(-p * 48f);
                    s += (Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase)) * hit * 0.8f;
                }
                d[i] = s;
            }
            return Finish(d, 0.62f);
        }

        /// <summary>Blocked arrow: a short low bonk with a buzz.</summary>
        public static float[] Bonk()
        {
            var d = Buffer(0.24f);
            var rng = new System.Random(5);
            float phase = 0f, low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * Mathf.Lerp(190f, 95f, Mathf.Clamp01(t / 0.12f)) / Rate;
                float body = (float)Math.Tanh(Mathf.Sin(phase) * 3.2f);             // soft square: the buzz
                float buzz = 0.75f + 0.25f * Mathf.Sin(Tau * 46f * t);
                low += Pole(1100f) * (body * buzz - low);
                d[i] = low * Mathf.Exp(-t * 13f) + Noise(rng) * 0.3f * Mathf.Exp(-t * 220f);
            }
            return Finish(d, 0.55f);
        }

        // ------------------------------------------------------------------ chimes

        /// <summary>Board cleared: a quick two-note chime (the fanfare itself belongs to Level complete).</summary>
        public static float[] Clear()
        {
            var d = Buffer(0.45f);
            Bell(d, 0f, 783.99f, 11f, 0.8f);
            Bell(d, 0.09f, 1174.66f, 8f, 1f);
            return Finish(d, 0.36f);
        }

        /// <summary>Hint: a sparkle, four high bell notes running up.</summary>
        public static float[] Sparkle()
        {
            var d = Buffer(0.7f);
            float[] notes = { 1318.51f, 1661.22f, 1975.53f, 2637.02f };
            for (int n = 0; n < notes.Length; n++) Bell(d, n * 0.06f, notes[n], 9f, 0.7f + 0.1f * n);
            Bell(d, 0.27f, 3322.44f, 12f, 0.35f);
            return Finish(d, 0.36f);
        }

        /// <summary>One star landing: a rising ping with a glitter tail. Sfx raises the pitch for each further star.</summary>
        public static float[] Star()
        {
            var d = Buffer(0.45f);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * Mathf.Lerp(660f, 1320f, Mathf.Clamp01(t / 0.07f)) / Rate;
                d[i] = (Mathf.Sin(phase) + 0.25f * Mathf.Sin(2f * phase)) * Mathf.Exp(-t * 9f);
            }
            Bell(d, 0.06f, 2637.02f, 14f, 0.35f);
            Bell(d, 0.11f, 3951.07f, 18f, 0.22f);
            return Finish(d, 0.28f);
        }

        /// <summary>Coin "ching": a short low note, then a bright ringing one.</summary>
        public static float[] Coin()
        {
            var d = Buffer(0.5f);
            Bell(d, 0f, 987.77f, 30f, 0.7f);
            Bell(d, 0.065f, 1318.51f, 8f, 1f);
            Bell(d, 0.065f, 2637.02f, 11f, 0.45f);
            return Finish(d, 0.26f);
        }

        // ------------------------------------------------------------------ results

        /// <summary>Lose: "wah-wah", three falling brass notes and a long sagging last one.</summary>
        public static float[] WahWah()
        {
            var d = Buffer(1.5f);
            Brass(d, 0f, 0.27f, 233.08f, 233.08f, 1f, true);
            Brass(d, 0.29f, 0.27f, 220f, 220f, 1f, true);
            Brass(d, 0.58f, 0.27f, 207.65f, 207.65f, 1f, true);
            Brass(d, 0.87f, 0.62f, 196f, 174.61f, 1.1f, true);
            return Finish(d, 0.45f);
        }

        /// <summary>Level complete: a short bright major jingle (three pickup notes, then the C major chord).</summary>
        public static float[] Fanfare()
        {
            var d = Buffer(1.3f);
            Brass(d, 0f, 0.12f, 523.25f, 523.25f, 0.8f, false);
            Brass(d, 0.11f, 0.12f, 659.25f, 659.25f, 0.85f, false);
            Brass(d, 0.22f, 0.12f, 783.99f, 783.99f, 0.9f, false);
            float[] chord = { 523.25f, 659.25f, 783.99f, 1046.5f };
            foreach (var f in chord) Brass(d, 0.34f, 0.9f, f, f, 0.5f, false);
            Bell(d, 0.34f, 2093f, 5f, 0.18f);
            Bell(d, 0.46f, 2637.02f, 6f, 0.12f);
            return Finish(d, 0.52f);
        }

        /// <summary>A crowd cheering for 1.5 s: voice-like bands of noise that swell, with clap bursts on top.</summary>
        public static float[] Cheer()
        {
            const float length = 1.5f;
            var d = Buffer(length);
            var rng = new System.Random(11);

            // the roar: bands of noise, each wobbling on its own
            float[] centres = { 520f, 800f, 1150f, 1600f, 2300f };
            for (int b = 0; b < centres.Length; b++)
            {
                float low = 0f, floor = 0f;
                float rate = 4f + (float)rng.NextDouble() * 5f, offset = (float)rng.NextDouble() * Tau;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float centre = centres[b] * (1f + 0.18f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f))); // "yaaay" up
                    low += Pole(centre * 1.25f) * (Noise(rng) - low);
                    floor += Pole(centre * 0.8f) * (low - floor);
                    float wobble = 0.7f + 0.3f * Mathf.Sin(Tau * rate * t + offset);
                    d[i] += (low - floor) * wobble * 1.4f;
                }
            }

            // claps: short bright bursts at random times
            for (int c = 0; c < 90; c++)
            {
                int start = (int)((0.05f + (float)rng.NextDouble() * 1.25f) * Rate);
                float gain = 0.35f + (float)rng.NextDouble() * 0.55f;
                float low = 0f, floor = 0f, hi = Pole(3200f + (float)rng.NextDouble() * 1800f), lo = Pole(900f);
                for (int i = 0; i < Rate / 50 && start + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    low += hi * (Noise(rng) - low);
                    floor += lo * (low - floor);
                    d[start + i] += (low - floor) * Mathf.Clamp01(t / 0.0008f) * Mathf.Exp(-t * 320f) * gain;
                }
            }

            // swell in, hold, die away
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] *= Mathf.SmoothStep(0f, 1f, t / 0.3f) * Mathf.SmoothStep(0f, 1f, (length - t) / 0.55f);
            }
            return Finish(d, 0.42f);
        }

        /// <summary>One firecracker / confetti popper: a sharp noise burst, a small thump and a few crackles.</summary>
        public static float[] Firecracker()
        {
            var d = Buffer(0.28f);
            var rng = new System.Random(31);
            float low = 0f, phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                low += Pole(6500f) * (Noise(rng) - low);
                phase += Tau * Mathf.Lerp(190f, 70f, Mathf.Clamp01(t / 0.08f)) / Rate;
                d[i] = low * Mathf.Exp(-t * 38f) * 1.3f + Mathf.Sin(phase) * Mathf.Exp(-t * 28f) * 0.6f;
            }
            for (int c = 0; c < 9; c++)
            {
                int start = (int)((0.04f + (float)rng.NextDouble() * 0.18f) * Rate);
                float gain = (0.2f + (float)rng.NextDouble() * 0.35f) * Mathf.Exp(-start / (float)Rate * 6f);
                for (int i = 0; i < Rate / 250 && start + i < d.Length; i++)
                    d[start + i] += Noise(rng) * Mathf.Exp(-i / (float)Rate * 900f) * gain;
            }
            return Finish(d, 0.44f);
        }

        // ------------------------------------------------------------------ voices and helpers

        /// <summary>Adds a bell note from start (s) to the end of the buffer.</summary>
        static void Bell(float[] d, float start, float freq, float decay, float gain)
        {
            int first = (int)(start * Rate);
            for (int i = first; i < d.Length; i++)
            {
                float t = (i - first) / (float)Rate;
                float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * decay);
                float p = Tau * freq * t;
                d[i] += (Mathf.Sin(p) + 0.3f * Mathf.Sin(2.01f * p) + 0.12f * Mathf.Sin(3.02f * p)) * env * gain;
            }
        }

        /// <summary>
        /// Adds a brass-like note (harmonics through a low-pass) from f0 to f1. wah: the filter opens and closes over
        /// the note and a slow vibrato comes in, like a muted trombone.
        /// </summary>
        static void Brass(float[] d, float start, float length, float f0, float f1, float gain, bool wah)
        {
            int first = (int)(start * Rate), count = (int)(length * Rate);
            float phase = 0f, low = 0f;
            for (int i = 0; i < count && first + i < d.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)count;
                float vibrato = 1f + (wah ? 0.025f : 0.004f) * Mathf.Sin(Tau * 6f * t) * Mathf.Clamp01(t / 0.15f);
                phase += Tau * Mathf.Lerp(f0, f1, u) * vibrato / Rate;
                float s = 0f;
                for (int h = 1; h <= 7; h++) s += Mathf.Sin(h * phase) / h;
                float cutoff = wah ? 350f + 1500f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f)) : 4500f;
                low += Pole(cutoff) * (s - low);
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Clamp01((length - t) / (length * 0.45f));
                d[first + i] += low * env * gain;
            }
        }

        static float[] Buffer(float seconds) { return new float[(int)(Rate * seconds)]; }

        static float Noise(System.Random rng) { return (float)rng.NextDouble() * 2f - 1f; }

        /// <summary>Coefficient of a one-pole low-pass at this cutoff.</summary>
        static float Pole(float cutoff) { return 1f - Mathf.Exp(-Tau * cutoff / Rate); }

        /// <summary>Fades both ends to 0, then scales the loudest sample to peak.</summary>
        static float[] Finish(float[] d, float peak)
        {
            int n = d.Length;
            float max = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                d[i] *= Mathf.Clamp01(i / (FadeIn * Rate)) * Mathf.Clamp01((n - 1 - i) / (FadeOut * Rate));
                max = Mathf.Max(max, Mathf.Abs(d[i]));
            }
            float gain = peak / max;
            for (int i = 0; i < n; i++) d[i] *= gain;
            return d;
        }
    }
}

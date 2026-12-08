using System;
using UnityEngine;

namespace ArrowPuzzle
{
    /// <summary>
    /// The "whoosh + pop" of an arrow leaving the board (SfxSynth.Exit), generated once on
    /// first use. Quick exits in a row raise the pitch one semitone each. Has its own AudioSource (a child of
    /// GameApp) because the pitch must not touch Sfx.
    /// </summary>
    public static class SoundFx
    {
        const float ComboWindow = 1.2f, MinGap = 0.04f; // s
        const float SemitoneRatio = 1.0595f;
        const int MaxSteps = 7;

        static AudioSource source;
        static AudioClip clip;
        static int steps;

        // real time, like Ads: unscaled game time stops while the app is in the background
        static DateTime lastExit = DateTime.MinValue;

        /// <summary>An arrow starts to slide out. Silent with Sound off or during a full-screen ad; at most one per MinGap.</summary>
        public static void PlayExit()
        {
            if (!Save.Sound || Ads.IsFullScreenAdShowing || !Ensure()) return;

            var now = DateTime.UtcNow;
            double since = (now - lastExit).TotalSeconds;
            bool recent = since >= 0.0; // false only if the device clock was moved back
            if (recent && since < MinGap) return;

            steps = recent && since < ComboWindow ? Mathf.Min(steps + 1, MaxSteps) : 0;
            lastExit = now;
            source.pitch = Mathf.Pow(SemitoneRatio, steps);
            source.PlayOneShot(clip);
        }

        /// <summary>Back to the base pitch (a level starts or restarts).</summary>
        public static void ResetCombo()
        {
            steps = 0;
            lastExit = DateTime.MinValue;
            if (source != null) source.pitch = 1f;
        }

        static bool Ensure()
        {
            if (source == null)
            {
                if (GameApp.I == null) return false;
                var go = new GameObject("SoundFx");
                go.transform.SetParent(GameApp.I.transform, false);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
            }
            // Resources/Audio/exit.ogg replaces the generated sound when present
            if (clip == null) clip = Resources.Load<AudioClip>("Audio/exit");
            if (clip == null) clip = SfxSynth.Clip("arrow_exit", SfxSynth.Exit());
            return true;
        }
    }
}

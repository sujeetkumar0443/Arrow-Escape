using UnityEngine;

namespace ArrowPuzzle
{
    /// <summary>
    /// Sound effects and background music. Every effect is generated in code (SfxSynth); a file with the same name in
    /// Resources/Audio (click.ogg, win.ogg, cheer.ogg...) replaces it. The arrow exit is SoundFx (exit.ogg).
    /// The Sound switch covers all of it: nothing starts while it is off, and turning it off stops what is playing.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public enum Id { Click = 0, Slide = 1, Error = 2, Win = 3, Hint = 4, Lose = 5, Star = 6, Coin = 7, Cheer = 8, Firecracker = 9, Clear = 10 }
        static readonly string[] Files = { "click", "slide", "error", "win", "hint", "lose", "star", "coin", "cheer", "firecracker", "clear" };
        const float MusicVolume = 0.3f;
        static readonly float[] StarPitch = { 1f, 1.2599f, 1.4983f }; // root, major third, fifth
        AudioSource music;

        static Sfx inst;
        AudioSource src, starSrc, party, crackers; // party = fanfare + cheer; its own sources so they can be stopped
        AudioClip[] clips;
        bool wasOn = true;

        public static void Init(GameObject host)
        {
            inst = host.AddComponent<Sfx>();
            inst.src = NewSource(host);
            inst.starSrc = NewSource(host);
            inst.party = NewSource(host);
            inst.crackers = NewSource(host);
            inst.Build();
            inst.StartMusic(host);
        }

        static AudioSource NewSource(GameObject host)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            return s;
        }

        void StartMusic(GameObject host)
        {
            var clip = Resources.Load<AudioClip>("Audio/music");
            if (clip == null) return;
            music = NewSource(host);
            music.clip = clip;
            music.loop = true;
            music.volume = MusicVolume;
            if (Save.Sound) music.Play();
        }

        // Follows the Sound switch (Pause / Settings), no extra wiring needed.
        void Update()
        {
            bool on = Save.Sound;
            if (wasOn && !on)
            {
                src.Stop();
                starSrc.Stop();
                StopCelebration();
            }
            wasOn = on;
            if (music == null) return;
            if (on && !music.isPlaying) music.Play();
            else if (!on && music.isPlaying) music.Pause();
        }

        public static void Play(Id id)
        {
            if (inst == null || !Save.Sound) return;
            var source = id == Id.Win || id == Id.Cheer ? inst.party : inst.src;
            source.PlayOneShot(inst.clips[(int)id]);
        }

        /// <summary>The ping of star 0, 1 or 2, each higher than the one before.</summary>
        public static void PlayStar(int star)
        {
            if (inst == null || !Save.Sound) return;
            inst.starSrc.pitch = StarPitch[Mathf.Clamp(star, 0, StarPitch.Length - 1)];
            inst.starSrc.PlayOneShot(inst.clips[(int)Id.Star]);
        }

        /// <summary>One firecracker pop at the given pitch and volume (0..1), so a volley does not sound stamped.</summary>
        public static void PlayFirecracker(float pitch, float volume)
        {
            if (inst == null || !Save.Sound) return;
            inst.crackers.pitch = pitch;
            inst.crackers.PlayOneShot(inst.clips[(int)Id.Firecracker], volume);
        }

        /// <summary>Cuts the fanfare, cheer and firecrackers (Level complete closed).</summary>
        public static void StopCelebration()
        {
            if (inst == null) return;
            inst.party.Stop();
            inst.crackers.Stop();
        }

        void Build()
        {
            clips = new AudioClip[Files.Length];
            for (int i = 0; i < Files.Length; i++)
            {
                // a real audio file replaces the generated sound when present
                clips[i] = Resources.Load<AudioClip>("Audio/" + Files[i]);
                if (clips[i] == null) clips[i] = SfxSynth.Clip(Files[i], Generate((Id)i));
            }
        }

        public static float[] Generate(Id id)
        {
            switch (id)
            {
                case Id.Click: return SfxSynth.Click();
                case Id.Slide: return SfxSynth.Exit();
                case Id.Error: return SfxSynth.Bonk();
                case Id.Win: return SfxSynth.Fanfare();
                case Id.Hint: return SfxSynth.Sparkle();
                case Id.Lose: return SfxSynth.WahWah();
                case Id.Star: return SfxSynth.Star();
                case Id.Coin: return SfxSynth.Coin();
                case Id.Cheer: return SfxSynth.Cheer();
                case Id.Firecracker: return SfxSynth.Firecracker();
                default: return SfxSynth.Clear();
            }
        }
    }
}

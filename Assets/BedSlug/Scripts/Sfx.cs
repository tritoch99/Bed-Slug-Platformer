using System.Collections.Generic;
using UnityEngine;

namespace BedSlug
{
    public enum Sound { Jump, Land, Swipe, Shred, Crash, Knock, Door, Treat, Checkpoint, Hurt, Meow, Win, Lose, Click, Purr, Splash, Pounce, Bark, Sizzle, Clang, Whoosh, Beep, Rev, Suck, Boom }

    /// <summary>
    /// Synthesized placeholder audio plus a static gain layer (Music / SFX volume).
    /// Lives on a DontDestroyOnLoad object so the music keeps playing across scene reloads.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static float MusicVolume = 0.6f;
        public static float SfxVolume = 0.8f;

        const int Rate = 44100;
        static Sfx instance;
        static readonly Dictionary<Sound, AudioClip> clips = new();
        static readonly System.Random rng = new(1234);

        AudioSource music, ambient;
        readonly List<AudioSource> voices = new();
        LevelTheme ambientTheme = (LevelTheme)(-1);

        public static Sfx Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("BedSlug Audio");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<Sfx>();
                    instance.Init();
                }
                return instance;
            }
        }

        void Init()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.clip = MakeMusic(); music.volume = 0.35f * MusicVolume; music.Play();
            ambient = gameObject.AddComponent<AudioSource>();
            ambient.loop = true;
            for (int i = 0; i < 10; i++)
            {
                var v = gameObject.AddComponent<AudioSource>();
                v.playOnAwake = false;
                voices.Add(v);
            }
        }

        void Update()
        {
            music.volume = 0.35f * MusicVolume * duck;
            ambient.volume = 0.25f * SfxVolume;
            duck = Mathf.MoveTowards(duck, 1f, Time.unscaledDeltaTime * 0.5f);
        }

        float duck = 1f;
        public static void Duck(float to) { Instance.duck = to; }

        public static void SetAmbient(LevelTheme theme)
        {
            var s = Instance;
            if (s.ambientTheme == theme) return;
            s.ambientTheme = theme;
            s.ambient.clip = MakeAmbient(theme);
            s.ambient.Play();
        }

        public static void Play(Sound sound, float volume = 1f, float pitchJitter = 0.06f)
        {
            var s = Instance;
            if (!clips.TryGetValue(sound, out var clip) || clip == null) clips[sound] = clip = Make(sound);
            AudioSource voice = null;
            foreach (var v in s.voices) if (!v.isPlaying) { voice = v; break; }
            voice ??= s.voices[0];
            voice.clip = clip;
            voice.volume = volume * SfxVolume;
            voice.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * pitchJitter;
            voice.Play();
        }

        // ------------------------------------------------------------------ synthesis
        static AudioClip Clip(string name, float[] data)
        {
            // 5 ms fade in / out so nothing clicks
            int f = Mathf.Min(Rate / 200, data.Length / 2);
            for (int i = 0; i < f; i++) { float g = i / (float)f; data[i] *= g; data[data.Length - 1 - i] *= g; }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise() => (float)rng.NextDouble() * 2f - 1f;

        static float[] Tone(float seconds, System.Func<float, float> freq, System.Func<float, float> env, int wave = 0)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += freq(t) / Rate;
                float p = (float)(phase % 1.0);
                float s = wave switch
                {
                    1 => p < 0.5f ? 1f : -1f,                 // square
                    2 => 1f - 4f * Mathf.Abs(p - 0.5f),       // triangle
                    _ => Mathf.Sin(p * Mathf.PI * 2f),        // sine
                };
                d[i] = s * env(t);
            }
            return d;
        }

        static float[] NoiseBurst(float seconds, float lowpass, System.Func<float, float> env)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            float y = 0;
            for (int i = 0; i < n; i++)
            {
                y += (Noise() - y) * lowpass;
                d[i] = y * env(i / (float)n) * 2f;
            }
            return d;
        }

        static float[] Mix(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n = Mathf.Max(n, p.Length);
            var d = new float[n];
            foreach (var p in parts) for (int i = 0; i < p.Length; i++) d[i] += p[i];
            return d;
        }

        static float[] Notes(float[] freqs, float each, float overlap, int wave, float vol)
        {
            int step = (int)(each * Rate);
            int n = step * freqs.Length + (int)(overlap * Rate);
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                var note = Tone(each + overlap, _ => freqs[k], t => vol * (1f - t) * Mathf.Min(1f, t * 30f), wave);
                for (int i = 0; i < note.Length && k * step + i < n; i++) d[k * step + i] += note[i];
            }
            return d;
        }

        static AudioClip Make(Sound s)
        {
            switch (s)
            {
                case Sound.Jump:
                    return Clip("jump", Tone(0.12f, t => 380 + 420 * t, t => 0.35f * (1 - t), 2));
                case Sound.Land:
                    return Clip("land", NoiseBurst(0.08f, 0.08f, t => 0.5f * (1 - t) * (1 - t)));
                case Sound.Swipe:
                    return Clip("swipe", NoiseBurst(0.13f, 0.35f, t => 0.45f * Mathf.Sin(t * Mathf.PI)));
                case Sound.Shred:
                    {
                        var d = NoiseBurst(0.22f, 0.6f, t => 0.5f * (1 - t));
                        for (int i = 0; i < d.Length; i++) d[i] *= (i / 900) % 2 == 0 ? 1f : 0.3f;   // ripping stutter
                        return Clip("shred", d);
                    }
                case Sound.Crash:
                    return Clip("crash", Mix(NoiseBurst(0.35f, 0.7f, t => 0.6f * Mathf.Pow(1 - t, 3)),
                        Tone(0.3f, t => 2200 + 900 * Mathf.Sin(t * 60), t => 0.15f * (1 - t)),
                        Tone(0.25f, t => 3100, t => 0.1f * Mathf.Pow(1 - t, 2))));
                case Sound.Knock:
                    return Clip("knock", Tone(0.1f, t => 220 - 80 * t, t => 0.45f * (1 - t), 2));
                case Sound.Door:
                    return Clip("door", Tone(0.45f, t => 140 + 90 * Mathf.Sin(t * 9), t => 0.18f * Mathf.Sin(t * Mathf.PI), 1));
                case Sound.Treat:
                    return Clip("treat", Tone(0.09f, t => 880 + 440 * t, t => 0.35f * (1 - t)));
                case Sound.Checkpoint:
                    return Clip("checkpoint", Notes(new[] { 659f, 988f }, 0.1f, 0.05f, 2, 0.3f));
                case Sound.Meow:
                case Sound.Hurt:
                    {
                        float bend = s == Sound.Hurt ? -1f : 1f;
                        return Clip("meow", Tone(0.38f,
                            t => (s == Sound.Hurt ? 700 : 560) + bend * 260 * Mathf.Sin(t * Mathf.PI) + 25 * Mathf.Sin(t * 70),
                            t => 0.3f * Mathf.Sin(Mathf.PI * Mathf.Min(1, t * 1.15f)), 2));
                    }
                case Sound.Win:
                    return Clip("win", Notes(new[] { 523f, 659f, 784f, 1047f }, 0.12f, 0.12f, 2, 0.3f));
                case Sound.Lose:
                    return Clip("lose", Notes(new[] { 392f, 330f, 262f }, 0.18f, 0.12f, 2, 0.3f));
                case Sound.Click:
                    return Clip("click", NoiseBurst(0.02f, 0.5f, t => 0.4f * (1 - t)));
                case Sound.Splash:
                    return Clip("splash", NoiseBurst(0.4f, 0.25f, t => 0.5f * Mathf.Pow(1 - t, 2)));
                case Sound.Purr:
                    {
                        var d = NoiseBurst(1.6f, 0.04f, t => 0.9f * Mathf.Sin(t * Mathf.PI));
                        for (int i = 0; i < d.Length; i++) d[i] *= 0.5f + 0.5f * Mathf.Sin(i / (float)Rate * Mathf.PI * 2 * 24);
                        return Clip("purr", d);
                    }
                case Sound.Pounce:
                    return Clip("pounce", Mix(Tone(0.22f, t => 300 + 900 * t * t, t => 0.35f * (1 - t), 2),
                        NoiseBurst(0.15f, 0.3f, t => 0.3f * (1 - t))));
                case Sound.Bark:
                    {
                        var a = Mix(Tone(0.12f, t => 320 - 140 * t, t => 0.45f * Mathf.Sin(t * Mathf.PI), 1),
                            NoiseBurst(0.12f, 0.3f, t => 0.25f * (1 - t)));
                        var d = new float[a.Length * 2 + Rate / 12];
                        System.Array.Copy(a, d, a.Length);
                        System.Array.Copy(a, 0, d, a.Length + Rate / 12, a.Length);   // "woof woof"
                        return Clip("bark", d);
                    }
                case Sound.Sizzle:
                    {
                        var d = NoiseBurst(0.5f, 0.85f, t => 0.25f * Mathf.Sin(t * Mathf.PI));
                        for (int i = 0; i < d.Length; i++) d[i] *= 0.6f + 0.4f * Mathf.Sin(i * 0.013f) * Mathf.Sin(i * 0.0021f);
                        return Clip("sizzle", d);
                    }
                case Sound.Clang:
                    return Clip("clang", Mix(Tone(0.5f, t => 520, t => 0.22f * Mathf.Pow(1 - t, 3)),
                        Tone(0.5f, t => 1340, t => 0.12f * Mathf.Pow(1 - t, 4)),
                        NoiseBurst(0.2f, 0.5f, t => 0.35f * Mathf.Pow(1 - t, 2))));
                case Sound.Whoosh:
                    return Clip("whoosh", NoiseBurst(0.45f, 0.06f, t => 0.7f * Mathf.Sin(t * Mathf.PI)));
                case Sound.Beep:
                    {
                        var a = Tone(0.08f, t => 1320, t => 0.25f * (1 - t * 0.3f), 1);
                        var b = Tone(0.12f, t => 1760, t => 0.25f * (1 - t), 1);
                        var d = new float[a.Length + b.Length + Rate / 25];
                        System.Array.Copy(a, d, a.Length);
                        System.Array.Copy(b, 0, d, a.Length + Rate / 25, b.Length);   // "beep-boop"
                        return Clip("beep", d);
                    }
                case Sound.Rev:
                    return Clip("rev", Mix(Tone(0.8f, t => 70 + 160 * t * t, t => 0.3f * Mathf.Min(1f, t * 4f), 2),
                        NoiseBurst(0.8f, 0.2f, t => 0.25f * t)));
                case Sound.Suck:
                    {
                        var d = Mix(NoiseBurst(0.6f, 0.12f, t => 0.35f * Mathf.Sin(t * Mathf.PI)),
                            Tone(0.6f, t => 230 + Mathf.Sin(t * 40f) * 8f, t => 0.12f * Mathf.Sin(t * Mathf.PI), 2));
                        return Clip("suck", d);
                    }
                case Sound.Boom:
                    return Clip("boom", Mix(Tone(1.2f, t => 90 - 60 * t, t => 0.6f * Mathf.Pow(1 - t, 2)),
                        NoiseBurst(1.2f, 0.35f, t => 0.7f * Mathf.Pow(1 - t, 3))));
            }
            return Clip("none", new float[64]);
        }

        static AudioClip MakeAmbient(LevelTheme theme)
        {
            int n = Rate * 6;
            var d = new float[n];
            float brown = 0;
            for (int i = 0; i < n; i++)
            {
                brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f);
                d[i] = brown * 0.25f;
            }
            if (theme == LevelTheme.Outdoor)
            {
                // a few bird chirps
                for (int b = 0; b < 5; b++)
                {
                    int start = (int)((0.6f + b * 1.1f) * Rate);
                    var chirp = Tone(0.12f, t => 2600 + 900 * Mathf.Sin(t * 20), t => 0.08f * Mathf.Sin(t * Mathf.PI));
                    for (int i = 0; i < chirp.Length && start + i < n; i++) d[start + i] += chirp[i];
                }
            }
            else if (theme == LevelTheme.Clinic)
            {
                // distant monitor beeps
                for (int k = 0; k < 3; k++)
                {
                    int start = (int)((0.5f + k * 2f) * Rate);
                    var beep = Tone(0.08f, _ => 1320, t => 0.04f * Mathf.Sin(t * Mathf.PI));
                    for (int i = 0; i < beep.Length; i++) d[start + i] += beep[i];
                }
            }
            else if (theme == LevelTheme.Night)
            {
                // soft clock tick
                for (int k = 0; k < 6; k++)
                {
                    int start = k * Rate;
                    var tick = Tone(0.02f, _ => 1800, t => 0.06f * (1 - t));
                    for (int i = 0; i < tick.Length; i++) d[start + i] += tick[i];
                }
            }
            // crossfade the loop seam
            int fade = Rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                d[i] = d[i] * g + d[n - fade + i] * (1 - g);
            }
            var clip = AudioClip.Create("ambient", n - fade, 1, Rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(d, trimmed, n - fade);
            clip.SetData(trimmed, 0);
            return clip;
        }

        static AudioClip MakeMusic()
        {
            // A sleepy pentatonic lullaby: triangle melody over soft sine bass, 16 bars at 84 bpm.
            float beat = 60f / 84f;
            int[] melody = { 7, 9, 12, 9, 7, 4, 2, 4, 7, 9, 7, 4, 2, 0, 2, -1,
                             4, 7, 9, 7, 12, 9, 7, 9, 7, 4, 2, 4, 2, 0, 0, -1 };
            int[] bass = { 0, 0, -5, -5, -3, -3, -7, -7 };
            int n = (int)(melody.Length * beat * Rate);
            var d = new float[n];
            float root = 261.63f;
            for (int k = 0; k < melody.Length; k++)
            {
                if (melody[k] < 0) continue;
                float f = root * Mathf.Pow(2f, melody[k] / 12f);
                var note = Tone(beat * 0.95f, _ => f, t => 0.16f * Mathf.Min(1, t * 20) * Mathf.Pow(1 - t, 1.5f), 2);
                int start = (int)(k * beat * Rate);
                for (int i = 0; i < note.Length && start + i < n; i++) d[start + i] += note[i];
            }
            float barLen = beat * 4;
            for (int b = 0; b < bass.Length; b++)
            {
                float f = root / 2f * Mathf.Pow(2f, bass[b] / 12f);
                var note = Tone(barLen, _ => f, t => 0.14f * Mathf.Min(1, t * 10) * (1 - t * 0.6f));
                int start = (int)(b * barLen * Rate);
                for (int i = 0; i < note.Length && start + i < n; i++) d[start + i] += note[i];
            }
            var clip = AudioClip.Create("lullaby", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}

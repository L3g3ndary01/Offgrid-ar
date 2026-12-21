using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    public enum SoundId
    {
        UiClick, UiConfirm, UiBack, Error, Countdown,
        ShotPistol, ShotRifle, ShotShotgun, ShotSniper, ShotHeavy, ShotPlasma,
        Reload, Empty, Hit, Kill, PlayerHurt, EnemyShot,
        Explosion, Emp, Smoke, ShieldUp, ShieldBreak, MineArm, MineBeep, Heal,
        CaseOpen, CaseReveal, CaseRare, LevelUp, Purchase, WaveStart, Victory, Defeat
    }

    /// <summary>
    /// Synthesises every sound effect at runtime. No audio files are shipped, so there are no licence questions
    /// and the download stays small. Clips are cached in memory.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 22050;

        private static float[] NewBuffer(float seconds)
        {
            return new float[Mathf.Max(1, (int)(seconds * SampleRate))];
        }

        private static void AddTone(float[] buf, float startSec, float durSec, float f0, float f1, float amp, float decayRate, float harmonic = 0f)
        {
            int start = (int)(startSec * SampleRate);
            int len = Mathf.Max(1, (int)(durSec * SampleRate));
            double phase = 0;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                float t = (float)i / len;
                float freq = f0 + (f1 - f0) * t;
                phase += 2.0 * Math.PI * freq / SampleRate;
                float attack = Mathf.Min(1f, i / 32f);
                float env = Mathf.Exp(-decayRate * t) * attack * (1f - t * t * 0.25f);
                double s = Math.Sin(phase);
                if (harmonic > 0f) s += harmonic * Math.Sin(phase * 2.0) + harmonic * 0.4 * Math.Sin(phase * 3.0);
                buf[start + i] += (float)s * amp * env;
            }
        }

        private static void AddNoise(float[] buf, float startSec, float durSec, float amp, float decayRate, float smoothing, int seed, float attackSec = 0.002f)
        {
            int start = (int)(startSec * SampleRate);
            int len = Mathf.Max(1, (int)(durSec * SampleRate));
            var rng = new XorShiftRng((ulong)(uint)seed + 7919UL);
            float prev = 0f;
            float attackSamples = Mathf.Max(1f, attackSec * SampleRate);
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                float t = (float)i / len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev += (white - prev) * (1f - smoothing);
                float env = Mathf.Exp(-decayRate * t) * Mathf.Min(1f, i / attackSamples) * (1f - t * 0.2f);
                buf[start + i] += prev * amp * env;
            }
        }

        private static AudioClip Finish(string name, float[] buf)
        {
            float peak = 0.0001f;
            for (int i = 0; i < buf.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
            if (peak > 0.98f)
            {
                float scale = 0.98f / peak;
                for (int i = 0; i < buf.Length; i++) buf[i] *= scale;
            }
            AudioClip clip = AudioClip.Create(name, buf.Length, 1, SampleRate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        public static AudioClip Build(SoundId id)
        {
            float[] b;
            switch (id)
            {
                case SoundId.UiClick:
                    b = NewBuffer(0.07f); AddTone(b, 0f, 0.06f, 720f, 900f, 0.32f, 6f); return Finish("ui_click", b);
                case SoundId.UiConfirm:
                    b = NewBuffer(0.2f); AddTone(b, 0f, 0.08f, 540f, 660f, 0.32f, 5f); AddTone(b, 0.07f, 0.11f, 660f, 990f, 0.32f, 4f); return Finish("ui_confirm", b);
                case SoundId.UiBack:
                    b = NewBuffer(0.12f); AddTone(b, 0f, 0.1f, 520f, 320f, 0.3f, 5f); return Finish("ui_back", b);
                case SoundId.Error:
                    b = NewBuffer(0.26f); AddTone(b, 0f, 0.09f, 190f, 170f, 0.4f, 3f, 0.5f); AddTone(b, 0.12f, 0.11f, 170f, 140f, 0.4f, 3f, 0.5f); return Finish("ui_error", b);
                case SoundId.Countdown:
                    b = NewBuffer(0.12f); AddTone(b, 0f, 0.1f, 660f, 660f, 0.4f, 5f); return Finish("countdown", b);
                case SoundId.ShotPistol:
                    b = NewBuffer(0.16f); AddNoise(b, 0f, 0.14f, 0.75f, 9f, 0.6f, 11); AddTone(b, 0f, 0.12f, 230f, 70f, 0.55f, 6f); return Finish("shot_pistol", b);
                case SoundId.ShotRifle:
                    b = NewBuffer(0.15f); AddNoise(b, 0f, 0.12f, 0.85f, 11f, 0.5f, 23); AddTone(b, 0f, 0.1f, 190f, 60f, 0.5f, 7f); return Finish("shot_rifle", b);
                case SoundId.ShotShotgun:
                    b = NewBuffer(0.34f); AddNoise(b, 0f, 0.3f, 1f, 6f, 0.82f, 37); AddTone(b, 0f, 0.26f, 115f, 40f, 0.8f, 4f); return Finish("shot_shotgun", b);
                case SoundId.ShotSniper:
                    b = NewBuffer(0.42f); AddNoise(b, 0f, 0.34f, 1f, 7f, 0.35f, 41); AddTone(b, 0f, 0.14f, 520f, 90f, 0.45f, 6f); AddTone(b, 0f, 0.34f, 62f, 38f, 0.6f, 4f); return Finish("shot_sniper", b);
                case SoundId.ShotHeavy:
                    b = NewBuffer(0.15f); AddNoise(b, 0f, 0.12f, 0.8f, 10f, 0.75f, 53); AddTone(b, 0f, 0.13f, 125f, 45f, 0.7f, 5f); return Finish("shot_heavy", b);
                case SoundId.ShotPlasma:
                    b = NewBuffer(0.26f); AddTone(b, 0f, 0.22f, 1600f, 220f, 0.5f, 3.5f); AddTone(b, 0f, 0.22f, 900f, 180f, 0.25f, 3.5f, 0.4f); AddNoise(b, 0f, 0.1f, 0.15f, 8f, 0.4f, 59); return Finish("shot_plasma", b);
                case SoundId.Reload:
                    b = NewBuffer(0.5f); AddNoise(b, 0f, 0.05f, 0.45f, 9f, 0.3f, 61); AddTone(b, 0.1f, 0.06f, 430f, 300f, 0.35f, 6f); AddNoise(b, 0.3f, 0.06f, 0.5f, 8f, 0.3f, 67); AddTone(b, 0.32f, 0.07f, 620f, 480f, 0.3f, 6f); return Finish("reload", b);
                case SoundId.Empty:
                    b = NewBuffer(0.06f); AddTone(b, 0f, 0.05f, 1250f, 900f, 0.3f, 8f); return Finish("empty", b);
                case SoundId.Hit:
                    b = NewBuffer(0.08f); AddTone(b, 0f, 0.06f, 950f, 520f, 0.42f, 8f); AddNoise(b, 0f, 0.04f, 0.2f, 9f, 0.2f, 71); return Finish("hit", b);
                case SoundId.Kill:
                    b = NewBuffer(0.24f); AddTone(b, 0f, 0.18f, 420f, 1050f, 0.45f, 3.2f); AddNoise(b, 0f, 0.12f, 0.3f, 7f, 0.4f, 73); return Finish("kill", b);
                case SoundId.PlayerHurt:
                    b = NewBuffer(0.24f); AddTone(b, 0f, 0.2f, 165f, 85f, 0.65f, 4f, 0.3f); AddNoise(b, 0f, 0.12f, 0.45f, 8f, 0.7f, 79); return Finish("player_hurt", b);
                case SoundId.EnemyShot:
                    b = NewBuffer(0.18f); AddTone(b, 0f, 0.15f, 720f, 240f, 0.32f, 5f, 0.25f); return Finish("enemy_shot", b);
                case SoundId.Explosion:
                    b = NewBuffer(0.8f); AddNoise(b, 0f, 0.72f, 1f, 3.2f, 0.92f, 83); AddTone(b, 0f, 0.6f, 72f, 30f, 0.85f, 3f); return Finish("explosion", b);
                case SoundId.Emp:
                    b = NewBuffer(0.6f); AddTone(b, 0f, 0.5f, 1300f, 120f, 0.45f, 2f, 0.35f); AddNoise(b, 0f, 0.3f, 0.3f, 5f, 0.5f, 89); AddTone(b, 0f, 0.3f, 2400f, 300f, 0.22f, 3f); return Finish("emp", b);
                case SoundId.Smoke:
                    b = NewBuffer(0.7f); AddNoise(b, 0f, 0.65f, 0.42f, 2.4f, 0.97f, 97, 0.05f); return Finish("smoke", b);
                case SoundId.ShieldUp:
                    b = NewBuffer(0.32f); AddTone(b, 0f, 0.28f, 300f, 920f, 0.45f, 2.4f, 0.2f); return Finish("shield_up", b);
                case SoundId.ShieldBreak:
                    b = NewBuffer(0.34f); AddNoise(b, 0f, 0.3f, 0.55f, 5f, 0.3f, 101); AddTone(b, 0f, 0.3f, 900f, 190f, 0.4f, 3f); return Finish("shield_break", b);
                case SoundId.MineArm:
                    b = NewBuffer(0.2f); AddTone(b, 0f, 0.06f, 880f, 880f, 0.3f, 6f); AddTone(b, 0.09f, 0.06f, 1180f, 1180f, 0.3f, 6f); return Finish("mine_arm", b);
                case SoundId.MineBeep:
                    b = NewBuffer(0.06f); AddTone(b, 0f, 0.05f, 1320f, 1320f, 0.3f, 6f); return Finish("mine_beep", b);
                case SoundId.Heal:
                    b = NewBuffer(0.5f); AddTone(b, 0f, 0.13f, 520f, 520f, 0.3f, 2f); AddTone(b, 0.09f, 0.13f, 660f, 660f, 0.3f, 2f); AddTone(b, 0.18f, 0.2f, 780f, 820f, 0.32f, 2f); return Finish("heal", b);
                case SoundId.CaseOpen:
                    b = NewBuffer(0.6f); AddTone(b, 0f, 0.5f, 200f, 920f, 0.4f, 1.2f, 0.15f); AddNoise(b, 0f, 0.42f, 0.22f, 2f, 0.85f, 103, 0.05f); return Finish("case_open", b);
                case SoundId.CaseReveal:
                    b = NewBuffer(0.6f); AddTone(b, 0f, 0.5f, 523f, 523f, 0.3f, 2.4f); AddTone(b, 0f, 0.5f, 659f, 659f, 0.26f, 2.4f); AddTone(b, 0f, 0.5f, 784f, 784f, 0.24f, 2.4f); return Finish("case_reveal", b);
                case SoundId.CaseRare:
                    b = NewBuffer(0.95f); AddTone(b, 0f, 0.2f, 523f, 523f, 0.3f, 2.5f); AddTone(b, 0.09f, 0.2f, 659f, 659f, 0.3f, 2.5f); AddTone(b, 0.18f, 0.2f, 784f, 784f, 0.3f, 2.5f); AddTone(b, 0.27f, 0.5f, 1046f, 1046f, 0.36f, 2f, 0.2f); AddNoise(b, 0.27f, 0.4f, 0.12f, 3f, 0.2f, 107); return Finish("case_rare", b);
                case SoundId.LevelUp:
                    b = NewBuffer(1.0f); AddTone(b, 0f, 0.18f, 392f, 392f, 0.3f, 2.5f); AddTone(b, 0.1f, 0.18f, 523f, 523f, 0.3f, 2.5f); AddTone(b, 0.2f, 0.18f, 659f, 659f, 0.3f, 2.5f); AddTone(b, 0.3f, 0.18f, 784f, 784f, 0.3f, 2.5f); AddTone(b, 0.4f, 0.5f, 1046f, 1046f, 0.36f, 2f, 0.2f); return Finish("level_up", b);
                case SoundId.Purchase:
                    b = NewBuffer(0.3f); AddTone(b, 0f, 0.1f, 660f, 660f, 0.3f, 4f); AddTone(b, 0.08f, 0.18f, 880f, 990f, 0.32f, 3.5f); AddNoise(b, 0.08f, 0.1f, 0.08f, 6f, 0.2f, 109); return Finish("purchase", b);
                case SoundId.WaveStart:
                    b = NewBuffer(0.6f); AddTone(b, 0f, 0.32f, 220f, 330f, 0.45f, 1.5f, 0.3f); AddTone(b, 0.14f, 0.36f, 330f, 440f, 0.36f, 1.5f, 0.3f); return Finish("wave_start", b);
                case SoundId.Victory:
                    b = NewBuffer(1.0f); AddTone(b, 0f, 0.22f, 523f, 523f, 0.32f, 2f); AddTone(b, 0.14f, 0.22f, 659f, 659f, 0.32f, 2f); AddTone(b, 0.28f, 0.22f, 784f, 784f, 0.32f, 2f); AddTone(b, 0.42f, 0.5f, 1046f, 1046f, 0.38f, 1.8f, 0.2f); return Finish("victory", b);
                case SoundId.Defeat:
                    b = NewBuffer(1.0f); AddTone(b, 0f, 0.24f, 392f, 392f, 0.32f, 2f); AddTone(b, 0.18f, 0.24f, 330f, 330f, 0.32f, 2f); AddTone(b, 0.36f, 0.24f, 262f, 262f, 0.32f, 2f); AddTone(b, 0.54f, 0.42f, 196f, 180f, 0.35f, 1.8f); return Finish("defeat", b);
            }
            b = NewBuffer(0.05f); AddTone(b, 0f, 0.05f, 500f, 500f, 0.2f, 6f); return Finish("unknown", b);
        }
    }

    /// <summary>Pooled 2D/3D sound playback. Master and SFX volumes follow the saved settings.</summary>
    public sealed class AudioService : MonoBehaviour
    {
        private readonly Dictionary<SoundId, AudioClip> _clips = new Dictionary<SoundId, AudioClip>();
        private AudioSource[] _pool;
        private int _next;
        private float _master = 0.85f;
        private float _sfx = 0.9f;

        public void Init()
        {
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                _clips[id] = ProceduralAudio.Build(id);
            }
            _pool = new AudioSource[14];
            for (int i = 0; i < _pool.Length; i++)
            {
                var go = new GameObject("SfxSource" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _pool[i] = src;
            }
        }

        public void ApplySettings(SettingsData settings)
        {
            if (settings == null) return;
            _master = Mathf.Clamp01(settings.MasterVolume);
            _sfx = Mathf.Clamp01(settings.SfxVolume);
            AudioListener.volume = _master;
        }

        public float SfxVolume { get { return _sfx; } }

        public void PlayUi(SoundId id, float volume = 1f)
        {
            Play(id, volume * 0.9f, 1f);
        }

        public void Play(SoundId id, float volume = 1f, float pitch = 1f)
        {
            PlayInternal(id, volume, pitch, 0f, Vector3.zero);
        }

        public void PlayAt(SoundId id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            PlayInternal(id, volume, pitch, 0.85f, position);
        }

        private void PlayInternal(SoundId id, float volume, float pitch, float spatialBlend, Vector3 position)
        {
            AudioClip clip;
            if (_pool == null || !_clips.TryGetValue(id, out clip) || clip == null) return;
            AudioSource src = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            src.Stop();
            src.clip = clip;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(volume * _sfx);
            src.spatialBlend = spatialBlend;
            if (spatialBlend > 0f)
            {
                src.transform.position = position;
                src.minDistance = 1.5f;
                src.maxDistance = 30f;
                src.rolloffMode = AudioRolloffMode.Linear;
            }
            src.Play();
        }
    }
}

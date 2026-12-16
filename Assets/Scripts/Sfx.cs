using System.Collections.Generic;
using UnityEngine;
using System.Runtime.InteropServices;

namespace HammerForge
{
    /// 효과음 + 배경음. 소리 파일은 Resources/Audio (8비트 합성)
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        public static bool Enabled = true;
        static bool musicOn = true;
        public static bool MusicEnabled { get => musicOn; set { musicOn = value; if (I != null) I.ApplyMusic(); } }

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource musA, musB; string musName;
        const float MusicVol = 0.45f;

        void Awake()
        {
            I = this;
            for (int i = 0; i < 10; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; pool.Add(s); }
            musA = gameObject.AddComponent<AudioSource>(); musB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musA, musB }) { m.playOnAwake = false; m.loop = true; m.volume = 0; }
            foreach (var c in Resources.LoadAll<AudioClip>("Audio")) clips[c.name] = c;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HFAudio_Playback();
        static void IosSession() { HFAudio_Playback(); }
#else
        static void IosSession() { }
#endif
        void Start() { IosSession(); }
        void OnApplicationPause(bool p) { if (!p) IosSession(); }

        AudioClip Get(string name) => clips.TryGetValue(name, out var c) ? c : null;

        /// 효과음 재생 (pitchVar: 살짝씩 다르게 들리게)
        public static void Play(string name, float vol = 1, float pitchVar = 0.04f)
        {
            if (!Enabled || I == null) return;
            var c = I.Get(name); if (c == null) return;
            AudioSource src = null;
            foreach (var s in I.pool) if (!s.isPlaying) { src = s; break; }
            if (src == null) src = I.pool[Random.Range(0, I.pool.Count)];
            src.clip = c; src.volume = vol; src.pitch = 1 + (Random.value * 2 - 1) * pitchVar; src.Play();
        }

        public static void PlayAt(string name, float vol, float pitch)
        {
            if (!Enabled || I == null) return;
            var c = I.Get(name); if (c == null) return;
            AudioSource src = null;
            foreach (var s in I.pool) if (!s.isPlaying) { src = s; break; }
            if (src == null) src = I.pool[Random.Range(0, I.pool.Count)];
            src.clip = c; src.volume = vol; src.pitch = pitch; src.Play();
        }

        // 퍼펙트 연속: 도 레 미 솔 라 도 … 로 올라감
        static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16 };

        /// 망치질: 2 퍼펙트 / 1 보통 / 0 빗나감. streak = 연속 퍼펙트 수(1부터)
        public void Clang(int q, int streak = 1)
        {
            if (q == 2)
            {
                int k = Mathf.Clamp(streak - 1, 0, Scale.Length - 1);
                float p = Mathf.Pow(2, Scale[k] / 12f);
                PlayAt("strike_perfect_" + Random.Range(0, 3), 1, Mathf.Pow(2, Mathf.Min(k, 4) / 12f));
                PlayAt("chime", 0.55f, p);
            }
            else if (q == 1) Play("strike_good_" + Random.Range(0, 3), 0.85f, 0.05f);
            else { Play("strike_miss", 0.7f); Play("hiss", 0.45f, 0.1f); }
        }

        // ----- 배경음 (교차 페이드) -----
        public static void Music(string name)
        {
            if (I == null || I.musName == name) return;
            I.musName = name;
            var c = I.Get(name);
            (I.musA, I.musB) = (I.musB, I.musA);   // A = 새 곡, B = 나가는 곡
            I.musA.clip = c; I.musA.volume = 0;
            if (c != null) I.musA.Play();
        }

        void ApplyMusic() { if (!musicOn) { musA.volume = 0; musB.volume = 0; } }

        void Update()
        {
            float target = musicOn ? MusicVol : 0, dt = Time.unscaledDeltaTime;
            musA.volume = Mathf.MoveTowards(musA.volume, target, dt * MusicVol / 0.6f);
            musB.volume = Mathf.MoveTowards(musB.volume, 0, dt * MusicVol / 0.4f);
            if (musB.volume <= 0 && musB.isPlaying) musB.Stop();
        }
    }
}

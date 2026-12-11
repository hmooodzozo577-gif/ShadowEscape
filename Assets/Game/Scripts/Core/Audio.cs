using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape
{
    // Plays the asset pack's WAV bank (Resources/Audio). Nobody has listened to these sounds yet: mix values are starting points.
    // Buses follow audio.json: music -14 dB, sfx -6 dB, voices -8 dB, ui -8 dB, then the user's volume settings.
    public sealed class Audio : MonoBehaviour
    {
        static Audio instance; static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> volume = new Dictionary<string, float>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        AudioSource[] pool; int next; AudioSource musicA, musicB; string musicName; bool aActive = true; float musicTarget, musicFade;
        public static float MasterVolume = 1f, MusicVolume = .8f, SfxVolume = .9f;
        public static string StepSurface = "Stone";           // "Stone" (Dungeon, Tower) or "Grass" (Courtyard)
        AudioSource ambience; string ambienceName; float ambienceTarget;
        // Quiet loop under the music (Amb_Dungeon / Amb_Courtyard / Amb_Tower, about -30 dBFS RMS). null stops it.
        public static void Ambience(string name)
        {
            var inst = Instance; if (inst.ambienceName == name) return; inst.ambienceName = name;
            if (inst.ambience == null) { inst.ambience = inst.gameObject.AddComponent<AudioSource>(); inst.ambience.loop = true; inst.ambience.playOnAwake = false; inst.ambience.volume = 0f; }
            var clip = name == null ? null : Clip("Amb_" + name);
            if (clip != null) { inst.ambience.clip = clip; inst.ambience.Play(); inst.ambienceTarget = .45f; } else inst.ambienceTarget = 0f;
            if (Recorder != null) Recorder("amb", clip != null ? clip.name : "", .45f * SfxVolume * MasterVolume, 1f);
        }
        static bool Muted;

        static float Db(float db) { return Mathf.Pow(10f, db / 20f); }
        static Audio Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("Audio"); DontDestroyOnLoad(go); instance = go.AddComponent<Audio>();
                    instance.pool = new AudioSource[16];
                    for (int i = 0; i < instance.pool.Length; i++) { instance.pool[i] = go.AddComponent<AudioSource>(); instance.pool[i].playOnAwake = false; }
                    instance.musicA = go.AddComponent<AudioSource>(); instance.musicB = go.AddComponent<AudioSource>();
                    foreach (var m in new[] { instance.musicA, instance.musicB }) { m.playOnAwake = false; m.loop = true; m.volume = 0f; }
                    MasterVolume = PlayerPrefs.GetFloat("vol.master", 1f); MusicVolume = PlayerPrefs.GetFloat("vol.music", .8f); SfxVolume = PlayerPrefs.GetFloat("vol.sfx", .9f);
                }
                return instance;
            }
        }
        public static void SetVolumes(float master, float music, float sfx)
        {
            MasterVolume = master; MusicVolume = music; SfxVolume = sfx; PlayerPrefs.SetFloat("vol.master", master); PlayerPrefs.SetFloat("vol.music", music); PlayerPrefs.SetFloat("vol.sfx", sfx);
        }

        static AudioClip Clip(string name)
        {
            AudioClip c; if (clips.TryGetValue(name, out c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + name); clips[name] = c; if (c == null) Debug.LogWarning("Audio clip missing: " + name); return c;
        }
        static string Resolve(string id)
        {
            switch (id)
            {
                case "Step": return "Step_" + StepSurface + "_" + Random.Range(1, 5);
                case "Sword": case "Sword1": return "Sword_1";
                case "Sword2": return "Sword_2";
                case "Sword3": return "Sword_3";
            }
            return id;
        }
        static float BusGain(string id)
        {
            if (id.EndsWith("Voice")) return Db(-8f) * .8f;
            if (id == "Click" || id == "Locked") return Db(-8f) * .6f;
            if (id.StartsWith("Step")) return Db(-6f) * .35f;
            if (id == "BatFlap") return Db(-6f) * .4f;
            if (id == "Coin" || id == "Key" || id == "Checkpoint" || id == "Lever" || id == "Door") return Db(-6f) * .7f;
            return Db(-6f);
        }

        // id examples: Jump, Land, Sword (combo step via Sword2/3), Hit, Hurt, Coin, Key, Door, Checkpoint, Lever, Click, Death, Dash, Step...
        public static void Play(string id, float pitchVariation = .04f, float gain = 1f)
        {
            if (Muted) return;
            string name = Resolve(id); var clip = Clip(name); if (clip == null) return;
            var inst = Instance;
            float last; if (lastPlayed.TryGetValue(name, out last) && Time.unscaledTime - last < .04f) return; lastPlayed[name] = Time.unscaledTime;
            var src = inst.pool[inst.next]; inst.next = (inst.next + 1) % inst.pool.Length;
            src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation); src.volume = BusGain(name) * gain * SfxVolume * MasterVolume; src.PlayOneShot(clip, 1f);
            if (Recorder != null) Recorder("sfx", name, src.volume, src.pitch);
        }
        // Test hook (gameplay video): every sound start with its final gain, so the video's audio track can be mixed from the same WAV files.
        public static System.Action<string, string, float, float> Recorder;
        public static float MusicGain { get { return Db(-14f) * 1.8f * MusicVolume * MasterVolume; } }
        public static void PlayAt(string id, Vector3 position, float maxDistance = 14f, float pitchVariation = .04f)
        {
            var cam = Camera.main; if (cam == null) { Play(id, pitchVariation); return; }
            float d = Vector2.Distance(position, cam.transform.position); if (d > maxDistance) return;
            Play(id, pitchVariation, Mathf.Clamp01(1f - d / maxDistance * .7f));
        }

        public static void Music(string name, bool loop = true)
        {
            var inst = Instance; if (inst.musicName == name) return; inst.musicName = name;
            var clip = name == null ? null : Clip("Music_" + name);
            var from = inst.aActive ? inst.musicA : inst.musicB; var to = inst.aActive ? inst.musicB : inst.musicA; inst.aActive = !inst.aActive;
            if (clip != null) { to.clip = clip; to.loop = loop; to.time = 0f; to.Play(); }
            if (Recorder != null) Recorder("music", clip != null ? clip.name : "", MusicGain, loop ? 1f : 0f);
            inst.fadeFrom = from; inst.fadeTo = clip != null ? to : null; inst.musicFade = 0f;
        }
        public static void StopMusic() { Music(null); }
        public static float ClipLength(string clipName) { var c = Clip(clipName); return c != null ? c.length : 0f; }
        public static void SetMuted(bool muted) { Muted = muted; }
        AudioSource fadeFrom, fadeTo;
        void Update()
        {
            if (ambience != null) { ambience.volume = Mathf.MoveTowards(ambience.volume, ambienceTarget * SfxVolume * MasterVolume, Time.unscaledDeltaTime * .5f); if (ambienceTarget <= 0f && ambience.volume <= 0.001f) ambience.Stop(); }
            float gain = Db(-14f) * 1.8f * MusicVolume * MasterVolume; // clips are about -21 dBFS RMS
            musicFade = Mathf.Min(1f, musicFade + Time.unscaledDeltaTime / 1.2f);
            if (fadeFrom != null) { fadeFrom.volume = (1f - musicFade) * gain; if (musicFade >= 1f) { fadeFrom.Stop(); fadeFrom = null; } }
            if (fadeTo != null) fadeTo.volume = musicFade * gain;
        }
    }
}

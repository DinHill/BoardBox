using System.Collections.Generic;
using BaseGame.Bootstrap;
using BaseGame.Data;
using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>
    /// Every sound and the music. Screens say what happened (<see cref="Play"/>), and <see cref="SoundSet"/> says how that
    /// sounds. Browsers allow sound only after the player touched the page, so nothing plays before <see cref="Unlock"/>.
    /// Voice chat does not run through here: the web page plays it.
    /// </summary>
    public sealed class AudioService : MonoBehaviour, IGameService, ITickService
    {
        private const float Silent = 0.001f;

        [Header("Bootstrap")]
        [Tooltip("Lower starts first. Default: ServicePriorities.StartAudio.")]
        [SerializeField] private int startPriority = ServicePriorities.StartAudio;
        [Tooltip("Lower updates first. Default: ServicePriorities.TickAudio.")]
        [SerializeField] private int tickPriority = ServicePriorities.TickAudio;

        [Header("Sounds")]
        [SerializeField] private SoundSet sounds;
        [Tooltip("How many sounds can overlap. The oldest one makes room.")]
        [SerializeField, Range(4, 24)] private int voices = 12;

        private readonly Dictionary<SoundId, SoundSet.Entry> known = new Dictionary<SoundId, SoundSet.Entry>();
        private readonly SoundRules rules = new SoundRules();
        private AudioSource[] sources;
        private float[] gains;
        private AudioSource music;
        private float accentUntil;
        private float accentLevel = 1f;
        private MusicId wanted;
        private float soundVolume = 1f;
        private float musicVolume;
        private float musicLevel;
        private float duck = 1f;
        private int next;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>True once the player has touched the page.</summary>
        public bool IsUnlocked { get; private set; }

        /// <summary>True while somebody talks in voice chat: the music makes room.</summary>
        public bool IsDucked { get; set; }

        /// <summary>How loud the moves of the other players are, next to your own.</summary>
        public float OthersVolume => sounds != null ? sounds.OthersVolume : 1f;

        /// <summary>The last sound that played, for tests and the screenshot tool.</summary>
        public SoundId? Last { get; private set; }

        /// <summary>The loop that plays now, or none.</summary>
        public MusicId Music => music != null && music.isPlaying ? wanted : MusicId.None;

        public void Initialize(ServiceRegistry services)
        {
            if (sounds == null)
            {
                Debug.LogError("[BaseGame] No sounds: set the SoundSet on Systems/Game in Game.unity.", this);
                return;
            }
            foreach (SoundSet.Entry entry in sounds.Entries) known[entry.Id] = entry;
            // Made once, before any game starts.
            sources = new AudioSource[voices];
            gains = new float[voices];
            for (int i = 0; i < voices; i++) sources[i] = MakeSource();
            music = MakeSource();
            music.loop = true;
            music.priority = 0;
            music.volume = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
            BoardBoxSoundWatchPage();
#endif
        }

        /// <summary>The player touched the page, so the browser allows sound from now on.</summary>
        public void Unlock() => IsUnlocked = true;

        /// <summary>From 0 to 1, as the slider shows it.</summary>
        public void SetSoundVolume(float volume)
        {
            soundVolume = SoundRules.Loudness(volume);
            if (sources == null) return;
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i].volume = gains[i] * soundVolume;
                if (soundVolume == 0f) sources[i].Stop();
            }
            if (soundVolume == 0f) accentUntil = 0f;
        }

        /// <summary>From 0 to 1, as the slider shows it. At 0 the music stops, and its file is not even loaded.</summary>
        public void SetMusicVolume(float volume) => musicVolume = SoundRules.Loudness(volume);

        /// <summary>Changes the loop. The old one fades out first.</summary>
        public void PlayMusic(MusicId id) => wanted = id;

        /// <param name="loudness">From 0 to 1, for example <see cref="OthersVolume"/> for somebody else's move.</param>
        /// <param name="delay">Seconds to wait before it starts.</param>
        public void Play(SoundId id, float loudness = 1f, float delay = 0f)
        {
            if (!IsUnlocked || sources == null || soundVolume <= 0f || !known.TryGetValue(id, out SoundSet.Entry entry) || entry.Clip == null) return;
            if (!rules.MayPlay(id, Time.unscaledTimeAsDouble + delay, entry.Gap)) return;
            int index = FreeSource();
            AudioSource source = sources[index];
            source.Stop();
            source.clip = entry.Clip;
            gains[index] = entry.Volume * loudness;
            source.volume = gains[index] * soundVolume;
            // Give turn and result cues space without making the music pulse on every move.
            if (id is SoundId.YourTurn or SoundId.Win or SoundId.Lose or SoundId.LastCard)
                accentUntil = Mathf.Max(accentUntil, Time.unscaledTime + Mathf.Min(entry.Clip.length, 0.8f));
            source.pitch = 1f + Random.Range(-entry.PitchSpread, entry.PitchSpread);
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
            Last = id;
        }

        public void Tick(float deltaTime)
        {
            if (music == null || !IsUnlocked) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float step = dt / sounds.MusicFade;
            bool accent = Time.unscaledTime < accentUntil;
            accentLevel = Mathf.MoveTowards(accentLevel, accent ? 0.65f : 1f, dt * (accent ? 6f : 0.9f));
            duck = Mathf.MoveTowards(duck, IsDucked ? sounds.DuckedMusic : 1f, step);
            AudioClip clip = musicVolume > 0f ? sounds.Music(wanted) : null;
            bool isRight = music.clip == clip;
            musicLevel = Mathf.MoveTowards(musicLevel, isRight && clip != null ? 1f : 0f, step);
            if (!isRight && (musicLevel < Silent || !music.isPlaying)) Change(clip);
            if (music.clip != null && !music.isPlaying && music.clip.loadState == AudioDataLoadState.Loaded) music.Play();
            // Pulled to 0 it is silent at once, and the fade only tidies up.
            music.volume = musicLevel * Mathf.Min(duck, accentLevel) * musicVolume;
        }

        // Only the loop that plays is in memory.
        private void Change(AudioClip clip)
        {
            music.Stop();
            if (music.clip != null) music.clip.UnloadAudioData();
            music.clip = clip;
            musicLevel = 0f;
            if (clip != null) clip.LoadAudioData();
        }

        private int FreeSource()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                int index = (next + i) % sources.Length;
                if (sources[index].isPlaying) continue;
                next = (index + 1) % sources.Length;
                return index;
            }
            int oldest = next;
            next = (next + 1) % sources.Length;
            return oldest;
        }

        private AudioSource MakeSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void BoardBoxSoundWatchPage();
#endif
    }
}

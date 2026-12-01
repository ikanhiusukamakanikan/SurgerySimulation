using UnityEngine;
using UnityEngine.Audio;

namespace Surgery
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class SoundManager : MonoBehaviour
    {
        public const int InvalidHandle = -1;
        public static SoundManager Instance { get; private set; }

        [Header("Place on a dedicated root GameObject")]
        [SerializeField] bool persistAcrossScenes = true;
        [SerializeField, Range(1, 64)] int poolSize = 16;
        [SerializeField, Min(0f)] float bgmFadeSeconds = 0.5f;
        [SerializeField] SoundSO startingBgm = null;

        [Header("Use the existing DCL Audio mixer groups")]
        [SerializeField] AudioMixerGroup bgmGroup = null;
        [SerializeField] AudioMixerGroup sfxGroup = null;
        [Tooltip("Falls back to SFX when not assigned.")]
        [SerializeField] AudioMixerGroup ambienceGroup = null;
        [Tooltip("Falls back to SFX when not assigned.")]
        [SerializeField] AudioMixerGroup voiceGroup = null;

        sealed class Voice
        {
            public AudioSource source;
            public SoundSO sound;
            public Transform target;
            public bool followsTarget;
            public int handle = InvalidHandle;
            public float gain = 1f, targetGain = 1f, fadeDuration;
            public float baseVolume = 1f;
            public SoundVariation variation;
        }

        Voice[] voices;
        Voice[] music;
        Voice currentMusic;
        int nextHandle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() { Instance = null; }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (persistAcrossScenes)
            {
                if (!transform.parent) DontDestroyOnLoad(gameObject);
                else Debug.LogWarning("SoundManager must be on a root GameObject to persist across scenes.", this);
            }

            music = new[] { CreateVoice("BGM A"), CreateVoice("BGM B") };
            voices = new Voice[Mathf.Clamp(poolSize, 1, 64)];
            for (int i = 0; i < voices.Length; i++) voices[i] = CreateVoice("Sound " + i);
        }

        void Start()
        {
            if (Instance == this && startingBgm) PlayBgm(startingBgm);
        }

        Voice CreateVoice(string objectName)
        {
            var host = new GameObject(objectName);
            host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return new Voice { source = source };
        }

        void Update()
        {
            if (Instance != this) return;
            foreach (var voice in music) Tick(voice);
            foreach (var voice in voices) Tick(voice);
        }

        void Tick(Voice voice)
        {
            if (voice.handle == InvalidHandle) return;
            if (!voice.sound || (voice.followsTarget && !voice.target)) { Release(voice); return; }
            if (voice.followsTarget) voice.source.transform.position = voice.target.position;

            // A listener pause must not recycle sources or complete music fades.
            if (AudioListener.pause && !voice.source.ignoreListenerPause) return;
            if (!voice.source.isPlaying) { Release(voice); return; }
            voice.gain = voice.fadeDuration <= 0f ? voice.targetGain
                : Mathf.MoveTowards(voice.gain, voice.targetGain, Time.unscaledDeltaTime / voice.fadeDuration);
            float level = voice.variation != null ? Mathf.Clamp01(voice.variation.baseVolume) : voice.baseVolume;
            voice.source.volume = Mathf.Clamp01(voice.sound.volume * level) * voice.gain;
            if (voice.targetGain == 0f && voice.gain <= 0f) Release(voice);
        }

        /// <summary>Inspector/UnityEvent entry point. Uses the category on the sound asset.</summary>
        public void PlaySound(SoundSO sound) { Play(sound); }

        /// <summary>Returns a playback handle, or -1 for missing clips/full pool/disabled manager.</summary>
        public int Play(SoundSO sound) { return PlayAt(sound, transform.position); }

        public int PlayAt(SoundSO sound, Vector3 worldPosition)
        {
            if (sound && sound.category == SoundCategory.Bgm) return PlayBgm(sound);
            return PlayEffect(sound, worldPosition, null);
        }

        /// <summary>Follow a moving tool; automatically stop when its Transform is destroyed.</summary>
        public int PlayAttached(SoundSO sound, Transform target)
        {
            if (!target) return InvalidHandle;
            if (sound && sound.category == SoundCategory.Bgm) return PlayBgm(sound);
            return PlayEffect(sound, target.position, target);
        }

        int PlayEffect(SoundSO sound, Vector3 position, Transform target)
        {
            if (!CanPlay(sound, out var clip, out float baseVolume, out var variation)) return InvalidHandle;
            foreach (var voice in voices)
            {
                // Finished sounds may be reused immediately, before the next Update.
                if (voice.handle != InvalidHandle && !(AudioListener.pause && !voice.source.ignoreListenerPause)
                    && !voice.source.isPlaying) Release(voice);
                if (voice.handle != InvalidHandle) continue;
                Configure(voice, sound, clip, baseVolume, variation, position);
                voice.target = target;
                voice.followsTarget = target != null;
                voice.source.Play();
                return voice.handle;
            }
            // Never steal an active loop or allocate extra AudioSources when saturated.
            return InvalidHandle;
        }

        public int PlayBgm(SoundSO sound) { return PlayBgm(sound, bgmFadeSeconds); }

        public int PlayBgm(SoundSO sound, float fadeSeconds)
        {
            if (!CanPlay(sound, out var clip, out float baseVolume, out var variation)) return InvalidHandle;
            if (sound.category != SoundCategory.Bgm)
            {
                Debug.LogWarning("PlayBgm requires a SoundSO with category Bgm.", sound);
                return InvalidHandle;
            }
            if (currentMusic != null && currentMusic.sound == sound && currentMusic.targetGain > 0f
                && (currentMusic.source.isPlaying || (AudioListener.pause && !currentMusic.source.ignoreListenerPause)))
                return currentMusic.handle;

            float duration = Mathf.Max(0f, fadeSeconds);
            var incoming = currentMusic == music[0] ? music[1] : music[0];
            Release(incoming);
            foreach (var voice in music)
                if (voice != incoming && voice.handle != InvalidHandle) FadeOut(voice, duration);
            Configure(incoming, sound, clip, baseVolume, variation, transform.position);
            incoming.source.spatialBlend = 0f;
            incoming.gain = duration > 0f ? 0f : 1f;
            incoming.fadeDuration = duration;
            incoming.source.volume = Mathf.Clamp01(sound.volume * incoming.baseVolume) * incoming.gain;
            currentMusic = incoming;
            incoming.source.Play();
            return incoming.handle;
        }

        bool CanPlay(SoundSO sound, out AudioClip clip, out float baseVolume, out SoundVariation variation)
        {
            clip = null;
            baseVolume = 1f;
            variation = null;
            if (Instance != this || !isActiveAndEnabled || voices == null || !sound) return false;
            if (sound.TryGetVariation(out clip, out baseVolume, out variation)) return true;
            Debug.LogWarning("SoundSO has no AudioClip: " + sound.name, sound);
            return false;
        }

        void Configure(Voice voice, SoundSO sound, AudioClip clip, float baseVolume, SoundVariation variation, Vector3 position)
        {
            voice.sound = sound;
            voice.baseVolume = baseVolume;
            voice.variation = variation;
            voice.handle = nextHandle++;
            voice.gain = voice.targetGain = 1f;
            voice.fadeDuration = 0f;
            var source = voice.source;
            source.transform.position = position;
            source.clip = clip;
            source.outputAudioMixerGroup = GroupFor(sound.category);
            source.volume = Mathf.Clamp01(sound.volume * baseVolume);
            source.pitch = sound.RandomPitch();
            source.loop = sound.loop;
            source.priority = sound.priority;
            source.ignoreListenerPause = sound.ignoreListenerPause;
            source.spatialBlend = sound.spatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Max(0.01f, sound.minDistance);
            source.maxDistance = Mathf.Max(source.minDistance, sound.maxDistance);
            source.dopplerLevel = 0f;
        }

        AudioMixerGroup GroupFor(SoundCategory category)
        {
            switch (category)
            {
                case SoundCategory.Bgm: return bgmGroup;
                case SoundCategory.Ambience: return ambienceGroup ? ambienceGroup : sfxGroup;
                case SoundCategory.Voice: return voiceGroup ? voiceGroup : sfxGroup;
                default: return sfxGroup;
            }
        }

        public bool IsActive(int handle)
        {
            if (handle == InvalidHandle || voices == null) return false;
            foreach (var voice in music) if (voice.handle == handle) return true;
            foreach (var voice in voices) if (voice.handle == handle) return true;
            return false;
        }

        public void Stop(int handle)
        {
            if (handle == InvalidHandle || voices == null) return;
            foreach (var voice in music) if (voice.handle == handle) Release(voice);
            foreach (var voice in voices) if (voice.handle == handle) Release(voice);
        }

        /// <summary>Stop every instance of this asset, including loops and fading music.</summary>
        public void StopSound(SoundSO sound)
        {
            if (!sound || voices == null) return;
            foreach (var voice in music) if (voice.sound == sound) Release(voice);
            foreach (var voice in voices) if (voice.sound == sound) Release(voice);
        }

        public void StopBgm() { StopBgm(bgmFadeSeconds); }

        public void StopBgm(float fadeSeconds)
        {
            if (music == null) return;
            foreach (var voice in music)
                if (voice.handle != InvalidHandle) FadeOut(voice, Mathf.Max(0f, fadeSeconds));
            currentMusic = null;
        }

        static void FadeOut(Voice voice, float duration)
        {
            if (duration <= 0f) { Release(voice); return; }
            voice.targetGain = 0f;
            voice.fadeDuration = duration;
        }

        static void Release(Voice voice)
        {
            voice.source.Stop();
            voice.source.clip = null;
            voice.sound = null;
            voice.variation = null;
            voice.target = null;
            voice.followsTarget = false;
            voice.handle = InvalidHandle;
        }

        public void StopAll()
        {
            if (voices == null) return;
            foreach (var voice in music) Release(voice);
            foreach (var voice in voices) Release(voice);
            currentMusic = null;
        }

        void OnDisable() { StopAll(); }
        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}

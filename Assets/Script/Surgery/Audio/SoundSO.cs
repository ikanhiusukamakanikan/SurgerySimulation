using System;
using UnityEngine;

namespace Surgery
{
    public enum SoundCategory { Bgm, Sfx, Ambience, Voice }

    [Serializable]
    public sealed class SoundVariation
    {
        public AudioClip clip;
        [Tooltip("Base volume for this individual recording, multiplied by the sound's overall Volume.")]
        [Range(0f, 1f)] public float baseVolume = 1f;
    }

    [CreateAssetMenu(fileName = "New Sound", menuName = "Surgery/Audio/Sound")]
    public sealed class SoundSO : ScriptableObject
    {
        public SoundCategory category = SoundCategory.Sfx;
        [Tooltip("One valid variation is selected randomly each time this sound is played.")]
        public SoundVariation[] variations = new SoundVariation[0];
        // Preserve assets/scripts authored before per-recording volume was introduced.
        [HideInInspector] public AudioClip[] clips = new AudioClip[0];
        [Tooltip("Overall level for this sound. Final level = Volume x selected variation's Base Volume.")]
        [Range(0f, 1f)] public float volume = 1f;
        public bool loop;
        [Tooltip("Random pitch per SFX playback. BGM, ambience and voice keep their original pitch.")]
        public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
        [Range(0, 256)] public int priority = 128;
        [Tooltip("Enable for menu sounds that should play while AudioListener.pause is true.")]
        public bool ignoreListenerPause;

        [Header("Spatial audio (BGM always plays in 2D)")]
        [Range(0f, 1f)] public float spatialBlend;
        [Min(0.01f)] public float minDistance = 0.25f;
        [Min(0.01f)] public float maxDistance = 8f;

        public bool TryGetClip(out AudioClip clip)
        {
            return TryGetVariation(out clip, out _);
        }

        public bool TryGetVariation(out AudioClip clip, out float baseVolume)
        {
            return TryGetVariation(out clip, out baseVolume, out _);
        }

        public bool TryGetVariation(out AudioClip clip, out float baseVolume, out SoundVariation selectedVariation)
        {
            clip = null;
            baseVolume = 1f;
            selectedVariation = null;
            if (variations != null && variations.Length > 0)
            {
                int valid = 0;
                foreach (var variation in variations)
                    if (variation != null && variation.clip) valid++;
                if (valid == 0) return false;
                int index = UnityEngine.Random.Range(0, valid);
                foreach (var variation in variations)
                {
                    if (variation == null || !variation.clip) continue;
                    if (index-- != 0) continue;
                    clip = variation.clip;
                    selectedVariation = variation;
                    baseVolume = Mathf.Clamp01(variation.baseVolume);
                    return true;
                }
                return false;
            }
            if (clips == null || clips.Length == 0) return false;

            // Select uniformly from valid entries without allocating a temporary array.
            int count = 0;
            foreach (var candidate in clips) if (candidate) count++;
            if (count == 0) return false;
            int selected = UnityEngine.Random.Range(0, count);
            foreach (var candidate in clips)
            {
                if (!candidate) continue;
                if (selected-- == 0) { clip = candidate; return true; }
            }
            return false;
        }

        public float RandomPitch()
        {
            if (category != SoundCategory.Sfx) return 1f;
            float minimum = Mathf.Clamp(Mathf.Min(pitchRange.x, pitchRange.y), 0.01f, 3f);
            float maximum = Mathf.Clamp(Mathf.Max(pitchRange.x, pitchRange.y), minimum, 3f);
            return UnityEngine.Random.Range(minimum, maximum);
        }

        void OnValidate()
        {
            volume = Mathf.Clamp01(volume);
            pitchRange.x = Mathf.Clamp(pitchRange.x, 0.01f, 3f);
            pitchRange.y = Mathf.Clamp(pitchRange.y, pitchRange.x, 3f);
            minDistance = Mathf.Max(0.01f, minDistance);
            maxDistance = Mathf.Max(minDistance, maxDistance);
            if (variations != null)
                foreach (var variation in variations)
                    if (variation != null) variation.baseVolume = Mathf.Clamp01(variation.baseVolume);
        }
    }
}

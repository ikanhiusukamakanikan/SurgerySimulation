using UnityEngine;

namespace Surgery
{
    [CreateAssetMenu(fileName = "Default Sound Library", menuName = "Surgery/Audio/DCL Sound Library")]
    public sealed class DclSoundLibrary : ScriptableObject
    {
        public GameObject managerPrefab;
        public SoundSO mainMenuBgm, operatingRoom, monitor;
        public SoundSO uiHover, uiClick, uiConfirm, uiBack;
        public SoundSO quizCorrect, quizIncorrect, phaseComplete, procedureComplete, warning, simulationStopped;
        public SoundSO toolGrab, toolTray, incision, suctionAir, suctionFluid, packing, clamp, clotHandling;
    }

    // The saved library references only the recordings retained after the user's review.
    public static class DclAudio
    {
        static DclSoundLibrary library;
        public static DclSoundLibrary Library
        {
            get
            {
                if (!library) library = Resources.Load<DclSoundLibrary>("Dcl/Audio/Default Sound Library");
                return library;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { library = null; }

        public static SoundManager EnsureManager()
        {
            if (SoundManager.Instance) return SoundManager.Instance;
            if (!Application.isPlaying || !Library || !Library.managerPrefab) return null;
            Object.Instantiate(Library.managerPrefab);
            return SoundManager.Instance;
        }

        public static int Play(SoundSO sound)
        {
            var manager = sound ? EnsureManager() : null;
            return manager ? manager.Play(sound) : SoundManager.InvalidHandle;
        }

        public static int PlayAt(SoundSO sound, Vector3 position)
        {
            var manager = sound ? EnsureManager() : null;
            return manager ? manager.PlayAt(sound, position) : SoundManager.InvalidHandle;
        }

        public static int PlayAttached(SoundSO sound, Transform target)
        {
            var manager = sound ? EnsureManager() : null;
            return manager ? manager.PlayAttached(sound, target) : SoundManager.InvalidHandle;
        }

        public static void Stop(int handle)
        {
            if (SoundManager.Instance) SoundManager.Instance.Stop(handle);
        }
    }
}

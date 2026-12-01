using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Surgery.Editor
{
    public static class DclAudioChecks
    {
        [MenuItem("Tools/Surgery/Check Selected Audio Assets")]
        public static void Run()
        {
            var library = Resources.Load<DclSoundLibrary>("Dcl/Audio/Default Sound Library");
            Check(library && library.managerPrefab && library.managerPrefab.GetComponent<SoundManager>(), "saved sound library and manager prefab");
            var fields = typeof(DclSoundLibrary).GetFields();
            var clips = new HashSet<AudioClip>();
            int sounds = 0;
            foreach (var field in fields)
            {
                if (field.FieldType != typeof(SoundSO)) continue;
                var sound = (SoundSO)field.GetValue(library);
                Check(sound, "sound assigned: " + field.Name);
                sounds++;
                Check(sound.variations != null && sound.variations.Length > 0, "variations assigned: " + sound.name);
                foreach (var variation in sound.variations)
                {
                    Check(variation != null && variation.clip, "retained recording exists: " + sound.name);
                    string path = AssetDatabase.GetAssetPath(variation.clip);
                    Check(path.StartsWith("Assets/Assets/Audio/", StringComparison.Ordinal) && File.Exists(path), "recording remains on disk: " + path);
                    Check(variation.baseVolume >= 0f && variation.baseVolume <= 1f, "individual volume in range: " + path);
                    clips.Add(variation.clip);
                }
                if (sound.category == SoundCategory.Sfx)
                    Check(sound.pitchRange == new Vector2(0.95f, 1.05f), "SFX pitch range: " + sound.name);
                else Check(sound.RandomPitch() == 1f, "original BGM/ambience pitch: " + sound.name);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Dcl/Prefabs/DCL UI.prefab");
            var settings = prefab ? prefab.GetComponent<DclUiAudio>() : null;
            Check(settings && settings.library == library && settings.bgmSound == library.mainMenuBgm
                && settings.clickSound == library.uiClick, "authored UI references the selected sound assets");
            string result = "PASS: " + sounds + " sound assets, " + clips.Count
                + " retained recordings, per-recording volume, SFX pitch 0.95-1.05, and saved UI/library references.";
            Directory.CreateDirectory("Docs/Validation/Audio");
            File.WriteAllText("Docs/Validation/Audio/SelectedAudio-results.txt", result);
            Debug.Log(result);
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Audio check failed: " + message);
        }
    }
}

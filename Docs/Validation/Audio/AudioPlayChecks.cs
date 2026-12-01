using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Surgery;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Copied into an isolated Unity validation project; not included in the game build.
public sealed class AudioPlayChecks : MonoBehaviour
{
    readonly List<string> results = new List<string>();
    readonly List<SoundSO> sounds = new List<SoundSO>();
    SoundManager manager;
    AudioClip clip;

    IEnumerator Start()
    {
        var checks = Run();
        while (true)
        {
            object next;
            try { if (!checks.MoveNext()) break; next = checks.Current; }
            catch (Exception exception) { Finish(exception); yield break; }
            yield return next;
        }
        Finish(null);
    }

    IEnumerator Run()
    {
        new GameObject("Listener", typeof(AudioListener));
        manager = new GameObject("Sound Manager").AddComponent<SoundManager>();
        clip = AudioClip.Create("Validation tone", 48000, 1, 24000, false);
        var samples = new float[48000];
        for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Sin(i * 0.04f) * 0.01f;
        clip.SetData(samples, 0);
        var alternate = AudioClip.Create("Alternate validation tone", 48000, 1, 24000, false);
        alternate.SetData(samples, 0);
        var varied = MakeSound(SoundCategory.Sfx, true);
        varied.variations = new[]
        {
            null, new SoundVariation { clip = clip, baseVolume = 0.25f },
            new SoundVariation(), new SoundVariation { clip = alternate, baseVolume = 0.8f }
        };
        bool heardFirst = false, heardSecond = false;
        float minimumPitch = 2f, maximumPitch = 0f;
        for (int i = 0; i < 256; i++)
        {
            Check(varied.TryGetVariation(out var selected, out float level), "valid variation selected");
            if (selected == clip) { heardFirst = true; Check(level == 0.25f, "first recording keeps its base volume"); }
            else { heardSecond = true; Check(selected == alternate && level == 0.8f, "second recording keeps its base volume"); }
            float pitch = varied.RandomPitch();
            Check(pitch >= 0.95f && pitch <= 1.05f, "SFX pitch stays within requested range");
            minimumPitch = Mathf.Min(minimumPitch, pitch); maximumPitch = Mathf.Max(maximumPitch, pitch);
        }
        Check(heardFirst && heardSecond, "multiple retained recordings are selected across repeated playback");
        Check(maximumPitch - minimumPitch > 0.06f, "SFX pitch changes between plays");
        varied.variations = new[] { new SoundVariation { clip = clip, baseVolume = 0.25f } };
        varied.volume = 0.4f;
        int volumeHandle = manager.Play(varied);
        AudioSource volumeSource = null;
        foreach (var source in manager.GetComponentsInChildren<AudioSource>()) if (source.clip == clip) volumeSource = source;
        Check(volumeSource && Mathf.Abs(volumeSource.volume - 0.1f) < 0.0001f, "overall and per-recording volume are multiplied");
        varied.variations[0].baseVolume = 0.5f;
        yield return null;
        Check(Mathf.Abs(volumeSource.volume - 0.2f) < 0.0001f, "per-recording volume edits affect an active loop");
        manager.Stop(volumeHandle);
        varied.variations = new[] { new SoundVariation() };
        Check(!varied.TryGetClip(out _), "empty modern variations do not fall back to obsolete recordings");
        foreach (var category in new[] { SoundCategory.Bgm, SoundCategory.Ambience, SoundCategory.Voice })
        {
            varied.category = category;
            Check(varied.RandomPitch() == 1f, "non-SFX retains original pitch: " + category);
        }
        var sfx = MakeSound(SoundCategory.Sfx, false);
        Check(sfx.TryGetClip(out var picked) && picked == clip, "null clip entries are skipped");
        sfx.pitchRange = new Vector2(-1f, 0f);
        Check(sfx.RandomPitch() > 0f, "runtime pitch remains positive");
        sfx.pitchRange = Vector2.one;
        Check(manager.Play(null) == SoundManager.InvalidHandle, "null sound is rejected");
        var empty = ScriptableObject.CreateInstance<SoundSO>(); sounds.Add(empty);
        Check(manager.Play(empty) == SoundManager.InvalidHandle, "missing clip is rejected safely");

        int first = manager.Play(sfx), second = manager.Play(sfx);
        Check(first >= 0 && second >= 0 && first != second, "same asset supports overlapping playback");
        manager.Stop(first);
        Check(!manager.IsActive(first) && manager.IsActive(second), "handle stops only one instance");
        int replacement = manager.Play(sfx);
        manager.Stop(first);
        Check(manager.IsActive(replacement), "stale handle cannot stop a reused source");
        manager.StopSound(sfx);
        Check(!manager.IsActive(second) && !manager.IsActive(replacement), "StopSound stops all asset instances");

        var loop = MakeSound(SoundCategory.Sfx, true);
        var target = new GameObject("Moving suction");
        int following = manager.PlayAttached(loop, target.transform);
        target.transform.position = new Vector3(1f, 2f, 3f);
        yield return null;
        bool found = false;
        foreach (var source in manager.GetComponentsInChildren<AudioSource>())
            if (source.clip == clip && source.isPlaying && Vector3.Distance(source.transform.position, target.transform.position) < 0.001f) found = true;
        Check(found, "attached sound follows its tool");
        Destroy(target);
        yield return null; yield return null;
        Check(!manager.IsActive(following), "destroyed target releases attached loop");

        AudioListener.pause = true;
        int paused = manager.Play(loop);
        yield return null;
        Check(manager.IsActive(paused), "listener pause retains a loop started while paused");
        AudioListener.pause = false;
        manager.StopAll();

        int last = -1;
        for (int i = 0; i < 16; i++) { last = manager.Play(loop); Check(last >= 0, "pool accepts voice " + i); }
        Check(manager.Play(loop) == SoundManager.InvalidHandle, "full pool rejects extra sounds without stealing loops");
        Check(manager.GetComponentsInChildren<AudioSource>().Length == 18, "source count stays bounded");
        manager.Stop(last);
        Check(manager.Play(loop) >= 0, "stopped loop frees pool capacity");
        manager.StopAll();

        var musicA = MakeSound(SoundCategory.Bgm, true);
        var musicB = MakeSound(SoundCategory.Bgm, true);
        int a = manager.PlayBgm(musicA, 0f);
        Check(manager.PlayBgm(musicA, 0f) == a, "repeated current BGM does not restart");
        int b = manager.PlayBgm(musicB, 0.1f);
        Check(manager.IsActive(a) && manager.IsActive(b), "BGM tracks overlap during crossfade");
        yield return new WaitForSecondsRealtime(0.25f);
        Check(!manager.IsActive(a) && manager.IsActive(b), "crossfade releases outgoing BGM");
        float oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        manager.StopBgm(0.1f);
        yield return new WaitForSecondsRealtime(0.25f);
        Time.timeScale = oldTimeScale;
        Check(!manager.IsActive(b), "BGM fade completes at timeScale zero");

        manager.Play(loop);
        var duplicate = new GameObject("Duplicate manager").AddComponent<SoundManager>();
        yield return null;
        Check(!duplicate && SoundManager.Instance == manager, "duplicate manager preserves singleton");
        manager.enabled = false;
        foreach (var source in manager.GetComponentsInChildren<AudioSource>()) Check(!source.clip, "disable releases source clips");
        Check(manager.Play(loop) == SoundManager.InvalidHandle, "disabled manager rejects playback");
        manager.enabled = true;
        Check(manager.Play(loop) >= 0, "manager can resume after being enabled");
        manager.StopAll();
    }

    SoundSO MakeSound(SoundCategory category, bool loop)
    {
        var sound = ScriptableObject.CreateInstance<SoundSO>();
        sound.name = category + " fixture";
        sound.category = category;
        sound.clips = new[] { null, clip, null };
        sound.loop = loop;
        sounds.Add(sound);
        return sound;
    }

    void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        results.Add("PASS: " + message);
    }

    void Finish(Exception failure)
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;
        if (manager) manager.StopAll();
        if (failure != null) results.Add("FAIL: " + failure);
        string output = Environment.GetEnvironmentVariable("SURGERY_AUDIO_CHECK_OUTPUT");
        if (!string.IsNullOrEmpty(output)) File.WriteAllLines(output, results);
        if (failure != null) Debug.LogException(failure);
        else Debug.Log("SURGERY AUDIO CHECKS PASSED: " + results.Count);
#if UNITY_EDITOR
        EditorApplication.Exit(failure == null ? 0 : 1);
#endif
    }
}

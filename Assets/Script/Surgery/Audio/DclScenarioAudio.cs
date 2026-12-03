using System;
using UnityEngine;

namespace Surgery
{
    [DisallowMultipleComponent]
    public sealed class DclScenarioAudio : MonoBehaviour
    {
        DclScenarioController owner;
        DclSoundLibrary library;
        DclSessionRecorder recorder;
        DclPhase phase;
        int ambienceHandle = SoundManager.InvalidHandle, monitorHandle = SoundManager.InvalidHandle;
        int incisionHandle = SoundManager.InvalidHandle;
        float lastCut = -100f, nextWarning;
        bool scalpelHeld, clampHeld, occlusionWarning;
        bool Active => owner && owner.isActiveAndEnabled && owner.Ready && !owner.Paused && !owner.Stopped
            && owner.Phase != DclPhase.Briefing && owner.Phase != DclPhase.Debrief;

        public void Bind(DclScenarioController scenario)
        {
            Unsubscribe();
            StopLoops();
            owner = scenario;
            library = DclAudio.Library;
            phase = owner.Phase;
            scalpelHeld = owner.scalpel && owner.scalpel.IsHeld;
            clampHeld = owner.Trauma != null && owner.Trauma.Tool.Clamp.IsHeld;
            Subscribe();
        }

        void Subscribe()
        {
            if (recorder != null || !owner || owner.Recorder == null) return;
            recorder = owner.Recorder;
            recorder.EventLogged += OnEvent;
        }

        void Unsubscribe()
        {
            if (recorder != null) recorder.EventLogged -= OnEvent;
            recorder = null;
        }

        void LateUpdate()
        {
            if (!owner || !owner.Ready || !library) return;
            if (phase != owner.Phase)
            {
                if (!owner.Stopped)
                {
                    if (owner.Phase == DclPhase.Debrief && owner.Recorder.Report.complete)
                        DclAudio.Play(library.procedureComplete);
                    else if (phase == DclPhase.Incision || owner.mode == DclMode.Training && (phase == DclPhase.Evacuation || phase == DclPhase.Packing))
                        DclAudio.Play(library.phaseComplete);
                }
                phase = owner.Phase;
            }

            if (!Active) { StopLoops(); SyncHeld(); return; }
            KeepLoop(library.operatingRoom, ref ambienceHandle);
            KeepLoop(library.monitor, ref monitorHandle);
            if (Time.unscaledTime - lastCut > 0.2f || owner.Phase != DclPhase.Incision)
            { DclAudio.Stop(incisionHandle); incisionHandle = SoundManager.InvalidHandle; }

            if (owner.scalpel)
            {
                bool held = owner.scalpel.IsHeld;
                if (held && !scalpelHeld) DclAudio.PlayAt(library.toolGrab, owner.scalpel.transform.position);
                scalpelHeld = held;
            }
            if (owner.Trauma != null)
            {
                var clamp = owner.Trauma.Tool.Clamp;
                if (clamp.IsHeld && !clampHeld) DclAudio.PlayAt(library.toolGrab, clamp.transform.position);
                clampHeld = clamp.IsHeld;
            }
            bool warning = owner.Penalties != null && owner.Penalties.OcclusionWarning;
            if (warning && !occlusionWarning) Warn();
            occlusionWarning = warning;
        }

        void KeepLoop(SoundSO sound, ref int handle)
        {
            if (!sound) return;
            var manager = DclAudio.EnsureManager();
            if (manager && !manager.IsActive(handle)) handle = manager.Play(sound);
        }

        void SyncHeld()
        {
            scalpelHeld = owner.scalpel && owner.scalpel.IsHeld;
            clampHeld = owner.Trauma != null && owner.Trauma.Tool.Clamp.IsHeld;
        }

        void OnEvent(DclSessionEvent entry)
        {
            if (!library || !owner) return;
            if (entry.action == "attempt_started")
            { StopLoops(); phase = owner.Phase; nextWarning = 0f; occlusionWarning = false; return; }
            if (entry.action == "simulation_stopped")
            { StopLoops(); DclAudio.Play(library.simulationStopped); return; }
            if (!Active) return;
            if (entry.action == "penalty_recorded") { Warn(); return; }
            if (entry.action == "committed_skin_cut")
            {
                lastCut = Time.unscaledTime;
                var manager = DclAudio.EnsureManager();
                if (manager && !manager.IsActive(incisionHandle))
                    incisionHandle = manager.PlayAttached(library.incision, owner.scalpel.transform);
                return;
            }
            if (entry.action.StartsWith("pad_grab_", StringComparison.Ordinal)
                || entry.action.StartsWith("pad_release_", StringComparison.Ordinal))
            {
                if (owner.Trauma != null && int.TryParse(entry.target, out int id)
                    && id >= 0 && id < owner.Trauma.Packing.Pads.Length)
                    DclAudio.PlayAt(library.packing, owner.Trauma.Packing.Pads[id].transform.position);
                return;
            }
            if (entry.action == "clot_disposed" && int.TryParse(entry.target, out int clot)
                && clot >= 0 && clot < owner.Tools.Clots.Length)
            { DclAudio.PlayAt(library.clotHandling, owner.Tools.Clots[clot].transform.position); return; }
            if (entry.action == "clamp_closed" || entry.action == "clamp_loaded_open" || entry.action == "clamp_recaptured_open")
            {
                if (owner.Trauma != null) DclAudio.PlayAt(library.clamp, owner.Trauma.Tool.Clamp.transform.position);
                return;
            }
            if (entry.action == "clamp_returned")
            {
                if (owner.Trauma != null) DclAudio.PlayAt(library.toolTray, owner.Trauma.Tool.Clamp.transform.position);
                return;
            }
            if (entry.action.StartsWith("applier_grab_", StringComparison.Ordinal))
            {
                if (owner.Trauma != null) DclAudio.PlayAt(library.toolGrab, owner.Trauma.Tool.Applier.transform.position);
                return;
            }
            bool grabbed = entry.action.StartsWith("grab_", StringComparison.Ordinal);
            bool released = entry.action.StartsWith("release_", StringComparison.Ordinal);
            if (!grabbed && !released) return;
            foreach (var item in owner.Tools.Items)
            {
                if (!item || item.name != entry.target) continue;
                if (grabbed) DclAudio.PlayAt(item.isClot ? library.clotHandling : library.toolGrab, item.transform.position);
                else if (!item.isClot && Vector3.Distance(item.transform.position, item.Home.position) < 0.2f)
                    DclAudio.PlayAt(library.toolTray, item.transform.position);
                return;
            }
        }

        void Warn()
        {
            if (Time.unscaledTime < nextWarning) return;
            DclAudio.Play(library.warning);
            nextWarning = Time.unscaledTime + 0.75f;
        }

        void StopLoops()
        {
            DclAudio.Stop(ambienceHandle); DclAudio.Stop(monitorHandle); DclAudio.Stop(incisionHandle);
            ambienceHandle = monitorHandle = incisionHandle = SoundManager.InvalidHandle;
        }

        void OnEnable() { Subscribe(); }
        void OnDisable() { Unsubscribe(); StopLoops(); }
        void OnDestroy() { Unsubscribe(); }
    }
}

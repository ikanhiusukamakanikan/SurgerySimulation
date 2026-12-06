#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;

namespace Surgery
{
    public static class DclPatientMonitorPlayChecks
    {
        public static IEnumerator Run(DclScenarioController scenario, DclProcedureUi ui, Action<bool, string> check)
        {
            const string output = "Docs/Validation/PatientMonitor/";
            Directory.CreateDirectory(output);
            var monitor = ui.screens[(int)DclUiScreen.Clinical].GetComponentInChildren<DclPatientMonitor>();
            check(monitor && monitor.isActiveAndEnabled, "patient monitor is visible during Assessment");
            var patient = scenario.Recorder.Report.patient;
            monitor.Refresh();
            check(monitor.heartRate.text == patient.heartRate.ToString(), "monitor HR matches the current patient briefing");
            check(monitor.saturation.text == patient.spo2.ToString(), "monitor SpO2 matches the current patient briefing");
            check(monitor.bloodPressure.text == patient.systolic + "/" + patient.diastolic, "monitor NIBP matches the current patient briefing");
            float before = monitor.ElapsedSeconds;
            float deadline = Time.realtimeSinceStartup + 5;
            while (monitor.ElapsedSeconds <= before && Time.realtimeSinceStartup < deadline) yield return null;
            check(monitor.ElapsedSeconds > before, "active procedure advances the monitor traces; paused=" + scenario.Paused + ", phase=" + scenario.Phase);
            check(monitor.ecg.rate == patient.heartRate && monitor.pleth.rate == patient.heartRate && monitor.respiratoryWave.rate == patient.respiratoryRate, "waveform rates match numeric readings");
            scenario.HandleAction(6);
            yield return null;
            float paused = monitor.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(.2f);
            monitor.Refresh();
            check(Mathf.Approximately(paused, monitor.ElapsedSeconds), "paused operation freezes monitor traces");
            check(monitor.state.text == "PAUSED", "monitor communicates pause");
            scenario.HandleAction(6);
            yield return null;
            var language = scenario.language;
            foreach (DclLanguage selected in new[] { DclLanguage.English, DclLanguage.Indonesian })
            {
                scenario.language = selected;
                ui.Refresh(); monitor.Refresh();
                check(monitor.title.text == (selected == DclLanguage.English ? "Patient Monitor" : "Monitor Pasien"), "monitor title follows session language");
                Canvas.ForceUpdateCanvases();
                foreach (var label in monitor.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    check(!label.isTextOverflowing, "monitor text fits: " + selected + " / " + label.name + " / " + label.text);
                }
                Capture(output + (selected == DclLanguage.English ? "monitor-en.png" : "monitor-id.png"), monitor);
            }
            scenario.language = language;
            ui.Refresh(); monitor.Refresh();
            File.WriteAllText(output + "play-checks.txt", "PASS: current patient HR/SpO2/NIBP, rate-matched moving ECG/pleth/respiration, pause freeze/state, both languages and all visible text bounds. Assessment path exercised.\n");
        }

        static void Capture(string path, DclPatientMonitor monitor)
        {
            var camera = Camera.main;
            var pose = new Pose(camera.transform.position, camera.transform.rotation);
            float fov = camera.fieldOfView;
            try
            {
                camera.transform.SetPositionAndRotation(monitor.transform.position - monitor.transform.forward * 1.5f, monitor.transform.rotation);
                camera.fieldOfView = 32;
                DclProcedurePlayChecks.Capture(path);
            }
            finally { camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = fov; }
        }
    }
}
#endif

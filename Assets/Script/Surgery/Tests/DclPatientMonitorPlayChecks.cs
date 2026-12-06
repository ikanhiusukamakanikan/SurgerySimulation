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
            check(Mathf.Abs(int.Parse(monitor.heartRate.text) - patient.heartRate) <= 2, "monitor HR stays near the current patient baseline");
            check(Mathf.Abs(int.Parse(monitor.saturation.text) - patient.spo2) <= 1, "monitor SpO2 stays near the current patient baseline");
            var pressure = monitor.bloodPressure.text.Split('/');
            int systolic = int.Parse(pressure[0]), diastolic = int.Parse(pressure[1]);
            check(Mathf.Abs(systolic - patient.systolic) <= 3 && Mathf.Abs(diastolic - patient.diastolic) <= 2
                && monitor.meanPressure.text == "MAP  " + Mathf.RoundToInt((systolic + 2 * diastolic) / 3f) + "  mmHg", "monitor NIBP stays near baseline and MAP matches the displayed pressure");
            float before = monitor.ElapsedSeconds;
            float deadline = Time.realtimeSinceStartup + 5;
            while (monitor.ElapsedSeconds <= before && Time.realtimeSinceStartup < deadline) yield return null;
            check(monitor.ElapsedSeconds > before, "active procedure advances the monitor traces; paused=" + scenario.Paused + ", phase=" + scenario.Phase);
            check(monitor.ecg.rate == patient.heartRate && monitor.pleth.rate == patient.heartRate && monitor.respiratoryWave.rate == patient.respiratoryRate, "illustrative waveform rates retain the patient baseline");
            scenario.HandleAction(6);
            yield return null;
            float paused = monitor.ElapsedSeconds;
            monitor.Refresh();
            string pausedValues = Readings(monitor);
            yield return new WaitForSecondsRealtime(.2f);
            monitor.Refresh();
            check(Mathf.Approximately(paused, monitor.ElapsedSeconds) && Readings(monitor) == pausedValues, "paused operation freezes monitor traces and numeric fluctuations");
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
            File.WriteAllText(output + "play-checks.txt", "PASS: bounded HR/SpO2/NIBP display fluctuations around current patient values, consistent displayed MAP, baseline-rate ECG/pleth/respiration, numeric/trace pause freeze, both languages and all visible text bounds. Assessment path exercised.\n");
        }

        static string Readings(DclPatientMonitor monitor) => monitor.heartRate.text + "|" + monitor.saturation.text + "|" + monitor.respiration.text + "|" + monitor.bloodPressure.text + "|" + monitor.meanPressure.text + "|" + monitor.temperature.text + "|" + monitor.endTidalCo2.text;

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

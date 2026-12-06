using System.Globalization;
using TMPro;
using UnityEngine;

namespace Surgery
{
    /// <summary>Presenter for the saved Patient Monitor prefab. Values are authored scenario data.</summary>
    [DisallowMultipleComponent]
    public sealed class DclPatientMonitor : MonoBehaviour
    {
        public TMP_Text title, patientIdentity, state, context;
        public TMP_Text heartRate, saturation, respiration, bloodPressure, meanPressure, temperature, endTidalCo2;
        public TMP_Text respirationLabel, temperatureLabel;
        public DclMonitorWaveform ecg, pleth, respiratoryWave;
        public Color runningColor = new Color(.44f, .86f, .65f);
        public Color pausedColor = new Color(1, .69f, .37f);
        public float ElapsedSeconds { get; private set; }
        DclProcedureUi owner;
        DclPatient observedPatient;
        float nextRefresh;

        void OnEnable()
        {
            owner = GetComponentInParent<DclProcedureUi>();
            nextRefresh = 0;
            Refresh();
        }

        void LateUpdate()
        {
            var scenario = owner ? owner.Scenario : null;
            if (!scenario || !scenario.Ready) return;
            var patient = scenario.Recorder.Report.patient;
            if (observedPatient != patient)
            {
                observedPatient = patient;
                ElapsedSeconds = 0;
                nextRefresh = 0;
            }
            // Display time follows the running session even when a slow editor frame is excluded from scoring.
            if (owner.Screen == DclUiScreen.Clinical && !scenario.Paused && !scenario.Stopped
                && scenario.Phase != DclPhase.Briefing && scenario.Phase != DclPhase.Debrief)
                ElapsedSeconds += Time.unscaledDeltaTime;
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
                nextRefresh = Time.unscaledTime + .15f;
            }
            if (patient == null) return;
            ecg.SetTime(ElapsedSeconds, patient.heartRate);
            pleth.SetTime(ElapsedSeconds, patient.heartRate);
            if(scenario.Breathing!=null)respiratoryWave.SetRespiration(scenario.Breathing.Cycle.Cycles,patient.respiratoryRate,scenario.Breathing.InspirationFraction);
            else respiratoryWave.SetTime(ElapsedSeconds, patient.respiratoryRate);
        }

        public void Refresh()
        {
            if (!owner) owner = GetComponentInParent<DclProcedureUi>();
            var scenario = owner ? owner.Scenario : null;
            if (!scenario || !scenario.Ready) return;
            var patient = scenario.Recorder.Report.patient;
            bool id = scenario.language == DclLanguage.Indonesian;
            title.text = id ? "Monitor Pasien" : "Patient Monitor";
            respirationLabel.text = id ? "RESPIRASI" : "RESPIRATION";
            temperatureLabel.text = id ? "SUHU" : "TEMPERATURE";
            context.text = id ? "SIMULASI  ·  Nilai skenario / gelombang ilustratif" : "SIMULATION  ·  Scenario values / illustrative waveforms";
            bool stopped = scenario.Stopped || scenario.Phase == DclPhase.Debrief;
            bool paused = scenario.Paused || scenario.Phase == DclPhase.Briefing;
            state.text = stopped ? (id ? "SELESAI" : "ENDED") : paused ? (id ? "DIJEDA" : "PAUSED") : (id ? "MEMANTAU" : "MONITORING");
            state.color = stopped || paused ? pausedColor : runningColor;
            if (patient == null)
            {
                patientIdentity.text = id ? "Pasien belum dipilih" : "No patient selected";
                heartRate.text = saturation.text = respiration.text = bloodPressure.text = meanPressure.text = temperature.text = endTidalCo2.text = "--";
                return;
            }
            patientIdentity.text = patient.name + "  ·  " + patient.age + (id ? " th  ·  Pria" : " yr  ·  Male");
            heartRate.SetText("{0}", patient.heartRate);
            saturation.SetText("{0}", patient.spo2);
            respiration.SetText("{0}", patient.respiratoryRate);
            bloodPressure.text = patient.systolic + "/" + patient.diastolic;
            meanPressure.text = "MAP  " + Mathf.RoundToInt((patient.systolic + 2 * patient.diastolic) / 3f) + "  mmHg";
            temperature.text = patient.temperatureC.ToString("0.0", CultureInfo.InvariantCulture);
            endTidalCo2.SetText("{0}", patient.etco2);
        }
    }
}

using System.Globalization;
using TMPro;
using UnityEngine;

namespace Surgery
{
    /// <summary>Authored patient values with small, bounded presentation fluctuations.</summary>
    [DisallowMultipleComponent]
    public sealed class DclPatientMonitor : MonoBehaviour
    {
        public TMP_Text title, patientIdentity, state, context;
        public TMP_Text heartRate, saturation, respiration, bloodPressure, meanPressure, temperature, endTidalCo2;
        public TMP_Text respirationLabel, temperatureLabel;
        public DclMonitorWaveform ecg, pleth, respiratoryWave;
        public Color runningColor = new Color(.44f, .86f, .65f);
        public Color pausedColor = new Color(1, .69f, .37f);
        [Header("Illustrative numeric fluctuations")]
        public bool fluctuateValues = true;
        [Tooltip("Small display variation around the current patient values; does not alter patient data or scoring.")]
        [Range(0, 1)] public float fluctuationStrength = 1;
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

        void Update()
        {
            var scenario = owner ? owner.Scenario : null;
            if (!scenario || !scenario.Ready) return;
            var patient = scenario.Recorder.Report.patient;
            Observe(patient);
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
            respiratoryWave.SetTime(ElapsedSeconds, patient.respiratoryRate);
        }

        public void Refresh()
        {
            if (!owner) owner = GetComponentInParent<DclProcedureUi>();
            var scenario = owner ? owner.Scenario : null;
            if (!scenario || !scenario.Ready) return;
            var patient = scenario.Recorder.Report.patient;
            Observe(patient);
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
            float pressureDrift = Variation(patient.seed, 4, 25);
            int systolic = Reading(patient.systolic, pressureDrift * 3);
            int diastolic = Reading(patient.diastolic, pressureDrift * 2);
            if (systolic > 0 && diastolic > 0) diastolic = Mathf.Min(diastolic, systolic - 1);
            heartRate.SetText("{0}", Reading(patient.heartRate, Variation(patient.seed, 1, 7) * 2));
            saturation.SetText("{0}", Mathf.Clamp(Reading(patient.spo2, Variation(patient.seed, 2, 19)), 0, 100));
            respiration.SetText("{0}", Reading(patient.respiratoryRate, Variation(patient.seed, 3, 13)));
            bloodPressure.text = systolic + "/" + diastolic;
            meanPressure.text = "MAP  " + Mathf.RoundToInt((systolic + 2 * diastolic) / 3f) + "  mmHg";
            temperature.text = (patient.temperatureC + (patient.temperatureC > 0 ? Variation(patient.seed, 5, 60) * .1f : 0)).ToString("0.0", CultureInfo.InvariantCulture);
            endTidalCo2.SetText("{0}", Reading(patient.etco2, Variation(patient.seed, 6, 11)));
        }

        void Observe(DclPatient patient)
        {
            if (observedPatient == patient) return;
            observedPatient = patient;
            ElapsedSeconds = 0;
            nextRefresh = 0;
        }

        float Variation(int seed, int channel, float period)
        {
            if (!fluctuateValues) return 0;
            // Two smooth frequencies avoid per-refresh random jumps and cumulative drift.
            // Session time also freezes the numeric readings on pause/stop and resets for a new patient.
            float phase = (seed & 1023) * .173f + channel * 2.399963f;
            float angle = ElapsedSeconds * (Mathf.PI * 2 / period);
            float drift = .72f * Mathf.Sin(angle + phase) + .28f * Mathf.Sin(angle * 1.618f + phase * .61f);
            return drift * Mathf.Clamp01(fluctuationStrength) * Mathf.SmoothStep(0, 1, ElapsedSeconds / 2);
        }

        // Preserve zero readings instead of inventing a pulse/breath/pressure from display variation.
        static int Reading(int baseline, float variation) => baseline > 0 ? Mathf.Max(0, baseline + Mathf.RoundToInt(variation)) : baseline;
    }
}

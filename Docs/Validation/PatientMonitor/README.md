# Patient monitor UI

The saved `Assets/UI/Dcl/Prefabs/Patient Monitor.prefab` is nested under **DCL Procedure Panel > Clinical HUD > Patient Monitor** in `DCL UI.prefab`, which is already used by MainScene. It appears beside the procedure panel in Practice and Assessment, and hides with the clinical screen when navigating to menus or results.

The design reuses the existing rounded panel sprites, warm dark palette and Plus Jakarta Sans SDF font. The monitor contains green ECG/HR, cyan pleth/SpO₂, amber respiration/RR, NIBP with calculated MAP, temperature and EtCO₂. Labels, sprites, layout, colors and waveform settings are editable in the prefab Inspector. All monitor graphics ignore raycasts so procedure controls remain accessible.

HR, SpO₂ and NIBP use the current attempt's `DclPatient` as their baseline, matching the patient briefing. Additional authored values live on the same data object: `respiratoryRate` (22/min), `temperatureC` (36.5 °C) and `etco2` (35 mmHg). These are fictional scenario values, with no new physiological response, alarm thresholds or scoring behavior. ECG and pleth repeat at the patient's HR; respiration repeats at the patient's RR. Waveforms are illustrative and do not represent acquired signals.

The traces and numeric display fluctuations move during the procedure and freeze on pause, stop or completion. A new patient resets trace time and numeric variation. Indonesian/English monitor text follows the existing language setting. A small simulation label remains visible beneath the measurements.

Small, smooth numeric fluctuations are enabled by default on `DclPatientMonitor`: HR ±2 bpm, SpO₂ ±1 percentage point (clamped to 0–100), RR ±1/min, systolic/diastolic pressure ±3/±2 mmHg, temperature ±0.1 °C and EtCO₂ ±1 mmHg. Pressure readings share one drift and MAP is calculated from the displayed pressure pair. Temperature changes more slowly than the other values. Independent seeded smooth signals vary around the current baseline without cumulative drift, global random state or changes to the patient/session/scoring data. The `Fluctuate Values` toggle and `Fluctuation Strength` slider on the saved monitor prefab control the effect. Setting strength to zero restores the authored readings; zero pulse/breath readings remain zero. Waveforms retain the authored HR/RR timebase.

The three traces use reusable uGUI meshes, throttled to 30 redraws/second, without per-frame GameObject creation. The UI hierarchy is saved in prefabs and is never built by player code.

Editor commands are under **Tools > Surgery**:

- **Preview Patient Monitor UI** renders the standalone prefab to `monitor-preview.png`.
- **Check Patient Monitor UI** validates saved bindings and input behavior.
- **Install Patient Monitor UI** regenerates the template and replaces its nested instance. This overwrites designer edits to the monitor template; ordinary use does not require running it.
- **Run Authored UI Flow Checks** includes patient monitor behavior and bilingual text checks in the existing UI suite.

Validation on 7 December 2026 with Unity 6000.4.6f1:

- Saved monitor bindings, three traces, reusable nesting and nonblocking input: PASS (`asset-checks.txt`).
- Bounded numeric fluctuations, displayed pressure/MAP consistency, baseline-rate moving traces, numeric/trace pause freeze, bilingual text and text bounds: PASS (`play-checks.txt`).
- Existing authored UI flow suite including the monitor: PASS, 6,323 assertions (`ui-flow-checks.txt`).
- Editor script compilation and `git diff --check`: PASS.

The full UI flow initially stopped at its short operation-timer assertion during a slow editor run; rerunning without code changes passed all 6,323 checks.

The screenshots here are Unity renders. `monitor-preview.png` uses authored preview values; `monitor-en.png` and `monitor-id.png` show small display fluctuations around the current attempt's patient data. No physical Quest headset validation is implied.

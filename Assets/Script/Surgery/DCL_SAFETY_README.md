# DCL safety incidents and terminal warning

The four-phase scene loads `Resources/Dcl/Default Penalties.asset` through its scenario profile. No scene wiring or additional package is required. Hands and controllers share the existing grab, trigger, lever and panel ray/poke paths.

## Player behavior

- Training task scores keep their existing formulas. The prototype safety index is `max(0, 100 - unique incident points)`. Assessment additionally deducts sequence mistakes and recorded placement mistakes from its final task score, clamped to 0?100. The raw safety penalty total and bars may exceed 100.
- Results open Overview with four **Highest Penalty Occurrence** bars on a common scale, sorted by total impact / severity / count / rule ID. **Penalty Analysis** pages every category and its individual incidents. Recommendations and Additional Data are separate tabs. See [authored UI assets](DCL_UI_README.md). Spatial incision evidence remains in the exported report.
- **Check/Complete stage** is an explicit declaration. It checks required packing, control, final clamp release and inventory. Training phase completion retains its automatic gates. Assessment exposes packing, suction and clamp work together after mandatory incision and is submitted explicitly with **Selesaikan Ujian / Finish Assessment** on the Clinical HUD; missing work receives partial or zero task credit and is listed in results. Repeated declaration of an unchanged unresolved condition is charged once; moving an unrelated pad does not create another missing-quadrant error.
- Training displays the incident type immediately; Assessment records the same points and provides a generic safety message until debrief. Hints and ghost toggles are not safety penalties. Occlusion warnings remain visible in both modes.
- **Simulation stopped** is a terminal clinical state. The current phase remains visible, the attempt is incomplete, cutting/aspiration/placement/actuation, blood generation and all scored clocks stop. The warning explains the reason. Menu interaction, releasing instruments, result review and restart remain available. Pause/resume cannot resume a stopped attempt. Restart waits for tool release and clears the previous clinical state after saving its report.

## When a mistake stops the case

Default: an additional committed organ, vessel, full-depth bowel or bile-duct injury stops the attempt because this case only supplies treatment for its authored liver wound. Actual jaw closure on a wrong structure also stops it for instructor assessment. This is a **case capability limit**, not a claim that the patient has died or that every such injury is untreatable in real surgery.

Wrong pad pose, extra pads, insufficient packing, rejected clamp attempts, premature release, prolonged occlusion, wrong clot disposal and off-corridor skin cuts are recoverable in the current mechanics and do not by themselves stop the case. A zero safety index does not automatically stop it.

`DclScenarioController.StopSimulation(reasonKey, incidentId, target)` is the single entry point for future irreversible case conditions. It saves the cause, active time and phase, invalidates pending mesh jobs without undoing the wound, and freezes clinical work. New stopping rules should be tied to an unavailable treatment or an irrecoverable task condition, not simply a low score.

## Default rules

Rubric **prototype-penalties-3** uses 1 point for recoverable interaction mistakes and 2 points for incomplete stage declarations or off-corridor incision strokes. Each distinct incident is charged once; completing the required correction still gates phase progression. The exported rubric version/configuration distinguishes these weights from older attempts.

| ID | Incident | Points |
| --- | --- | ---: |
| P01 | New major-vessel injury | 40 |
| P02 | New full-depth bowel defect | 35 |
| P03 | New solid-organ tear | 25 |
| P04 | Other new vessel injury | 20 |
| P05 | Actual wrong-structure clamp closure | 25 |
| P06 | Pad released inside laceration/exclusion zone | 20 |
| P07 | Unplanned Pringle release with recurrent inflow and no replacement control | 15 |
| P08 | Declaring completion while control is not achieved | 2 |
| P09 | Effective packing lost without replacement beyond reposition grace | 10 |
| P10 | Scenario occlusion timer | 5 per step, up to 20 per episode |
| P11 | Ineffective operative-field pad release | 1 |
| P12 | Additional distinct pad at an already occupied valid quadrant contact | 1 |
| P13 | Missing effective quadrant at explicit packing declaration | 2 per quadrant |
| P14 | Rejected operative clamp application | 1 |
| P15 | Sustained obstructed suction | 1 |
| P16 | Clot released outside disposal | 1 |
| P17 | New committed off-corridor incision stroke | 2 |
| P18 | Final declaration with clamp still closed | 2 |
| P19 | Unreconciled inventory at final declaration | 2 per unresolved audit |
| P20 | New bile-duct injury | 30 |
| P21 | Assessment pad release in patient before evacuation completes | 5 |
| P22 | Assessment clamp closure after evacuation but before packing completes | 15 |
| P23 | Assessment clamp closure before evacuation completes | 25 |

P20 distinguishes bile-duct damage from vascular bleeding; its weight is another editable prototype value. Bowel and duct injuries have a distinct defect marker with limited surface oozing rather than an arterial jet. Contamination and bile transport are not fluid simulations.

P12 concerns an extra pad placed at a valid contact already occupied by effective packing. Arbitrary extra pads with a bad pose use P11. Ordinary clean/removed-tray returns, assistant access, pause, input handover, baseline injury, and planned documented packing are exempt from automatic injury/count penalties.

## Detection and performance

- `DclPenaltyTracker` owns causal incident IDs, one primary rule per incident, duration escalation, resolution and sorted aggregates. P06 and P11 from the same release share an incident ID. Confirmed injury locations merge within 15 mm; subdivisions/retracing are not separate wounds. Corrections do not erase historical penalties.
- `DclPenaltyMonitor` consumes semantic recorder events and active simulation time. Obstruction defaults to a 2-second grace and 0.5-second clear interval. Packing loss has a 3-second reposition allowance and requires lost effective coverage without substitute control. No detector counts `OnTriggerStay` frames.
- The occlusion warning defaults to 90 seconds. Penalties begin at 120 seconds, reaching 5/10/15/20 at 120/150/180/210 seconds. These are **exercise times, not validated safe ischemia limits**, and do not diagnose ischemia, necrosis or death. Brief opening cannot reset the episode. Cumulative tool occlusion is also exported.
- `DclInjurySystem` bounds its candidate receivers (64 default), lazily registers up to two nearby tissue targets per frame, and uses the existing finite geometry worker/budgets. Only committed cuts create injuries. The scored skin stays exclusive during incision; the open cavity permits registered injury targets. Cutting during assistant movement, closed-wall access, pause or terminal stop is excluded.
- Generic vessel material identifies a vessel, not automatically a major vessel. Major risk uses explicit named structures or a `DclInjuryReceiver` override. Vessel material takes precedence over bowel-like branch names.
- Bowel P02 requires a committed cut through the receiver's configured representative wall depth (3 mm prototype default); superficial contact does not qualify. This simplified mesh model is not patient-specific bowel-wall validation.
- Secondary sources add blood to the existing conserved reservoir. A small initial amount and a bounded burst are committed before stopping; later generation freezes with the attempt. Up to 12 pooled markers / 32 particles per source are used by default. No full fluid solver or tissue-force model is introduced.
- A prepared perihepatic laceration exclusion volume lies below the normal compression contact, so correct external compression is not classified as intralaceration packing. Replace/calibrate this volume when final injury anatomy is supplied. Extra zones can be registered through `AddForbiddenZone`.
- Explicit receiver overrides can set `treatmentAvailable` only when the case author supplies suitable treatment. Its simple proximity-to-effective-packing response is a prototype hook, not clinical proof of hemostasis. Keep the default unsupported-injury stop for the current case.

Coverage is exported per rule as active / not available / disabled. The UI calls the safety index **prototype**, lists active detector coverage and uses N/A when no detector is active. It never claims measured traction, clamp force or comprehensive clinical safety. Candidate truncation is recorded in coverage details.


## Assessment flow and final score

Incision must open the abdomen first. Afterward phase labels follow the instrument being used; they do not grant or revoke access to another task. Picking up the applier lifts the liver; releasing it returns the liver, with an applied clamp parented to its anatomical target. Picking up an instrument alone is not a sequence error. Actual pad release in the patient and actual clamp closure trigger the order rules. Air/tray releases and subsequent corrective work are exempt.

Default final-score deductions are 10 for early packing, 20 for clamping after evacuation while packing is incomplete, and 30 for clamping before evacuation. A clamp closure receives its single applicable category, and repeated closures with the same unmet prerequisites do not multiply the sequence deduction. Packing and clamp mistakes are distinct actions. These are editable simulation rubric weights, not validated clinical risk estimates. The penalty profile stores the separate final-score deductions and safety weights.

Assessment scores reflect evacuation progress and clot disposal, effective quadrant coverage, and evidenced clamp application/observation/compression/release/return/residual suction. Untouched tasks receive zero, including their time component. P06/P11/P12/P14 placement incident points also reduce the final assessment task score. Other existing safety rules retain their safety-index role. A submitted attempt can have unfinished tasks; `submitted`, `allStepsComplete`, `missingSteps`, `rawScore`, `orderScoreDeduction`, and `placementScoreDeduction` make that distinction explicit in JSON and the summary CSV. Submitting freezes the procedure without requiring a successful automatic final phase.

New unsupported injuries and actual wrong-structure clamping still stop the procedure. The warning includes the incident category, affected structure and stopping reason. The incident ID and target remain in the session report.

Assistant gloves use a separate runtime material with 50% opacity (editable on the scenario profile). All assistant hand meshes, including retractor hands, are hidden during packing in both modes while organ-access motion remains functional. Training retains its guided sequence.

## Reports and checks

`Application.persistentDataPath/DclSessions` contains the existing task JSON/CSV plus `-penalties.csv` and `-safety.csv`. JSON includes incidents, sorted aggregates, active simulation time, coverage, inventory, penalty configuration and stopping details. Event history is bounded at 20,000 entries; semantic detectors continue running after that cap and `eventsTruncated` is set.

Run **Tools > Surgery > Run DCL Safety and Stop Checks**. Assessment regression is available through `Surgery.Editor.DclAssessmentChecks.RunBatch` (Unity batch mode); it prepares the authored HUD, runs the real four-phase training and safety regressions, then exercises real incision, early pad/clamp procedures, grab-driven liver return, manual submission, weighted deductions and reset. It writes `Library/dcl-assessment-checks.txt` and assessment HUD/results captures.

The safety suite runs the real four-phase MainScene regression and additional incident, timer, pause, injury, terminal-state, chart and export checks. It produces `Library/dcl-penalty-checks.txt` and chart/warning screenshots. Android compilation and headset testing remain separate checks.

## Clinical interpretation

All point weights, timing, depth and pose tolerances are editable prototype choices requiring instructor review. Pringle restricts hepatic inflow; persistent bleeding does not universally prove bad placement. Planned packing is counted and documented rather than automatically labeled an accidentally retained item. The current assessment does not simulate definitive repair or abdominal closure.

- [WTA: Pringle and hepatic inflow](https://www.westerntrauma.org/western-trauma-association-algorithms/operative-management-of-adult-blunt-hepatic-trauma/note-d/)
- [WSES liver-trauma guideline](https://link.springer.com/article/10.1186/s13017-020-00302-7)
- [AORN: count and account for surgical items](https://www.aorn.org/article/5-retained-surgical-items-questions-answered)

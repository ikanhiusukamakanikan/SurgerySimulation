# Plan for midline incision and hemoperitoneum evacuation

Status: phases 1 and 2 are implemented in MainScene, including temporary instruments/assistant art, bilingual guidance, scoring and local reports. Desktop integration checks and Android script/shader compilation pass. Headset testing remains pending. Scoring values are configurable prototype defaults; no clinical rubric currently exists.

## Selected scope

| Item | Decision |
| --- | --- |
| Headsets | Standalone Meta Quest 2 and Meta Quest 3S; use Quest 2 as the initial performance baseline and verify both devices |
| Input | Hand tracking and Touch controllers, using equivalent grab/release behavior |
| Deeper access | Assisted opening after the scored skin incision, followed by assistant hands holding handheld retractors |
| Temporary assistant art | Simple glove/hand meshes and metal retractor meshes, replaceable independently of the mechanic |
| Opening explanation | Toggleable labels and brief demonstration; the resulting open, retracted cavity is available with explanation on or off |
| Suction | Automatic while the instrument is held and the suction ports contact valid liquid |
| Clots | Separate large-clot pickup and disposal-tray placement |
| Modes | Training and Assessment, with assessment assistance logged |
| Language | Switchable Bahasa Indonesia and English |
| Rubric | Versioned prototype defaults chosen for initial testing and adjustable after clinical review |

## Scope and purpose

Build two connected, repeatable learning tasks for standalone Meta Quest in the existing Unity 6000.4.6f1 / URP / Meta Interaction project:

1. Make a midline skin incision and measure its accuracy against a calibrated reference path.
2. Evacuate intra-abdominal liquid blood and remove large clots until the required operative field is visible, measuring completion time and effective cleaning.

The segment ends with a two-phase debrief and a continuation point for future hemorrhage-control work. Packing, injury-source diagnosis, splenectomy and the Pringle maneuver are future mechanics. Completion of this segment means the simulated field is ready for the next task, not that hemorrhage has been controlled or DCL is complete.

The educational reference is [the supplied thesis](../../140810230057_Orlando%20Bloem%20Sutono_Skripsi.docx), particularly Chapters II and III. It identifies PPDS Ilmu Bedah learners, conceptual sequencing, incision tracing, suction, manual clot removal, tiered prompts, event logging and formative debriefing. It explicitly treats scoring and critical-error definitions as provisional until expert review. The referenced Chapter III rubric tables do not contain usable numeric scoring values in the supplied file, so no weights or clinical pass thresholds can be adopted from those captions.

## Medical interpretation and proposed corrections

### Abdominal access

A skin incision alone does not expose the peritoneal cavity. A midline approach involves the linea alba and deeper abdominal-wall layers; the midline is between the rectus muscles. The prototype must show or represent this distinction rather than reveal organs immediately after skin cutting. [Vanderbilt Global Surgical Atlas](https://www.vumc.org/global-surgical-atlas/sites/default/files/public_files/PDF/Section-%20Approach%20to%20abdominal%20incisions.pdf)

Selected approach: score the skin incision, then represent assisted opening of the deeper wall and retraction of the wound edges. Temporary assistant hands hold the retractors during phase 2. Toggleable labels describe the deeper access as an educational abstraction. The learner can skip the explanatory demonstration while receiving the same final exposure. This version does not evaluate exact real-world tissue-cutting depth as a validated surgical skill.

For trauma access, a long midline incision can extend between xiphoid and pubis. The exact extent and handling of the umbilical region must be set for this scenario and reviewed on the actual patient model. Different accepted approaches must not be mislabelled as clinical mistakes just because they differ from one arbitrary spline. [Abdominal vascular hemorrhage](https://pmc.ncbi.nlm.nih.gov/articles/PMC8741595/)

### Evacuation and hemorrhage control

Suction improves exposure; it does not treat the source of bleeding. Severe hemorrhage may require compression or packing immediately or concurrently. A universal requirement to finish cleaning before controlling life-threatening bleeding would teach the wrong priority. [WSES liver trauma guidelines](https://pmc.ncbi.nlm.nih.gov/articles/PMC7106618/)

For this isolated two-phase prototype, use a fixed initial blood reservoir with no uncontrolled refill requirement. Explain this simplification in the briefing. Any uncontrolled-bleeding scenario remains outside the scored evacuation task until hemorrhage-control actions exist. Keep an explicit source-flow interface for phase 3 so later packing can change bleeding rates without rewriting suction.

Completion is based on sufficient visibility of configured field regions and acceptable residual pooled liquid, rather than a completely dry cavity or removal of every stain. Existing vessel bleeding and blood stains remain visually distinct from the evacuable liquid reservoir.

### Instrument and clots

Use the name suction cannula or suction instrument. A temporary Poole-style instrument with a perforated guard is a reasonable visual starting point for pooled abdominal fluid; the final instrument must be reviewed by the clinical adviser. [CONMED instrument catalog](https://www.conmed.com/-/media/CONMED/Documents/Catalog/PatientCare_Catalog.ashx)

The selected scenario separates liquid aspiration from manual removal of large clots, following the thesis. Clots remain separate grabbable objects and require disposal. They are not removed through ordinary liquid suction.

## Proposed session flow

```mermaid
flowchart LR
    A[Briefing and tool practice] --> B[Scored midline skin incision]
    B --> C[Assist deeper opening and hold retractors]
    C --> D[Evacuate liquid and remove large clots]
    D --> E[Visibility criterion reached]
    E --> F[Phase 1 and 2 debrief]
```

Only the scenario manager changes phase. Tool contact alone cannot unlock a phase. Failed geometry operations, queued worker submissions and air movements cannot count as completed incisions. Suction cannot remove internal blood while the abdominal cavity is still closed.

## Phase 1 behavior

### Patient preparation and wound access

- Inspect the active abdominal skin, underlying layers and existing organ meshes. The scene already contains named liver, stomach, spleen and linea alba objects, but object names alone do not establish usable surgical topology or current visibility.
- Author patient-local landmarks and a reference curve on the intact abdominal surface. Fit the curve to the actual anatomy, including the selected umbilical approach. Store distances in world metres for consistent scoring despite imported FBX scaling.
- Provide editor gizmos and a setup validator for endpoints, skin targets, layer references, exposure boundaries and protected structures.
- Check that a full-length incision and a usable open cavity fit existing mesh growth budgets. If necessary, author a dedicated abdominal skin patch and simple inner wall that fit the existing patient, with a local visibility mask for the underlying skin. Avoid a double skin layer or hiding the whole torso to reveal organs.
- Make the opening bounded by the successful incision. Retract or deform local wound edges and represent the deeper wall consistently through the selected assisted sequence.

### Assistant hands and handheld retractors

- Build two lightweight, gloved assistant-hand placeholders using simple palm/finger shapes or a small procedural mesh. Each holds a basic handheld retractor with a handle, shaft and bent blade.
- Keep assistant anatomy and instruments separate from the patient's cuttable hierarchy and the learner's grab targets. Their presentation must not create phantom cuts or compete with the player's hand/controller interactions.
- After incision completion, wait until the learner's scalpel is clear of the opening before bringing assistant visuals into the work area. Provide a short move-scalpel-clear cue if necessary.
- Represent the assisted deeper access, place the retractor blades at opposing wound edges, and animate local opening/retraction. The tissue opening must respond consistently to retractor placement rather than merely hiding the torso.
- Hold the assistant hands and retractors in stable poses during evacuation, preserving the view of the operative field and learner access to the cavity. Use simple anchored motion, with no simulated assistant decision-making or full arm rig required for the temporary art.
- Expose separate settings for opening labels and the explanatory demonstration. Training starts with both enabled; Assessment starts with explanatory labels/demonstration disabled. A short necessary transition establishes the same retracted exposure in either mode.
- Log requested opening explanations during Assessment. Keep them outside phase 2's cleaning clock, and label the resulting attempt as assisted.

### Cutting and progress

- Reuse the physical, held-scalpel cutting mechanic and its rejection of tracking jumps.
- Add structured committed-cut feedback to the existing cutter. The current generic `onCut` event does not identify the tissue or cut location. `CutSurface` records centroids and area, which is useful feedback but insufficient by itself for an accurate continuous incision trace.
- Supply the original skin cut footprint or equivalent confirmed surface trace after a cut is committed. Use it for coverage and deviation, including cuts completed on a worker.
- Recognize continuous coverage of the prescribed path. Do not require one uninterrupted hand stroke; regripping and several connected strokes are acceptable simulation interactions.
- Preserve evidence of off-route cuts. Guidance remains visual and does not snap the blade onto the reference path.
- Advance only when configured completion and safety conditions are met. Recoverable errors can reduce the score while allowing completion in training. Assessment failure behavior remains configurable and subject to the agreed rubric.

### Accuracy measures

Record unique reference-path coverage, remaining gaps, mean and high-percentile deviation in millimetres, and unnecessary/off-route incision length. Repeated cutting of one location cannot increase unique coverage. Long off-route cuts cannot earn a high score just because they eventually intersect both endpoints.

Map the measures to a 0-100 task score through the prototype configuration below. Store raw measurements so later rubric changes do not erase the evidence. Numeric tolerances and weights remain subject to clinical review and pilot testing; no event is automatically classified as a clinically validated critical error. This is a simulation performance score, not a certification of surgical competence.

## Phase 2 behavior

### Measurable pooled blood

Create a separate cavity blood model. Existing `SurgeryBloodSystem` droplets and marks do not represent a conserved liquid volume and cannot be the source of truth for evacuation.

- Start with six calibrated fluid pockets, each with bounded liquid amount and a corresponding visible surface. Six is a prototype workload choice, not an anatomical or clinical requirement.
- Represent connected pockets and local drainage sufficiently to make tip placement matter. Repeated suction over an empty spot cannot clear unrelated isolated pockets.
- Use an opaque wet blood material, falling liquid levels, local surface motion and a small aspiration effect. Keep the existing particles for sparse secondary effects.
- Expose organs naturally as the simulated fluid recedes. Avoid globally fading blood across the whole abdomen regardless of tool position.
- Track initial, remaining and removed liquid. Display millilitres only if the scene and reservoir have an explicit volume calibration; otherwise use labelled simulation percentages.
- Provide an optional source-flow input for future bleeding. Aspiration changes pooled volume; it never implicitly applies hemostasis to a vessel.

### Temporary suction tool

Build a replaceable prefab with a simple shaft, handle, perforated guard, marked suction tip, colliders and Meta grab interactions for both hands and controllers. Add a lightweight visual hose and collection canister. Use a visual hose curve rather than a chain of simulated Rigidbodies.

Separate the visual model, interaction points and suction logic so the final art can replace the temporary meshes without changing the mechanic or scoring.

Effective suction starts automatically in the correct phase when the instrument is held and its tip/ports overlap valid liquid. No trigger press or tool toggle is required. Wall occlusion and protected tissue must block fluid collection appropriately. Air suction, a dropped tool or a tip through the body wall removes no blood. Tissue obstruction produces clear feedback; it does not magically aspirate the organ. Use one authoritative grab state per tool so simultaneous hand/controller availability cannot duplicate suction or removal credit. Log input changes and reset tracking history on a source handover.

Feedback includes localized fluid draw, declining blood level, visible canister filling, operating/air/fluid sound states with captions, and a small status cue. Controller haptics are optional when controllers are selected; important feedback must also work with hand tracking and muted audio.

### Large-clot task

Start with four separate clot objects with grab points and a disposal tray, supporting both hand/controller interaction. Four is a configurable scenario-content default. Credit removal after a released clot reaches the designated disposal area, not merely when it is picked up. Provide recovery for dropped or unreachable clots without awarding duplicate removal. Record the clot configuration in each session report.

### Completion and speed measures

Start the phase clock when phase 2 becomes interactive after its briefing/opening transition. Include instrument acquisition in total phase time and separately record active aspiration time. Finish when the defined field regions are visible, residual liquid meets the configured limit and required large clots are removed. Use a short configurable stability interval to avoid a one-frame completion flicker.

The time score is conditional on valid completion. Preserve completion time, aspiration time, removed fraction, empty suction time, obstruction events, clot-removal events and assistance usage. Compare timings only for equivalent scenario settings and assistance conditions. Time targets are prototype settings until reviewed and tested.

Pause, tracking loss, application focus changes and system interruptions must be logged. Store both elapsed and active time with explicit pause rules. Hint reading during an active task must not provide an undocumented way to stop the assessment clock.

## Guidance and user interface

Provide separate Training and Assessment modes. Guidance on/off is available through an accessible world-space or wrist control with hand-poke/ray and controller input. Log changes and hint exposure for debriefing. Provide a Bahasa Indonesia/English selector, with every instruction, label, hint, button and debrief field drawn from a common localized string set. Changing language must preserve progress, clocks and the active interaction.

| Moment | Optional help |
| --- | --- |
| Find the scalpel | Instrument outline and arrow from the tray location |
| Plan the incision | Surface-following midline path, start/end markers and optional anatomical labels |
| Continue the incision | Completed/remaining segments and an accessible progress display |
| Open the cavity | Toggleable opening explanation; assistant hands and retractors establish the exposure |
| Find suction | Instrument outline and grab arrow that stop when held |
| Position the tip | Local valid/empty/obstructed cue; optional pocket highlight |
| Remove clots | Optional clot outline and disposal-tray pointer |
| Finish phase 2 | Visibility progress and the next objective |
| Debrief | Incision deviation map, remaining gaps, task scores, time and assistance summary |

Project the incision guide from calibrated patient anchors, retaining the original intended skin path as the incision opens. Use depth-tested surface geometry or a compatible shader rather than a through-body line. Distinguish states with text/icons and line patterns as well as color.

Training starts with explicit paths, tips and opening labels. Assessment starts with coaching hidden; requested prompts and re-enabled guidance are logged in levels consistent with the thesis. The default task score is unchanged by hint use, with assisted/unassisted status, prompt level, count and exposure duration reported separately. This avoids inventing an unvalidated independence penalty. Opening-explanation settings and general guidance remain independently configurable.

Keep instructions compact, readable in the headset and attached to stable world or wrist locations. Actual wound/blood response and tool state are part of the mechanic; toggling coaching must not change scoring geometry or blood behavior. Provide pause, restart and lost-tool recovery throughout.

## Proposed Unity responsibilities

Names are provisional; reuse existing components where practical.

| Component | Responsibility |
| --- | --- |
| `DclScenarioController` | Session states, gating, mode, timers and completion |
| `DclScenarioProfile` | Landmarks, case settings, rubric version, thresholds and text references |
| `MidlineIncisionEvaluator` | Confirmed surface trace, unique coverage and deviation |
| `AbdominalAccessController` | Assisted opening, scalpel-clear gating, local wound exposure and retraction |
| `AssistantRetractorPresenter` | Temporary assistant hand/retractor poses and synchronized opening animation |
| `CavityBloodReservoir` | Liquid state, pocket connectivity, removal and future source inflow |
| `SuctionTool` | Grab/activation adapter, valid tip contact, occlusion and aspiration |
| `ClotRemovalTask` | Clot state, disposal and recovery |
| `SurgeryGuidanceController` | Toggles, markers, highlights, prompts and localization |
| `SurgerySessionRecorder` | Anonymous local event log and raw metrics |
| `SurgeryDebriefController` | Per-phase results and replayable spatial feedback |

Use explicit scene references and validation instead of repeatedly scanning the anatomy hierarchy during play. Keep rules separate from visual prefabs and input adapters. Author an isolated test scene before connecting the complete loop to MainScene.

Record a local anonymous session identifier, configuration/rubric version, phase, timestamps, input mode, action, target, outcome and assistance state. Persist raw metrics and compact event data for debrief and optional JSON/CSV export. Avoid per-frame text-file writes and personal identifiers.

Implement a complete session reset: restore original runtime meshes and materials, colliders, geometry budgets, detached pieces, tool poses, blood, clots, UI, timer and scores. Tag asynchronous geometry work with the attempt generation so an old result cannot affect a restarted attempt. Confirm this reset path explicitly because the current cutter has no complete scenario-restart API.

## Implementation order

1. Create the versioned prototype configuration using the selected scope and defaults below.
2. Calibrate the abdominal region, reference path, operable wall and exposure landmarks on the existing patient. Confirm that the intended opening is achievable with the available anatomy and mesh budgets.
3. Add committed-cut events, phase 1 evaluation, temporary assistant hands/retractors and the assisted opening/retraction sequence.
4. Build the reservoir and temporary suction prefab, then verify local aspiration and organ exposure.
5. Add the clot task and connect phase gating, clocks and scores for both input types.
6. Add guidance modes, localized instructions, debrief and local event recording.
7. Verify reset/retry, error recovery and Quest performance, then refine anatomy and clinical labels with the adviser.

## Acceptance and validation

- A correct connected incision completes phase 1; tracing in air or a rejected geometry cut does not.
- Missing sections and off-route cuts remain measurable. Retracing does not inflate coverage.
- Async and synchronous cuts produce equivalent scoring evidence, including after pause/reset.
- The cavity remains inaccessible to suction until the required access state is reached.
- Liquid decreases only from valid local aspiration, is conserved within the configured model and never becomes negative. Canister totals agree with removed liquid.
- Hidden/isolated pockets prevent premature completion; visual access and task completion agree.
- Clots require valid disposal and cannot disappear through ordinary liquid suction.
- Assistant hands/retractors establish the same final exposure with explanations enabled or disabled, and do not enter the opening while the learner's scalpel is inside it.
- Hands and controllers produce equivalent task behavior and cannot duplicate grab, suction or disposal events when the active input changes.
- Both language versions cover every learner-facing string; switching language preserves the attempt.
- Help toggles change only assistance, are logged and remain fair for the selected mode.
- Timers behave consistently across acquisition, pauses, tracking loss, focus loss and replay.
- Restarting either phase restores its defined initial state without stale jobs, leaked objects or exhausted mesh budgets.
- Existing cutting and blood regression checks continue to pass.
- Profile development builds on Quest 2 and Quest 3S, starting with a 72 Hz target (13.89 ms frame budget), including worst-case cutting, assistant meshes, blood, UI and suction together. Prioritize Quest 2 as the baseline and confirm both input modes on both headsets. Higher refresh-rate profiles can be evaluated after the baseline is stable. Shader compilation and desktop tests do not establish device frame time or stereo quality. [Meta display refresh-rate documentation](https://developers.meta.com/vr/documentation/unity/unity-set-disp-freq/)
- Obtain surgical review of landmarks, access abstraction, instrument depiction, clot handling, sequence and error definitions before presenting the result as clinically validated training.

## Prototype defaults for the first implementation

These values are developer-selected starting points authorized by the user. They are simulation settings, not clinical recommendations or validated competence thresholds. Store them in a versioned profile and adjust after anatomy calibration, Quest testing and surgical review.

### Incision evaluation

| Setting | Initial default |
| --- | --- |
| Reference extent | Long midline reference between authored xiphoid/pubis landmarks, with an editable umbilical approach; no fixed centimetre length independent of the model |
| Reference sampling interval | 5 mm of reference arc length |
| Coverage corridor | 10 mm to either side of the reference centreline, measured on the authored skin surface |
| Required unique reference coverage | At least 95% |
| Maximum remaining continuous gap | 10 mm |
| Endpoint coverage | Both endpoint regions covered within 10 mm |
| Full-credit mean deviation | 2 mm or less |
| Zero-credit mean deviation | 15 mm or greater, with linear interpolation between the two |
| Phase 1 task-score weights | 60% spatial accuracy, 25% unique coverage, 15% incision precision |

Compute deviation over uniform 2.5 mm cells sampled from unique committed skin-incision footprints in the operative region, including off-route cuts. Incision precision is the fraction of those unique samples inside the coverage corridor. This footprint measure also includes the width of an incision. Air movements, rejected cuts and duplicate cells do not contribute. Normalize each score component to 0-1 before weighting.

`Phase1Score = 100 * (0.60 * accuracy + 0.25 * coverage + 0.15 * precision)`

Completion requires the configured path coverage, endpoints and gap limit. Extra cuts remain in the score and debrief; completing the intended path does not erase them. Training permits continued attempts to fill missing portions. Assessment records the same evidence and offers an explicit restart rather than silently correcting or forgiving earlier cuts. A developer-defined low task score is not labelled a clinical critical error.

### Evacuation evaluation

| Setting | Initial default |
| --- | --- |
| Blood pockets | 6, with initial fill calibrated to the authored cavity |
| Large clots | 4 |
| Residual liquid for completion | No more than 10% of the initial simulated liquid amount |
| Required field visibility | At least 85% of each configured required observation region clear of simulated blood/clot occlusion |
| Clot completion | All 4 released into the disposal tray |
| Completion stability interval | 2 seconds |
| Full-credit completion time | 90 seconds or less |
| Zero time-score point | 240 seconds or more |
| Phase 2 task score | Time score, awarded only after all completion conditions are met |

Measure field visibility using authored observation regions, independent of where the learner happens to look. Organ anatomy, normal tissue coverage and headset occlusion must not be mistaken for residual blood. Initial fluid amount, pocket placement and aspiration rate remain fixed for comparable attempts and are recorded in the scenario configuration. Calibrate the actual aspiration rate against the authored cavity and pilot task rather than presenting an arbitrary flow value as a medical specification.

`Phase2Score = 100 * clamp01((240 - activePhase2Seconds) / 150)`

This gives full credit at or below 90 seconds and zero time credit at or above 240 seconds. It is a provisional scoring curve, not a clinical deadline. Do not fail or claim patient death at the zero-score point; allow valid completion and debrief the time. Track active aspiration and acquisition time separately while including both within active phase 2 time.

### Combined result and assistance

The initial combined score weights the two completed tasks equally:

`CombinedScore = 0.50 * Phase1Score + 0.50 * Phase2Score`

Always show both task results and their raw measurements. An incomplete attempt is labelled incomplete and retains its diagnostic metrics rather than being presented as a successful combined result. Training results are marked practice; assessment results identify whether hints were used. Log assistance without deducting an undisclosed numeric hint penalty. Keep cognitive-readiness interpretation and clinically validated pass/fail decisions for a future reviewed rubric.

## Implementation notes

- MainScene has `DclScenarioController` on Surgery Cutting System. The runtime fits a skin patch and guidance to the actual xiphoid/pubis and umbilical landmarks; existing organs remain in place. Local abdominal fascia and epigastric vessel surfaces follow the assisted opening abstraction. Normal organ coverings are retained.
- Phase 2 uses six low-resolution conserved liquid reservoirs, four separate clots, localized aspiration, tissue/shaft obstruction, a collection canister, sound/captions, a disposal tray and contextual pointers. This is an efficient visual approximation for standalone VR rather than a particle-fluid solver.
- Current content counts are authored in `CavityBloodReservoir` and `DclTools`. The profile configures scoring, liquid removal rate, access dimensions, preferred refresh rate and replacement art. JSON reports include those profile values and content counts.
- The main runtime classes are `DclScenarioController`, `AbdominalAccessController`, `MidlineIncisionEvaluator`, `CavityBloodReservoir`, `DclTools`, `DclProcedureUi` and `DclSessionRecorder`. See [the controls and setup guide](../../Assets/Script/Surgery/DCL_README.md).
- Validation uses an isolated Unity project containing the real MainScene patient so the user's open Editor scene is preserved. The final desktop run passed 476 existing geometry assertions, transactional blood geometry checks, 124 scoring/localization assertions and 91 procedure assertions. Automatic held suction, release stopping suction, tissue obstruction, actual committed incision footprints, disposal, pause, restart, stale worker rejection and report export are exercised.
- Android player assemblies and the DCL resource bundle compile for Vulkan and OpenGL ES 3. This verifies platform code and shader compilation rather than a complete APK build or headset performance.
- Regression checks also pass 33 existing vessel-blood assertions and 12 held-scalpel physics/interaction checks after the shared cutting changes. Repeated surface cuts trim existing wound walls without recursively extruding more walls.
- Temporary assistant hands, retractors and suction art are replaceable placeholders. Clinical validation and Quest 2/Quest 3S tracking, stereo, sustained frame time and thermal verification remain device/expert tasks.

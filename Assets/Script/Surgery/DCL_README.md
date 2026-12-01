# DCL phase 1 and 2 prototype

The authored menu, briefing and results replace the old runtime procedure panel. See [UI editing and navigation](DCL_UI_README.md).

Safety incidents, secondary injury effects, the results bar chart and terminal case warnings are described in [DCL safety controls](DCL_SAFETY_README.md). They use a separate safety index and preserve the task scores below.

MainScene now continues into packing and Pringle when **Include Hemorrhage Control** is enabled in the default profile. See [phase 3 and 4 controls](DCL_PHASE34_README.md). Disable that profile option before Play to run the original two-phase task described below.

MainScene includes `DclScenarioController` on **Surgery Cutting System**. At runtime it fits an operative skin patch to the existing patient's xiphoid/pubis landmarks, binds the scene instruments and suction machine, builds assistant hands, and shows a bilingual world-space procedure panel near the foot-side instrument area.

## Playing

1. Open **Assets/Scenes/MainScene.unity**, allow script/asset import, then enter Play mode or run the development build on Quest.
2. Choose Practice or Assessment in Main Menu, read the optional Case Study reminder, then read Patient Details and press **Start Procedure**. EN/ID changes language.
3. Grab the existing scalpel. Follow the midline reference on the patient's skin. Several connected strokes are accepted. In Training, completed portions change color and the panel shows coverage, deviation and remaining gaps.
4. Once the path meets the configured requirements, move the scalpel clear of the incision. Oculus assistant hands wearing **PlasticSurgery.mat** hold two visual copies of **SurgicalTools/RetractorLangenbeck**, represent the deeper opening, and hold the wound edges apart. The original Langenbeck remains available for the player to grab.
5. Grab **Suction** from the placed **SuctionMachine** assembly. Suction runs automatically while any part of the fenestrated guard touches valid liquid. Follow the receding liquid surface as the field becomes visible. Air, ports inside solid tissue, a dropped instrument, and a shaft passing through the body wall collect no liquid.
6. Pick up all four large clots and release them into the metal **Bowl** under **SurgicalTools**. Pickup alone is not credited. Clots settle inside, stay visible and become locked contents carried by the movable bowl.
7. The segment completes after the configured drainage target (60% by default) and clot disposal criteria remain satisfied for two seconds. Results show task scores, separate safety index, phase data and incident analysis while the player stays at the operation. Spatial incision evidence remains in the exported report. **Main Menu** returns to the menu and teleports to its spawn point.

The container's BloodFill mesh rises with the removed normalized liquid amount. Two visual hose lines connect the machine's named anchors and never restrict handpiece reach. The original patient organs remain in place; the access window is localized to the abdominal wall.

## Input and controls

- **Hand tracking:** use the existing Meta grab interaction for instruments and clots. Point and pinch to activate panel controls, or touch the panel with the tracked index fingertip.
- **Touch controllers:** use the rig's grab interaction for tools/clots. Aim the controller at a panel button and press its index trigger. The suction instrument itself does not require a trigger.
- **Editor:** panel buttons can be clicked in the Game view. The existing `ScalpelCutter.editorSimulateHeld` option is available for blade calibration. Automated tests drive committed geometry and simulated tool holds without requiring a headset.
- **Petunjuk / Guidance:** toggle the incision line, progress and contextual instrument/clot pointers. Holding a clot directs the arrow toward the metal bowl.
- **Label pembukaan / Opening labels:** independently toggle the layer/opening explanation.
- **Demonstrasi / Demonstration:** choose the brief narrated-by-text opening sequence or its short transition. Both lead to the same open, retracted field.
- **Jeda / Pause:** suspend task time, suction, disposal credit and cutting. Tool poses are restored on resume so paused movement cannot pre-position a scored action. Release held instruments before resuming if prompted.
- **Ulangi sesi / Restart attempt:** save the partial report and restore meshes, blood, clots, tools and score. A held instrument must be released before reset.
- **Kembalikan alat / Recover tools:** return released, undisposed items to their home positions. Disposed clots do not earn duplicate credit.

Assessment blocks procedural hints, opening explanations and ghost guidance. Practice records requested assistance without a hidden task-score deduction. Choose a mode in Main Menu; language can change during a task without resetting it.

## Configuration

Edit **Assets/Resources/Dcl/Default Scenario.asset**. The starting values are prototype design choices, not clinical standards:

| Measure | Default |
| --- | --- |
| Reference sampling | 5 mm |
| Coverage corridor | 10 mm to either side |
| Required unique coverage | 95%, including endpoint regions |
| Maximum remaining gap | 10 mm |
| Spatial full / zero credit | Mean deviation at 2 / 15 mm |
| Incision score | 60% spatial accuracy, 25% coverage, 15% precision |
| Initial content | Scattered particle blood on the exposed anatomy, and four large clots |
| Evacuation completion | 60% of the initial liquid cleared (40% may remain); four clots disposed |
| Completion stability | 2 seconds |
| Time-score full / zero credit | 90 / 240 seconds |
| Combined score | 50% incision and 50% evacuation |

Initial pocket fill and suction rate use normalized simulation units. They do not claim measured blood loss or a clinically specified aspiration rate. The time score declines linearly between its endpoints, and an attempt can finish beyond the zero-score time.

Select `Assets/Resources/Dcl/Default Scenario.asset` and change **Evacuation > Required Drain Fraction** (`0.6` = 60%, `1` = 100%). The HUD shows actual blood drained against this target. **Require Evacuation Visibility** is off by default; enabling it adds the **Required Visibility** condition and can require more drainage than the percentage target. New bleeding contributes to the remaining amount. Clot disposal and the completion hold still apply.

Blood is simulated as individual particles with positions, velocities and conserved amounts. Burst/Jobs performs gravity, neighbour density relaxation, cohesive pressure and viscosity at 60 Hz. An anatomical contact cache includes exposed organs and omentum, allowing particles to settle, spread and form separate patches at different heights. Surface contact resists flow over sharp anatomical edges. There is no common waterline, cavity-sized pool mesh, authored rim or rendered container wall.

The renderer reconstructs a smooth sparse metaball surface from particle snapshots on a background worker; only mesh upload uses Unity's main thread. Nearby particles merge visually into liquid; isolated particles remain droplets. This display mesh is regenerated from the simulation and has no independent blood volume. Shader motion is not used to imitate particle movement. Suction attracts nearby particles toward the fenestrated guard and collects only particles that reach it, including fractional particle amounts at the configured rate. Draining one area leaves distant patches intact. Inflow adds particle mass at the injury, and the JSON configuration still records normalized simulation units rather than measured blood loss or validated rheology.

**Particle Blood Simulation** in the scenario profile exposes **Blood Particle Count** (default 768), **Blood Particle Radius** (3 mm), **Blood Viscosity**, **Blood Suction Reach** (45 mm beyond the guard), and **Blood Surface Updates** (15 Hz). The initial distribution uses unequal patches, short streaks and small satellite droplets over six anatomical regions. Change count/radius before reinitializing. More particles and higher surface refresh rates cost CPU/GPU time; target-device profiling is still required. Persistent native buffers are released with the scenario or runtime blood root. Particle motion, suction, and scoring freeze with active procedure time on pause.

**Organ Blood Splatter Decals** uses the supplied `Assets/Assets/3D/Texture/bloodsplatter.png` as a linear grayscale mask: white deposits blood and black is transparent. When phase 1 starts, up to 128 splatters with varied rotations, sizes and opacity are clipped onto actual receiving organ/omentum triangles. They follow organ transforms, disappear with hidden anatomy/session roots, and reset between attempts. Batches share one material per scenario and do not require a URP decal renderer feature. Organ bloodiness and stain opacity begin at 50% and fade toward 20% according to actual suction progress to the drainage target. Suction and the drainage target continue to use fluid particle amounts.

In **Organ Blood Splatter Decals**, configure **Organ Blood Decals**, **Blood Decal Material**, **Blood Decal Tint** (including opacity), **Blood Decal Count**, and **Blood Decal Size** (minimum/maximum width in metres, default 2 to 10.5 cm). Configure before phase 1 or restart the attempt to regenerate the splatters. The saved `Resources/SurgeryBlood/Organ Blood Splatter` material references the original PNG, keeping the texture and shader in player builds. Only the texture's mask import settings are adjusted; its source pixels are unchanged.

In the scenario profile, **Incision Detection Offset** adds tolerance to the incision corridor (default extra 1 cm; total acceptance radius 2 cm). It applies consistently to coverage, precision and off-corridor incidents. The score discounts that allowance while the exported mean deviation still records the actual distance. **Incision Contact Offset** adds 6 mm of blade contact reach on the phase 1 skin patch, allowing a slightly tilted/tangent blade to commit an actual mesh cut. Neither setting awards progress for a remote air stroke. Set either offset to zero for stricter detection.

**Suction Port Half Length** defaults to 25 mm along the calibrated ports marker. **Suction Contact Offset** adds 5 mm around its 12 mm radius. The scene binding computes the working end of the imported handpiece opposite SuctionEnd. **Suction Ports Local** is used only by the legacy prefab fallback. Blood uses geometric overlap queries rather than a solid collider that could physically hold the tool away from the fluid.

The skin reference is fitted from existing xiphoid/pubis and umbilical landmarks. **Umbilical Detour** configures its small lateral curve; set it to zero for a straight reference. The operative frame uses metre units despite the source FBX scale. Reinitialize after changing patient scale or anatomy. The startup validator reports missing skin/landmarks or excessive failed skin projections in the Console rather than silently using a floating guide.

## Scene equipment

**Surgery Cutting System** has a **DclSceneEquipment** component. It resolves SurgicalTools/SuctionMachine by name and uses the four explicit scene anchors. Only **Suction** moves within the machine; **Container** and **Connector** remain fixed. Every one of the 12 direct instrument meshes, including Bowl and ScalpelHandle, receives centred physics pickup, hand grab and controller grab support. The original cutting scalpel remains the only mesh cutter.

Two **LineRenderers** connect **SuctionEnd to ContainerStart** and **ContainerEnd to ConnectorEnd**. They use the supplied **White matter.mat**, referenced by **Suction Hose Material** in Default Scenario. Each curve follows its endpoints with a fixed downward bend; there is no gravity simulation, collision, velocity, tension or reach limit. Hose Radius controls half the line width, Segments its resolution, and Slack the bend depth. These fields remain on DclSceneEquipment. The bowl has an open compound collider so clots can drop inside. New instruments and bowl contents participate in UI locking, pause, recover and reset.

Read/Write is enabled on both equipment FBX imports for metre-scale collision baking and nozzle calibration. Existing URP materials are preserved; legacy embedded materials receive temporary URP copies. Source meshes/materials and the authored hierarchy are restored on cleanup. Scenes without DclSceneEquipment still use the temporary equipment fallback.

## Replacing remaining temporary art

The profile exposes visual prefab slots for the suction instrument, clots, assistant hand and retractor, plus the local position of the suction ports. Use model-only prefabs in metres with appropriate origins:

- Suction origin: grip; port position comes from **Suction Ports Local** (default 17 cm along local +Z).
- Clot origin: object center.
- Assistant hands: Oculus skeletons with wrist, middle, index and pinky bones. Each side derives its own palm orientation; the player's rig is independent. **Assistant Glove Material** assigns the supplied PlasticSurgery material to all assistant hands.
- Retractor: the opening presenter copies the scene Langenbeck mesh/material, calibrates the blade contact and handle from its readable geometry, and poses an assistant hand at each grip. **Assistant Langenbeck** is the model-only fallback.

Replacement visuals retain the gameplay colliders, grab adapters and scoring model. Physics components on visual children are disabled to avoid duplicate interactions. Update the gameplay collider and port calibration if a final instrument has substantially different dimensions.

Default materials are in `Resources/Dcl`; the local abdominal mask shader is `Surgery/DCL Anatomy Window`. Runtime material copies are restored and disposed with the scenario. The incision-only patch keeps its connected components rather than spawning tiny detached cut-wall fragments. Other tissues retain the existing cutting and detachment behavior.

## Data and reset behavior

Reports are written locally under `Application.persistentDataPath/DclSessions` as anonymous JSON plus a summary CSV. JSON includes the configuration snapshot, rubric version, mode, language, event timeline, raw metrics, patient frame and incision/reference traces. There is no upload or personal-identifier field.

The incision measure samples unique committed skin footprints at 2.5 mm spacing, including off-route damage and incision width. It does not score the blade's motion through air. Initial assistance settings and later toggle changes are recorded; a retry with guidance already enabled retains its assisted status.

The phase 2 clock includes tool acquisition, liquid evacuation and clot disposal. Explicit pauses, tracking/focus interruptions and large system stalls are recorded and excluded from active task time. Hint reading during an active task does not secretly stop the clock. Compare timings for equivalent configurations and assistance conditions.

Reset invalidates outstanding geometry work by generation. An old worker result cannot modify a restarted skin mesh or contribute new score. Pausing and resetting preserve the original mesh assets. Disabling the scenario hides its generated hierarchy and restores the patient materials; re-enabling resumes the scenario target.

## Verification

- **Tools > Surgery > Configure DCL Phases 1 and 2** attaches/reconnects the scenario in an open prepared scene.
- **Tools > Surgery > Run DCL Scoring Checks** verifies score boundaries, footprint coverage, retracing, off-route penalties and localization strings.
- **Tools > Surgery > Run DCL Phase Checks** temporarily opens MainScene with a diagnostic camera and exercises the real patient's full two-phase sequence. Save any open scene edits before using this test. The previous open scenes are restored after Play mode.
- **Tools > Surgery > Run Scene Equipment Checks** exercises the actual imported tools, grab events, calibrated suction, two visual hose lines, visible bowl contents, pause/reset and cleanup. The [original equipment validation](../../../Docs/Validation/SceneEquipment/README.md) records the earlier rope implementation; current results are in [recovery and hose-line validation](../../../Docs/Validation/RecoveryLineRevision/README.md).
- Existing **Run Geometry Checks** and **Run Blood Effect Checks** remain available.

The delivered desktop run passed 476 geometry assertions, 124 scoring/localization assertions and 91 real-patient procedure assertions, plus transactional blood geometry checks, 33 vessel-blood assertions and 12 held-scalpel interaction checks. Android player assemblies and the DCL resource bundle compiled for Vulkan/OpenGL ES 3. `dcl-example-report` is an automated test session, not a human performance benchmark.

Check reports and rendered previews under `Library/dcl-*`. Development builds still need device testing on Quest 2 and Quest 3S for tracking, grab comfort, UI readability, stereo appearance, sustained frame time and thermal behavior. The implementation requests 72 Hz when the device supports it; desktop tests and shader compilation do not establish device performance.

## Educational scope

The assistant represents deeper abdominal access and retraction; skin cutting is not presented as the entire laparotomy. Local wall fascia and epigastric vessel surfaces follow that opening abstraction. Normal organ coverings such as the greater omentum remain visible during phases 1 and 2. In the four-phase case, the greater omentum fades in place when packing starts; the phase 3/4 guide describes this visual access abstraction. The fixed initial blood reservoir isolates two-phase evacuation practice. Suction does not apply hemostasis. This two-phase segment ends before packing, injury-source diagnosis and organ-specific hemorrhage-control procedures. These abstractions, landmarks, instruments, scoring values and future critical-error definitions require surgical review before clinical validation is claimed. See the [design plan](../../../Docs/Plans/DCL-Phases-1-2.md) for the medical references and curriculum decisions.

# Scalpel cutting for MainScene

The connected four-phase scenario is enabled in MainScene. See [packing and Pringle controls](DCL_PHASE34_README.md) and [incision and evacuation setup](DCL_README.md) for the procedure panel, instruments, guidance and scoring.

## Vessel blood effects (standalone Quest)

MainScene's **Surgery Cutting System** now includes **Surgery Blood System**. Enter Play mode, grab the scalpel, and make a successful incision into an artery or vein. Contact, pressure, rejected cuts, and uncuttable materials do not emit blood. The cut reports the material of each original triangle actually removed, including background-worker results and meshes with multiple materials. Generated interior triangles do not create new vessel identities.

The effect uses pooled Unity Particle Systems with small lit mesh droplets, gravity, a short liquid stream, and one combined mesh of wet surface marks. Arteries pulse at the configured heart rate; veins have a slower steady flow. It approximates liquid for VR and does not simulate fluid volume, viscosity, circulation, measured blood loss, or physiological clotting. The defaults aim for a restrained superficial vessel injury; vessel diameter and clinical severity are not inferred from the anatomy mesh.

Select **Surgery Cutting System** to adjust the blood component:

| Setting | Default | Purpose |
| --- | ---: | --- |
| Intensity | 1 | Emission rate and stream thickness; 0 pauses new visible flow |
| Heart Rate | 72 | Visual arterial pulse frequency |
| Arterial / Venous Speed | 0.9 / 0.16 m/s | Droplet launch speed before gravity |
| Droplet Diameter | 1.6 mm | Base drop diameter with small random variation |
| Maximum Wounds | 6 | Preallocated emitter pool; further wounds are visually suppressed at capacity |
| Particles Per Wound | 96 | Hard ceiling of 576 live droplets at the default pool size |
| Wound Merge Distance | 12 mm | Repeated cuts nearby on the same vessel reuse an active wound |
| Maximum Surface Marks | 48 | Reusable marks combined into a single renderer |
| Maximum Marks Per Frame | 3 | Limits collision-driven mark projection work |
| Maximum Mark Radius | 25 mm | Limits merged stains; vertical stains have a smaller limit |
| Surface Mark Lifetime | 120 s | Visual cleanup time; marks shrink during the final five seconds |
| Bleeding Duration | 0 | Continues until stopped; a positive value adds an optional visual timeout |

Pool sizes, particle collision masks, and materials are initialized when Play starts. Set them before entering Play. Appearance and timing controls can be adjusted while playing. Materials live in `Assets/Resources/SurgeryBlood`; the URP shader is `Surgery/Blood Wet`. These resource references keep the shader available in builds. The shader uses opaque glossy droplets and cutout surface marks, with XR stereo macros and no depth-texture or decal-renderer-feature requirement. No external asset or package purchase is needed.

The **Vessels** tissue profile uses **Automatic Vessel** bleeding. Artery/aorta material names select arterial flow; vein/vena names select venous flow. A generic vessel material can use the object name, otherwise it uses venous flow. The material takes precedence over the object name. Custom tissue profiles can explicitly choose **None**, **Venous**, **Arterial**, or **Oozing**, and adjust **Bleeding Multiplier**. Other existing profiles default to None; enable Oozing on skin or muscle if desired.

Use `SurgeryBloodSystem.StopBleeding(tissue)` for a future clamp/cautery action, `StopAllBleeding()` to stop all sources while airborne drops finish, and `ClearBlood()` for immediate cleanup. Disabling the component clears its effects. Disabling/hiding/destroying a source stops its wound. Marks follow receiver transforms; they do not track individual deforming mesh vertices. Droplets stain enabled static colliders selected by **Collision Mask**. Tools, hands, triggers, and objects with Rigidbodies do not receive marks. Tissue colliders use the existing surgery warm-up system; unprepared anatomy without an enabled collider cannot receive particle splashes. Persistent blood pools and large flowing sheets are outside this effect's scope.

Verification menus: **Tools > Surgery > Run Blood Geometry Checks** and **Run Blood Effect Checks**. The latter temporarily enters a small test scene, checks synchronous and asynchronous cuts, mixed materials, pool limits, collision marks, stop/clear behavior and source destruction, then restores the open scenes. Results and a rendered preview are written under `Library/surgery-blood-*`. Profile a development build on the actual Quest before setting the final quality budget; desktop checks cannot establish headset frame time.

`MainScene` is already wired. After Unity imports the scripts, enter Play mode or deploy a development build to the headset, grab **Scalpel** with a hand, and drag the cyan **Blade Heel → Blade Tip** edge across an active tissue surface. No controller button is required. Dropping the scalpel disables cutting. Large tracking jumps are ignored.

The blade markers were placed against the existing `Scalp.fbx` geometry at its current scale. Select Scalpel to inspect the cyan edge gizmo. Recalibrate these two child transforms if you replace or reshape the tool.

The blade is the `Scalpel/10` child, with its own scale, rotation, and position. Marker coordinates are expressed in the **Scalpel root's local space**, after applying that child transform. The previous untransformed blade coordinates were incorrect; both the scene and setup command now use the corrected edge. An exact legacy marker pair is migrated automatically, while custom marker positions are preserved.

The scalpel uses Meta's **GrabFreePhysicsTransformer**, a dynamic Rigidbody with continuous collision detection, a capsule on **Blade Collision**, and a box on **Handle Collision**. `HeldToolColliders` makes the tool colliders triggers during a grab and restores their solid state on release. The original large grab trigger remains a trigger throughout. **Kinematic While Selected stays disabled** for the velocity transformer. `ScalpelCutter.ConfigurePhysicsGrab()` installs this configuration automatically.

## Tissue controls

Profiles live in `Assets/Script/Surgery/Profiles`. These are tunable gameplay values, **not measured biological properties**.

| Profile | Cut resistance | Maximum indentation |
| --- | ---: | ---: |
| Skin | 0.50 | 4 mm |
| Muscle | 0.65 | 3 mm |
| Bone / teeth | **1.00: uncuttable** | 0 |
| Cartilage | 0.90 | 0.5 mm |
| Vessels | 0.35 | 2 mm |
| Nervous tissue | 0.40 | 3 mm |
| Lymphoid tissue | 0.40 | 3 mm |
| Fascia / tendon | 0.80 | 1 mm |
| Other visceral tissue | 0.45 | 5 mm |

- **Cut Resistance** controls the accumulated tangential blade travel needed before a cut. Exactly 1 blocks cutting; it does not just require a stronger stroke.
- **Required Travel** sets the base threshold in metres. Movement straight into the skin indents it; dragging along the surface accumulates cutting effort.
- **Maximum Indentation**, **Deformation Radius**, **Spring Stiffness**, **Damping**, and **Tangential Drag** control the local skin response independently of cutting resistance.
- **Surface Thickness** generates short wound walls on open meshes. Closed meshes receive filled interior cut faces, including hollow cross-sections.
- **Mass Density** is separate from resistance. It estimates detached Rigidbody mass from its bounding box.
- **Interior Material** controls the inside of cuts. The supplied material uses the project's existing URP shader.

Default profiles are resolved **per material/submesh**, so a bone object with a cartilage material can have different resistance on its two surfaces. To tune one particular body part, add `CuttableTissue` to that object in Edit mode and assign **Profile Override** or entries in **Submesh Overrides**. The system respects pre-existing overrides when registering meshes in Play mode.

Labels, eye guide lines, and the `Muscular Insertions` hierarchy are excluded. Disabled anatomy remains disabled and cannot be cut until activated.

## Incisions and falling pieces

The system subtracts a narrow, finite volume swept by the blade edge. This changes triangles locally; it does not slice an entire organ with an infinite plane. A partial incision stays attached. When a cut creates a new disconnected component, the largest component of each original mesh island stays anchored and the smaller component becomes a falling piece.

Defaults on **Surgery Cutting System**:

- **8** live pieces globally.
- **24** pieces created over the scene session, even if earlier pieces expire.
- **3** pieces from any one anatomical mesh.
- Detached pieces expire after **45 seconds** and are **not cuttable again**.
- Tiny fragments and fragments exceeding **12,000 triangles** are rejected.

If a cut would exceed a piece limit, the **entire separating operation is rejected**. The source mesh is left unchanged; there are no invisible floating fragments. Incisions that remain attached can continue, subject to the geometry budget.

Detached pieces use gravity and a dynamic **BoxCollider** fitted to their mesh bounds. This is deliberately an approximate collision shape for Quest. Static body MeshColliders are prepared near the held blade before contact, with at most 8 nearby targets and at most one newly prepared collider per warmup. Distant system-owned colliders are disabled after 0.5 seconds without proximity. Untouched/distant anatomy does not automatically block falling fragments; the existing room/ground colliders still do. Other room objects need their own non-trigger colliders to block the tool.

## Quest budgets and limitations

- Cutting samples run at **20 Hz**, with at most **2** contacted targets processed per tick.
- Topology analysis and larger cuts run on **one background worker**. Unity mesh uploads, GameObject creation, and physics changes happen on the main thread. The target's deformation pauses while its topology is being changed.
- A bounded queue retains up to **8** blade samples during preparation or a pending cut. Raw triangle snapshots allow first-contact detection while the topology worker is still preparing a mesh. Samples older than 0.5 seconds are discarded and releasing the scalpel clears the queue. Very fast strokes can still exceed the queue or tracking limits; slow deliberate strokes are the intended interaction.
- Contact detection includes the interior of the blade's swept volume, rather than only the current edge and endpoint paths. A confirmed physical surface contact can extend the cut volume slightly into the tissue, so the solid blade can cut while sliding along the surface. The blade does not need to visibly pass through the skin.
- At most **8** CPU mesh caches are retained. Runtime edited mesh vertices have a separate **160,000 vertex** budget. Vertex growth per mesh is bounded; triangle and fragment budgets also apply.
- Sparse surfaces receive a local interior triangle fan to provide a pressure sample without breaking shared triangle edges.
- Spring deformation is a local surface approximation. It is not a volumetric soft-body/FEM solver, and detached pieces are rigid. There is no blood/fluid simulation or suturing in this implementation.
- Bone cannot be cut by the cutting system. Held tools can pass through anatomy because their colliders are triggers; after release, their restored solid colliders interact with the body. Hand tracking provides no physical force feedback to the real hand.
- Open, overlapping, or non-manifold imported geometry can limit the quality of a wound or its separation. Unsupported closed boundaries and resource-limit operations are rejected transactionally. `CuttableTissue.LastCutResult` exposes the geometry result.
- Anatomy meshes must remain readable. The HumanModel FBX importer has **Read/Write enabled**, which retains an additional CPU mesh copy. Original FBX meshes are never edited at runtime.

Unity compilation, geometry tests, representative real anatomical meshes, and Play Mode physics have been checked. **Quest 2 / Quest 3S frame time and hand alignment still require testing on a device.** Use a development build and the Unity Profiler before increasing budgets. The existing 1.4 million triangle anatomy rendering cost is separate from the cutting system.

## Maintenance and checks

`Tools → Surgery → Prepare MainScene` can recreate missing setup and defaults, including physical grabbing. It preserves existing profile assets and marker positions. `Tools → Surgery → Run Geometry Checks` runs deterministic checks for finite incisions, separation, cap winding, hollow lumens, UVs, transformed/mirrored geometry, repeated cuts, resistance, and piece limits.

`Tools → Surgery → Run Grab Collision Checks` opens an isolated Play Mode test scene after offering to save unsaved work. It sends Meta hover/select/move events through the actual grab transformer and checks held trigger colliders, restored solid colliders on release, skin cutting while held, uncuttable bone, swept-interior detection, cold-cache contact replay, and release gating. The result is written to `Library/scalpel-contact-checks.txt`. Reopen MainScene after the test.

DCL instruments use Meta's velocity-driven grab transformer. `HeldToolColliders` changes the scalpel, suction, applier, clamp, and pad colliders to triggers while held, and restores their original solid/trigger state when the last grab point is released or cancelled. Original grab sensors remain triggers. Concave mesh colliders are disabled while held and restored on release. Visible skin and the main digestive, urinary, cardiac, and lung meshes retain solid colliders; peripheral nerves are excluded. Abdominal-wall colliders have the same cutout as the access-window shader, and the fitted incision patch/retracted flaps have their own colliders.

In phase 4, overlapping the clamp with any part of the applier automatically attaches it to the articulated tip, including trigger contacts while held. Loading needs no trigger press, coupling-point alignment, or angle check, and can transfer a clamp held in the other hand. A mounted clamp stays locked when the trigger, lever, or hand grip is released away from a valid ghost. Matching the pedicle ghost automatically places and snaps it to that pose, using the configured position/angle/span tolerances. After withdrawal, contact recaptures the closed clamp. The recaptured clamp can be returned only by matching the return ghost in its original tray cradle; it can also be reapplied to the pedicle ghost. A released clamp must separate from the applier before contact can load it again. Controller trigger input supports Meta, Unity XR/OpenXR, and the legacy OVR fallback.

`Tools/Surgery/Run DCL Tool Contact Checks` opens an isolated patient fixture and uses actual Meta pointer events to verify solid anatomy, the open incision, held trigger colliders, solid contact after release, trigger-based clamp loading, ghost-only placement, recapture, and ghost-only tray return. Results are written to `Library/dcl-tool-contact-checks.txt`.

Main scripts:

- `ScalpelCutter`: Meta held-state gating and blade sweeps.
- `SurgeryCuttingSystem`: registration, profile defaults, scheduling, caches, budgets, and falling pieces.
- `CuttableTissue`: per-part state, pressure, spring recovery, and transactional commits.
- `FiniteMeshCutter`: finite-volume triangle clipping and interior faces.
- `TissueGeometry` / `TissueSpatialIndex`: mesh attributes, connectivity, and local triangle BVH.

`BakeClothMesh.cs` is now wrapped in `UNITY_EDITOR` so its existing UnityEditor references do not enter the Android player compilation.

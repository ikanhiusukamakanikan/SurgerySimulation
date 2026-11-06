# Scalpel cutting for MainScene

`MainScene` is already wired. After Unity imports the scripts, enter Play mode or deploy a development build to the headset, grab **Scalpel** with a hand, and drag the cyan **Blade Heel → Blade Tip** edge across an active tissue surface. No controller button is required. Dropping the scalpel disables cutting. Large tracking jumps are ignored.

The blade markers were placed against the existing `Scalp.fbx` geometry at its current scale. Select Scalpel to inspect the cyan edge gizmo. Recalibrate these two child transforms if you replace or reshape the tool.

The blade is the `Scalpel/10` child, with its own scale, rotation, and position. Marker coordinates are expressed in the **Scalpel root's local space**, after applying that child transform. The previous untransformed blade coordinates were incorrect; both the scene and setup command now use the corrected edge. An exact legacy marker pair is migrated automatically, while custom marker positions are preserved.

The scalpel now uses Meta's **GrabFreePhysicsTransformer**, a dynamic Rigidbody with continuous collision detection, a narrow solid capsule on the **Blade Collision** child, and a separate box on **Handle Collision**. The original large trigger remains available for hand grabbing. **Kinematic While Selected must stay disabled**; changing only this flag without a physics transformer is insufficient. `ScalpelCutter.ConfigurePhysicsGrab()` applies the configuration automatically before grabbing starts, and the scene stores it explicitly. While held, the physical tool can lag behind the real hand when blocked by an object.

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
- Bone cannot be cut. A nearby body collider blocks the dynamic blade, but hand tracking provides no physical force feedback to the real hand. This system moves the virtual tool using physics; it does not forcibly move the user's tracked hand. Abrupt tracking jumps and extreme pushing can still exceed the physics solver's limits.
- Open, overlapping, or non-manifold imported geometry can limit the quality of a wound or its separation. Unsupported closed boundaries and resource-limit operations are rejected transactionally. `CuttableTissue.LastCutResult` exposes the geometry result.
- Anatomy meshes must remain readable. The HumanModel FBX importer has **Read/Write enabled**, which retains an additional CPU mesh copy. Original FBX meshes are never edited at runtime.

Unity compilation, geometry tests, representative real anatomical meshes, and Play Mode physics have been checked. **Quest 2 / Quest 3S frame time and hand alignment still require testing on a device.** Use a development build and the Unity Profiler before increasing budgets. The existing 1.4 million triangle anatomy rendering cost is separate from the cutting system.

## Maintenance and checks

`Tools → Surgery → Prepare MainScene` can recreate missing setup and defaults, including physical grabbing. It preserves existing profile assets and marker positions. `Tools → Surgery → Run Geometry Checks` runs deterministic checks for finite incisions, separation, cap winding, hollow lumens, UVs, transformed/mirrored geometry, repeated cuts, resistance, and piece limits.

`Tools → Surgery → Run Grab Collision Checks` opens an isolated Play Mode test scene after offering to save unsaved work. It sends Meta hover/select/move events through the actual grab transformer and checks physical blocking, skin cutting while held, bone blocking, swept-interior detection, cold-cache contact replay, and release gating. The result is written to `Library/scalpel-contact-checks.txt`. Reopen MainScene after the test.

Main scripts:

- `ScalpelCutter`: Meta held-state gating and blade sweeps.
- `SurgeryCuttingSystem`: registration, profile defaults, scheduling, caches, budgets, and falling pieces.
- `CuttableTissue`: per-part state, pressure, spring recovery, and transactional commits.
- `FiniteMeshCutter`: finite-volume triangle clipping and interior faces.
- `TissueGeometry` / `TissueSpatialIndex`: mesh attributes, connectivity, and local triangle BVH.

`BakeClothMesh.cs` is now wrapped in `UNITY_EDITOR` so its existing UnityEditor references do not enter the Android player compilation.

# Patient breathing

The DCL controller automatically creates a patient breathing rig when the scene initializes. Start Practice or Assessment to animate respiration. The current attempt's `DclPatient.respiratoryRate` drives both body motion and the monitor's RESP trace through one continuous respiratory clock.

## Animation and settings

Select `Assets/Resources/Dcl/Default Scenario.asset` and expand **Patient breathing**:

| Setting | Default | Meaning |
| --- | --- | --- |
| Enabled | true | Enable the body presentation; the respiratory clock and monitor still work when disabled |
| Inspiration fraction | 0.4 | Fraction of the illustrative cycle used to inhale |
| Chest rise | 0.006 m | Peak anterior sternum motion |
| Lateral expansion | 0.003 m | Thorax control translation to each side |
| Lung expansion | 0.045 | Uniform fractional expansion around each lung's shared root pivot |
| Diaphragm travel | 0.012 m | Caudal movement at inspiration |

The lungs expand and return around shared left/right pivots, keeping the lobes and their children together. The diaphragm descends and slightly flattens, then returns. Ribs, cartilage and sternum use small coordinated translations/rotations. Chest skin and the scene's baked `Cloth` drape follow the same phase, with a smooth falloff near the neck, sides and abdomen. These are authored visual amplitudes rather than measured physiology or ventilator controls.

The clock accumulates respiratory cycles using RR/60. Changing RR preserves phase. Smooth inspiration and expiration meet at zero-velocity endpoints. RR zero produces a resting chest and a flat RESP signal. Pause, menus and stopped/completed sessions freeze respiratory time; retry resets phase. ECG and pleth retain their existing heart-rate timebase.

## Runtime cost and ownership

- One controller updates six shared controls: two lungs, two thorax groups, sternum and diaphragm.
- The model's chest skin regions and baked drape are combined once by material into one `SkinnedMeshRenderer`, using four bones. There is no per-frame vertex upload, CPU mesh baking or mesh normal recalculation in player breathing code.
- Original meshes, materials and UVs are retained. Generated meshes and controls are owned runtime objects. Suspending or disposing restores source renderers and the original anatomy hierarchy, local poses and sibling order.
- Visibility culling remains enabled and the skinned bounds include the configured movement envelope. Repeated identical poses, including paused poses, skip transform writes.
- Lung colliders follow their shared controls. Two simple kinematic chest capsules provide approximate moving contact without rebuilding the entire high-resolution skin collider every frame. These are collision approximations, not a deformable chest-wall solver.

The existing model has GPU skinning enabled. The rig metrics file records the actual combined vertex/material counts. Material slots still require rendering work; combining renderers does not make all materials one draw call.

## Surgery and hand interaction

Respiratory skin influence is exactly zero below the thoracic boundary above the xiphoid and fitted operative window. The incision patch, retracted flaps, liver targets, packing targets and Pringle calibration keep their existing authoritative geometry and motion systems. Hand retraction continues to update `CuttableTissue`; breathing does not overwrite its vertex arrays or move its reference frame.

This is a regional breathing presentation. It does not model airflow, lung pressure, volumetric tissue mechanics or respiratory displacement of abdominal organs. The scene's baked operating drape is supported; an independently simulated cloth solver would need its own coupling.

## Validation

**Tools > Surgery > Check Patient Breathing** runs against an additive copy of the open MainScene, preserving unsaved edits. It checks cycle timing/rate changes, shared monitor phase, five lung lobes, diaphragm direction, GPU skin deformation, pinned operative vertices, immutable source mesh identities, pause, stop, retry, repeated poses and hierarchy restoration. Screenshots show forced maximum inspiration and expiration for inspection.

The existing **Check Retraction Four Phase Regression** and **Check Contact Finger Retraction** commands also run with breathing enabled. Results and source hashes are stored here.

Validated in Unity 6000.4.6f1 against the current MainScene:

| Check | Result |
| --- | --- |
| Breathing Play Mode checks | PASS, 4,314 assertions |
| Existing four-phase procedure | PASS, 230 assertions |
| Existing safety checks | PASS, 100 checks |
| Existing finger/contact retraction | PASS, 41 assertions |
| Android player C# compilation | PASS; runtime breathing included, editor checks excluded |

The scene produces six shared controls, five animated lung lobes and 52 grouped anatomy roots. The generated skin/drape surface replaces 42 source renderers with one skinned renderer, 16 material slots and 20,118 vertices. Maximum measured chest/drape displacement at the default settings is 6.357 mm; all 7,223 sampled operative-region vertices remain fixed (0.000000 mm measured displacement).

Physical headset validation is still required for perceived amplitude, stereo appearance, tracking and sustained Quest frame time. Android script compilation does not produce an APK or establish headset performance.

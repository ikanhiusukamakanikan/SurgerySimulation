# Contact based finger retraction

The DCL scenario now creates `DclContactRetraction` when it initializes. No scene rebuild or added hand gesture action is needed. Both Practice and Assessment use the same contact mechanics once the assisted opening is complete.

## Player interaction

- Touch with a fingertip, finger segment or palm to push a local surface inward.
- Place any finger against the inner wound edge or the side/underside of an exposed organ, then move it to retract the contacted tissue. Thumb, index, middle, ring and little finger are supported on both hands. Pinch state and controller buttons are never queried.
- A finger stays associated with its original bone segment while hooked. Move away from the contact face, slip out of the edge, or exceed the configured reach to release it. Tissue returns through damped springs.
- A palm can push but cannot acquire a sticky hook. Top-surface finger touches also remain push contacts.
- Pause, menus, stop, assistance motion and invalid hand tracking release hooks. Pause freezes the current geometry; after resuming, released tissue relaxes toward its rest pose.
- A hand selecting an instrument through the existing HandGrabInteractor does not also manipulate tissue. The other hand remains available.

## Configuration

Select the scenario profile (`Assets/Resources/Dcl/Default Scenario.asset`) and expand **Contact based finger retraction**. Defaults are prototype interaction settings, not measured tissue properties.

| Setting | Default |
| --- | --- |
| Enabled | true |
| Finger radius | 6.5 mm |
| Palm radius | 18 mm |
| Local influence radius | 55 mm |
| Maximum skin displacement | 30 mm |
| Maximum organ displacement | 30 mm |
| Maximum push target | 12 mm |
| Release gap | 14 mm |
| Finger slip allowance | 25 mm |
| Tracking jump release | 120 mm/frame |
| Spring stiffness / damping | 180 / 28 |

## Implementation

Tracked Meta Interaction SDK hand joints define three collision capsules per finger and a palm contact volume. The system uses capsule/mesh penetration queries and verified surface intersections for thin, open wound walls. Queries operate on patient colliders and do not add physical forces to tools or the environment. Confidence loss invalidates the relevant hand's contacts.

`DclRetractionPatch` follows connected mesh edges within the influence radius. It preserves the cutter's current tissue islands; neighboring disconnected cut surfaces do not share influence. Original render seams are joined only within an island.

Deformation uses the authoritative `CuttableTissue` geometry and owned runtime mesh. Multiple finger contributions blend, outer skin boundaries stay pinned, and authored packing, compression and pedicle target areas are held at their support positions. The spatial index includes the expanded displacement envelope so blade queries can find moved triangles. Collision meshes and the wound rim follow deformation using the existing throttled collider update path.

The displacement cap is also limited to 55% of the influence radius to reduce sharp local folds. Pinning and blending can make the actual displacement smaller than the configured maximum.

Organ interaction bends and displaces a local patch while the surrounding mesh stays attached. It does not solve volumetric tissue mechanics, organ self collision or full organ-to-organ soft-body contact. The cut mesh remains authoritative; pending geometry jobs and assistant motion release contact constraints before changing geometry or pose. New attempts clear contact state and restore source meshes.

## Verification

Unity 6000.4.6f1, 7 December 2026:

| Check | Result |
| --- | --- |
| Actual skin/organ collision fixtures, all fingers, two hands, press/lift/release, world scale, pause/stop/reset and cut-island separation | PASS: 41 assertions (`play-checks.txt`) |
| Existing full incision → evacuation → packing → Pringle workflow, pause, restart and session export | PASS: 230 assertions (`four-phase-checks.txt`) |
| Existing injury, safety, terminal stop, warning and report checks | PASS: 100 safety checks within the regression (`safety-checks.txt`) |
| Android player C# assemblies, including Meta hand joint calls | PASS (`android-checks.txt`); no APK generated |
| Whitespace/error check | PASS: `git diff --check` |

The Android check also caught and fixed existing player callbacks referencing an Editor-only test flag. Focus and pause callbacks now guard that reference with `UNITY_EDITOR`; their Editor behavior is preserved.

**Tools > Surgery > Check Contact Finger Retraction** runs synthetic tracked-finger poses against the real scene's skin and organ colliders. **Check Retraction Four Phase Regression** runs the existing committed-incision, evacuation, packing, Pringle and safety suite with retraction enabled.

The check runner saves an additive copy of the open MainScene, preserving unsaved edits. It disables the original roots only during Play Mode and removes its own temporary copy afterwards. Screenshots and check results are stored in this folder.

Physical headset validation is still required for reach, hand-source selection, tracking jitter, stereo readability and Quest frame time. The desktop contact fixtures verify geometry and lifecycle behavior; they do not establish medical fidelity or measured headset performance.

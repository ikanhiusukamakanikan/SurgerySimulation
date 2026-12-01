# Organ blood splatter decals

Unity 6000.4.6f1, 24 November 2026. Starting phase 1 enables the organ tint, liquid blood and 128 splatters using the supplied `bloodsplatter.png`. Widths vary from 2–10.5 cm, with per-stamp opacity of 55–100%, varied aspect ratios and rotations. Both the organ tint and the splatter opacity multiplier begin at 50% strength and fade to 20% as suction reaches the configured evacuation target. The blood remains hidden in briefing and is naturally occluded by intact skin. Configuration is under **Organ Blood Splatter Decals** and **Organ Staining During Evacuation** in Default Scenario.

The visual change follows actual remaining particle blood, with a smooth transition across the required drainage fraction. With the default 60% drainage target, the checkpoints are:

| Blood removed | Organ bloodiness | Splatter opacity multiplier |
| --- | --- | --- |
| 0% | 50% | 50% |
| 30% | 35% | 35% |
| 60% or more | 20% | 20% |

Time and suction in empty space do not clear the tint. Accepted new bleeding darkens it again. The material effect uses temporary property blocks, preserving anatomy textures, original material assets, transparency and unrelated renderer overrides. Hide/reset/disposal restores the original properties, and disabling the session restores the patient materials until the session resumes.

Receiver discovery includes organ materials and internal organs such as the pancreas, duodenum, gallbladder, kidneys, bladder, mesocolon and adrenal glands. Each eligible organ gets a placement pass before additional area-weighted and fluid-adjacent splashes. Sampling organ triangles and projecting along their normals reaches sidewalls and deeper anatomy that a downward ray misses. Centres remain inside the abdominal region; covered stains become visible when the receiving organ is exposed. The generated mesh is independent of the receiving material's shader.

Each stamp clips the receiving organ's actual triangles to the projection footprint and depth. Batched meshes follow the receiver's transform and are hidden with the anatomy/session. This avoids floating quads and does not require a URP decal renderer feature. The original PNG pixels are unchanged; import settings use a linear, clamped mask without alpha dilation. The saved Resources material directly references the original texture and the dedicated URP shader.

The stain, cavity liquid, droplet and collision-mark materials use smooth wet surfaces (0.92–0.94 smoothness) and enabled PBR clear coat. The old cavity shader set coat values without enabling the coat calculation; the droplet/mark shader now uses URP PBR lighting, including additional lights and environment reflections. Moving droplets, streams and collision marks can sample a local reflection probe.

Runtime and Editor scripts compile. The isolated Unity fixture passed 80,230 checks on the actual patient FBX, including real suction through the 50% / 35% / 20% staining checkpoints, empty-space suction, new bleeding, configurable drainage targets, material preservation, hide/resume and reset. The default generated 128 stamps on 38 receivers with 38,902 vertices. 1,572 of 1,574 sampled decal vertices matched receiving surfaces within the tested offset tolerance; initial per-stamp opacity ranged from 0.552 to 0.998 before tint and bloodiness multiplication. Both Forward and Forward+ rendered without blood shader errors. Separate [Play Mode checks](lifecycle-checks.txt) verify parent disable/enable, multiple material slots, property-block restoration and disposal. Phase-1 activation through the actual scenario controller is included in the [packing revision checks](../PackingRevision/checks.txt). See [check output](checks.txt), [receiver coverage](coverage.txt), [fixture source](DecalChecks.cs), [lifecycle fixture](StainingLifecycleChecks.cs) and [source hashes](source-sha256.json).

Actual Unity previews: [before suction](before-suction.png), [halfway to the target](half-cleared.png), [after reaching the target](after-suction.png), and [surface staining without liquid](stains-only.png). The fixture uses simplified anatomical materials and lighting, and isolates unrelated XR/bleeding integration; these images do not establish MainScene lighting or physical headset appearance. Raw fixture scripts and logs are under `Library/CavityBloodValidation` (`unity-moderate-staining.log`, `unity-staining-lifecycle.log`). The saved fixture sources run as `DecalChecks.Run` and `StainingLifecycleEntry.Run` in that isolated project. Full UI/XR flow and device performance were not rerun for this visual change.

Light residual stains remain after successful evacuation. Drainage scoring still uses the particle simulation's amount. Restarting an attempt restores the initial heavy bloodiness and regenerates the stains; re-enter Play Mode after importing the code/assets.

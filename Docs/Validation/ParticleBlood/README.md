# Particle blood validation

24 November 2026, Unity 6000.4.6f1. Blood presentation and simulation start in phase 1. Particle amounts and positions remain the liquid state; suction becomes available with the open cavity in phase 2.

- Burst jobs: gravity, neighbour pressure/density relaxation, cohesive free surfaces and viscosity at 60 Hz.
- Anatomical contact: actual patient organ and omentum mesh colliders, cached from the anterior side. Wet surface adhesion reduces sliding, separation and flow over steep edges. Adhesion releases locally around suction ports; suction elsewhere does not unstick distant patches.
- Rendering: a sparse, smooth metaball surface reconstructed from particle snapshots on a background worker. No shader-driven fake surface motion. Close particles merge visually; independent droplets and gaps remain independent.
- Suction: local attraction into the fenestrated guard, followed by removal of actual particle amounts. Distant patches are not drained by a local contact. The default target remains 60%.
- Defaults: 768 particles, 3 mm radius, viscosity 36 and surface adhesion 0.85, with 15 Hz surface reconstruction. Particle count/radius/viscosity/adhesion/suction reach/visual refresh are exposed in Default Scenario. Persistent solver buffers are released on teardown.

The thicker preset uses stronger neighbour velocity coupling, damping and surface attachment. In the actual-patient fixture, average particle displacement over one second fell from approximately 7.79 cm with viscosity 12 / adhesion 0 to 2.91 cm with viscosity 36 / adhesion 0.85. Both retained their full initial mass. See [comparison](thickness-comparison.txt). This measures movement in the fixture, not headset frame time or a physical viscosity calibration.

Suction containment now explicitly checks that each ray hit lies before the port. The scaled patient colliders can return a triangle beyond the requested endpoint; counting it would incorrectly block surface blood because of tissue underneath the nozzle. Regression checks cover surface collection and true obstruction inside tissue.

The final isolated Unity fixture passed particle movement, local removal, distant-patch retention, upward suction attraction, inside-tissue obstruction, empty-space rejection, conserved amounts, added bleeding, pause, reset, native-buffer disposal and 60% completion. Runtime and Editor assemblies also compile against the project's existing references. The existing full-procedure regression was updated for visiting actual fluid particles, but the full UI/XR procedure was not rerun in this session.

The fixture uses the project's HumanModel FBX, operative scale/orientation, abdominal-access code and fluid implementation. DclArt, unrelated vessel-bleeding integration and the XR scenario controller are isolated fixture stubs. Anatomical materials were simplified for geometry inspection; these images are not a verification of MainScene's lighting, UI, physical controller handling or final headset appearance.

Actual Unity renders: [initial scattered blood](initial.png), [motion and local aspiration](local-drain.png), [suction attraction](suction.png), [remaining particles after reaching the target](residual.png). The suction instrument itself is not drawn in this isolated fixture.

[Check output](checks.txt) includes the measured host time for the fixture. This is not a headset frame-time benchmark. [Source hashes](source-sha256.json) identify the verified fluid implementation. Final raw Unity log and fixture scripts are under `Library/CavityBloodValidation`. No new fluid package was installed; the solver uses the project's existing Burst, Collections and Mathematics dependencies. Headset stereo/performance testing remains outstanding.

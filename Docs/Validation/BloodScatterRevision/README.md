# Scattered blood drops for phase 2

1 December 2026, Unity 6000.4.6f1.

The initial liquid is distributed across up to 16 separate drops per anatomical region (96 total), using exposed organ surface samples with gaps between drop centres. Each drop starts in one shallow layer. The particle radius is now 2.5 mm, and splatter widths are 8–45 mm. The initial amount, 768-particle budget, aspiration rate and 60% evacuation target are preserved.

Static surface adhesion keeps settled drops from slowly sliding into a shared pool. Adhesion releases locally near suction ports. The extra suction attraction reach is 18 mm instead of 45 mm, so the player must visit the scattered drops.

The actual-patient isolated Unity fixture measured 86 disconnected drops at initialization and after 30 seconds of settling. The largest connected patch held 3.1% of the blood. Ten seconds of stationary suction then removed 3.26% of the initial amount. Local collection, upward attraction, remote-drop retention, obstruction, pause, conservation, inflow, reset, drainage completion and native-buffer disposal passed. See [particle checks](particle-checks.txt), [stationary suction measurement](stationary-suction.txt), [settled drops](settled-drops.png) and [stationary suction](stationary-suction.png).

The fixture uses the actual patient FBX and blood implementation with simplified anatomical materials and isolated scenario/XR stubs. [ParticleChecks.cs](ParticleChecks.cs) preserves the fixture entry point; the shared separation assertions live in `Assets/Script/Surgery/Tests/CavityBloodScatterChecks.cs`. These Editor results do not measure headset appearance or performance.

The full MainScene four-phase regression passed 117 assertions, including the separation check after 2.25 seconds of phase-2 settling, held-tool suction, clot disposal, packing, Pringle control, final residual suction, pause and restart. MainScene also retained 86 drops with a largest patch of 3.1%. See [four-phase checks](four-phase-checks.txt) and the [phase-2 field render](phase2-field.png). Raw logs are `Logs/ScatteredBloodFinalFixture.log` and `Logs/ScatteredBloodExposedOrgans.log`.

The runtime particle solver and surface reconstruction retain their existing pooled buffers and asynchronous mesh updates. [Source hashes](source-sha256.json) identify the implementation used for validation.

# DCL penalties and stop-state verification

Verified 12 November 2026 with Unity 6000.4.6f1 on Windows, using the isolated project under `Temp/BloodChecks/UnityProject`. The user's open Editor/project was not used as a test scene.

| Check | Result |
| --- | --- |
| Real MainScene four-phase regression plus safety extension | PASS: 197 assertions, including 71 safety checks |
| Original two-phase option | PASS: 91 assertions |
| DCL scoring/localization | PASS: 230 assertions |
| Mesh geometry | PASS: 476 assertions |
| Existing blood effect | PASS: 33 play checks and blood geometry checks |
| Runtime and Editor C# compilation | PASS; existing obsolete-API warnings in the old blood test remain |
| Android player scripts and resource/shader bundle | PASS: final sources, penalty profile and phase assets for Vulkan/OpenGLES3 |
| UI visual inspection | PASS: warning, bars, shared scale, details and paging; overlapping detail text was corrected |

The safety extension exercises actual committed skin and liver cuts, secondary blood conservation, an actual applier/clamp closure on the wrong liver structure, terminal freeze, inability to resume a stopped attempt, restart, clot release, sustained obstruction, operative pad rejection, forbidden packing, excess pads, explicit declarations, inventory, timer escalation, incident deduplication, weighted sorting, zero-floor safety and unavailable assessment. Timers are advanced in the harness rather than requiring a multi-minute real wait for every threshold.

The final four-phase log is `Temp/DclWork/penalty-release-final.log`; Android is `penalty-release-android.log`. Other regression logs are `penalty-two-phase-final.log` and `penalty-blood-final.log`. Unity's unrelated Editor Search indexer logged an `ArgumentOutOfRangeException` at startup; it did not prevent the checks from completing. The final feature run has no Surgery runtime exception. `source-sha256.json` records the checked source files; all 20 runtime/test C# files match the verified isolated copy.

## UI captures

These captures are test fixtures, not a learner's clinical performance record. The all-rule chart deliberately supplies one incident of each type to exercise sorting and paging.

- [Terminal warning](dcl-penalty-warning-preview.png)
- [Highest Penalty Occurrence](dcl-penalty-chart-preview.png)
- [Incident details](dcl-penalty-detail-preview.png)
- [Stopped session results](dcl-penalty-stop-preview.png)

## Remaining validation

Quest 2 / Quest 3S tracking, controller/hand input on hardware, stereo readability and sustained frame time require headset testing. The desktop harness uses the real interaction code with simulated held states. Point weights, geometry/depth tolerances and occlusion thresholds remain editable prototype training measures requiring clinical review; they are not mortality/ischemia predictions or clinical certification.

See [implementation and configuration](../../../Assets/Script/Surgery/DCL_SAFETY_README.md) and [penalty rubric](../../Plans/DCL-Penalty-Rubric.md).
# UI update

The authored UI now uses four overview bars and a separate paginated incident analysis. Current UI screenshots and checks are in [DclUi](../DclUi/README.md); the older captures below document the original penalty implementation.


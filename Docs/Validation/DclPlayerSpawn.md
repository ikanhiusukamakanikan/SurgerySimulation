# DCL player spawn locations

`MainScene` connects the Camera Rig's `DclPlayerMovement` to the existing
`Spawn/Spawnpoint` and `Spawn/SimulationStartpoint` transforms. The scenario
controller also has an explicit reference to that movement component.

- Initial scene entry and Main Menu navigation use `Spawnpoint`.
- Starting the procedure from the patient screen in either Practice or Assessment
  uses `SimulationStartpoint`. The mode reminder, quiz and patient preview stay at spawn.
- Completing either procedure variant, stopping a simulation, and confirming a
  return to Main Menu return the player to `Spawnpoint`.
- Pausing or cancelling the exit confirmation does not teleport the player.

The markers are authored at the Camera Rig origin height, matching the scene's
existing rig position. The menu marker supplies the heading on initial scene entry.
Moving to the operation or returning to Main Menu preserves the current view rotation.
The movement component converts their height to a native Meta feet destination,
retains the configured height offset (including synthetic crouch), clears velocity,
and lets `FirstPersonLocomotor` synchronize the capsule, tracked head and rig.
Native ground snapping remains active. Marker transforms themselves are unchanged.

Validation: runtime/Editor compilation and Android player compilation pass.
`Tools > Surgery > Run Player Spawn Checks` runs 84 deterministic checks using
the actual Meta locomotor without a headset. These cover both mode starts,
completion, menu/exit routing, tracked-head offset/yaw, repeated teleports, velocity,
crouch and missing-marker safety. Results are recorded in
`DclPlayerSpawn-results.txt`. Full patient-scene and physical headset interaction
were not exercised by the isolated checks.

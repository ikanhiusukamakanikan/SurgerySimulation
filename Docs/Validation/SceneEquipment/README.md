# Scene equipment replacement

Validated in Unity 6000.4.6f1 with the actual MainScene FBXs, patient and Meta XR interaction components, using an isolated project under `Library/DclToolValidation/Project`.

## Delivered behavior

- All 12 individual SurgicalTools children support physics pickup, hand grab and controller grab. Their shared FBX origins are wrapped with centred pickup bodies while preserving the placed meshes. Only the original cutting scalpel has a cutter.
- Only the Suction handpiece moves within SuctionMachine. Container and Connector remain fixed. The working nozzle is calibrated opposite SuctionEnd, and BloodFill rises from its original bottom as blood is collected.
- Two simulated mesh tubes connect SuctionEnd to ContainerStart and ContainerEnd to ConnectorEnd. Position-based gravity and collision queries keep them against scene geometry; no joints or endpoint forces restrict the player's reach. The misspelled scene marker ConnecterEnd is now ConnectorEnd.
- The imported Bowl is the clot disposal target. Its compound collision leaves the interior open. Released clots remain visible, settle, lock against further pickup and become contents of the movable bowl. Each clot is counted once. Reset empties the bowl and restores the original inventory.
- UI gating, pause, recover and scenario cleanup include the new instruments. Pause snapshots sort the current hierarchy so the bowl restores before its deposited child clots. Original FBX parenting and materials are restored on cleanup.

## Checks and evidence

`Tools > Surgery > Run Scene Equipment Checks` runs the committed [Play Mode fixture](../../../Assets/Script/Surgery/Tests/DclEquipmentPlayChecks.cs) via its [Editor entry point](../../../Assets/Script/Surgery/Tests/Editor/DclEquipmentChecks.cs). The test restores the previously open scenes after Play Mode when run interactively.

The [equipment result](equipment-checks.txt) covers actual Meta pointer select/release events, collider cooking and table support, both hose anchors, a 2.5 m unrestricted handpiece move, hose collision against a separate solid platform, automatic particle aspiration and volume conservation, all four real clots in the bowl, UI locks, pause/resume, reset and hierarchy cleanup. [Overview](equipment-overview.png) and [bowl contents](equipment-bowl.png) are renders of the imported equipment with its runtime materials; the unrelated room renderers are hidden for the previews.

The authored UI flow also checks actual scenario startup and that all 12 instruments are disabled on the Main Menu and enabled in the clinical view. See [UI result](ui-flow-checks.txt).

Both runtime and Editor C# assemblies compile. Raw logs remain under `Library/DclToolValidation/unity-equipment*.log`. A Unity Editor SearchDatabase indexing exception is unrelated to the equipment checks. This desktop validation does not establish headset grab comfort, stereo appearance, sustained frame time or thermal performance.

Source hashes in [source-sha256.json](source-sha256.json) identify the final files. The source scene remains in the user's workspace; validation operates on a separate copy and does not save changes back to MainScene.

# Authored DCL UI

Open `Assets/Scenes/MainScene.unity` and enter Play. The scene contains a saved **DCL UI** prefab instance. All panels, images, text, buttons, sliders, bar slots and popups already exist before Play. `DclProcedureUi` binds data and navigation; it does not construct the layout.

## Edit the design

| Asset | What to change |
| --- | --- |
| `Assets/UI/Dcl/Prefabs/DCL UI.prefab` | Eight screens, three modals, positions, sizes, colors, labels and interaction targets |
| `Assets/UI/Dcl/Prefabs/Button.prefab`, `Card.prefab`, `Stat Card.prefab` | Reusable authored components |
| `Assets/UI/Dcl/Sprites` | Replaceable PNG template shapes and icons |
| `Assets/UI/Dcl/Sources` | Editable SVG sources for the template artwork |
| `Assets/UI/Dcl/Content/Learning Book.asset` | Fourteen single-page lessons, bilingual titles/body, illustration and clinical-source field |
| `Assets/UI/Dcl/Content/Case Study.asset` | Question list, ten-question count and 80% threshold |
| `Assets/UI/Dcl/Content/Questions` | Ten editable ABCD ScriptableObjects, correct-answer index 0–3 and bilingual explanations |
| `Assets/UI/Dcl/Tutorials` | Replaceable screenshots of the actual prototype field |
| `Assets/UI/Dcl/Audio/DCL Audio.mixer` | Master, BGM and SFX buses |
| `Assets/Assets/Font/PlusJakartaSans-VariableFont_wght SDF.asset` | Supplied font, used by every UI label |

Change an Image's **Source Image** to replace a sprite. Panels use sliced sprites; keep or configure the new sprite's borders in Sprite Editor. Text remains independent of images. Resize the corresponding BoxCollider when resizing an interactive control; the collider provides ray and fingertip input. Button command/argument are editable on `DclUiAction`. Existing controls retain their design overrides when data refreshes.

Edit non-data captions on `DclUiLabel` (Indonesian/English). Keep presenter text references assigned. Images and TMP labels are ordinary authored uGUI components, so they can be selected in Prefab Mode. Do not add a second UI prefab or EventSystem to MainScene.

Indonesian mode names are **Mode Belajar**, **Studi Kasus**, **Mode Latihan** and **Mode Ujian**. Runtime reminders, clinical titles, result states and phase names follow the same language selection. Patient Details displays **Laserasi Hati Ringan** with the italic English term **Superficial Liver Laceration** in Indonesian, and the English diagnosis in English. The session report records the same injury name.

The practice tool pointer is the separate `Assets/Resources/Dcl/Tool Waypoint.prefab`, instantiated once per session. Its RawImage references `Assets/Assets/ArrowPointer.png`; edit the prefab's `DclToolWaypoint` to change its height, target clearance and bob. Its URP shader faces each eye in view space and uses normal transparent rendering with depth testing. Meshes in front can occlude it; its canvas uses sorting order 0 without a sorting override, so it does not force itself above the existing UI. It has no collider or raycaster, and its graphic does not receive raycasts or UI masks. Assessment, paused sessions, menus and unavailable targets hide it.

The supplied font was prewarmed with UI characters and supports additional dynamic atlas pages. Its atlas is retained on build. Re-run **Tools → Surgery → Check Authored UI Assets** after changing content.

## Player flow

- **Learning:** one illustrated page at a time with proportion-preserving artwork and adjacent text, Next/Back, boundary buttons disabled.
- **Case Study:** ten ABCD questions; all require an answer before submission. Results show the actual score, 80% threshold and per-question explanation. Retry is allowed. Leaving the result discards answers and score; there is no quiz save, unlock history or operation-report field.
- **Practice / Assessment:** both show an advisory Case Study popup with Continue, Back and Open Case Study. A failed or skipped quiz does not block either mode.
- **Patient briefing:** one random English male identity aged 19–28 and one of five background paraphrases per attempt. Vitals are correlated fictional initial presentations for the operative liver-trauma case. Language changes do not reroll the patient. Start begins the clinical clocks and enables tool interactions.
- **Practice:** directed steps, ghost/arrow guidance, hint and assisted-opening presentation toggles. **Assessment:** procedural guidance and toggles are blocked in the controller as well as hidden in the UI. Required access assistance and safety warnings remain available.
- **Results:** Completed or Stopped, separate task score and safety index, active procedure time, top four weighted penalty bars, all-category incident analysis, recommendations and additional phase data. Analysis pages categories and shows one incident per detail page. No-error results show an empty-state message. A stopped session receives no completed task score or speed praise.
- **Menu Utama / Main Menu:** the result button opens Main Menu and teleports the player to the menu spawn point. Completing the procedure or opening Results keeps the player at the operation. **Retry:** starts a new patient briefing in the same mode without returning the player to spawn. Returning home during a live attempt opens a paused confirmation; confirming saves the stopped attempt and teleports to the menu.

Active time excludes the patient briefing, pauses and the existing bounded mandatory assisted-access intervals. Overview feedback targets are editable on the prefab's `DclProcedureUi`: 480 and 720 active seconds. These are prototype feedback values, not clinical pass/fail limits. Per-phase task scores retain their existing profile settings.

## Audio and input

Settings sliders control the real mixer parameters `MasterVolume`, `BgmVolume`, `SfxVolume`; zero mutes a bus. The click and suction route to SFX. Assign a music clip to the prefab's **BGM AudioSource** when available; its channel and volume control are ready. Only audio preferences use PlayerPrefs.

Use controller ray/index-trigger, tracked-hand ray/pinch or index-fingertip contact. Sliders accept ray drag and fingertip positioning. Editor mouse clicks use the same adapter. Modal overlays block controls behind them; menus and briefings lock clinical actions and scored time. Exit quits a player build; in Editor it stops Play Mode.

## Validation

- **Tools → Surgery → Check Authored UI Assets:** saved references, supplied font, sprites, content and mixer.
- **Tools → Surgery → Run Authored UI Flow Checks:** navigation, optional quiz, transient data, patient ranges, assessment restrictions, active time, safety warning, results and native ray/slider interaction. Captures appear in `Library/dcl-ui-*.png`.
- **Tools → Surgery → Run DCL Safety and Stop Checks:** full surgical sequence plus penalty and terminal-stop regression.
- **Tools → Surgery → Check DCL Android Scripts and Assets:** Android player assembly and Vulkan/OpenGLES3 asset/shader compilation; no APK is produced.

The Play Mode checks temporarily open MainScene and restore the previous Editor scene setup after leaving Play. Durable screenshots and check results are in `Docs/Validation/DclUi`. Hardware validation on Quest 2/3S remains necessary for stereo text readability, hand/controller switching, physical reach and frame time. The prototype does not measure tissue force or physiological response.

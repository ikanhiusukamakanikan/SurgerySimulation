# Authored UI validation

Unity 6000.4.6f1, MainScene, 12 November 2026. The UI is a saved prefab with replaceable PNG sprites and the supplied Plus Jakarta Sans SDF font. Runtime code binds the authored view.

| Check | Result |
| --- | --- |
| Saved UI references/content/font/mixer | PASS: 289 objects, 148 labels, 14 illustrated lessons, 10 valid questions, three mixer channels |
| Play Mode UI/navigation/data/input/layout | PASS: 2740 assertions, including every lesson/question and all 20 penalty categories in both languages |
| Four-phase clinical and safety regression | PASS: 197 assertions, including 71 safety/stop/incident checks |
| Android player scripts and UI/clinical asset bundle | PASS: Vulkan and OpenGLES3; final log `Library/DclUiWork/android-release.log` |

`check-results.json` contains check outputs. Final logs are `Library/DclUiWork/ui-release.log` and `clinical-regression-3.log`. `source-sha256.json` identifies the authored UI assets, supplied font, scene and Dcl runtime source at verification. The Play Mode suite uses synthetic incident and completion fixtures to preview result states; the screenshot score is not a clinical benchmark.

Representative actual Unity renders:

- [Main Menu](main-en.png), [Indonesian menu](main-id.png)
- [Learning book](learning-en.png), [incision lesson](learning-incision-en.png), [question](quiz-en.png), [quiz result](quiz-result-en.png)
- [Optional Case Study reminder](reminder-en.png), [patient briefing](patient-en.png), [clinical HUD](clinical-en.png)
- [Terminal warning](warning-en.png), [stopped overview](results-stopped-en.png), [completed overview](results-completed-id.png)
- [Penalty Analysis](analysis-en.png), [Recommendations](recommendations-en.png), [Additional Data](additional-en.png), [Settings](settings-en.png)

The input checks exercise native authored Buttons and Sliders through the ray adapter. No headset was available for physical reach, stereo readability, sustained frame time or real hand/controller tracking. Unity/Meta XR Simulator logs contain SDK initialization/shutdown and JobTempAlloc warnings; these runs do not establish performance on a Quest.

The Android check compiles player assemblies and an asset/shader bundle, including the saved UI, font, mixer, book, questions and clinical prefabs. It does not produce or install an APK.

See [editing and player controls](../../../Assets/Script/Surgery/DCL_UI_README.md).

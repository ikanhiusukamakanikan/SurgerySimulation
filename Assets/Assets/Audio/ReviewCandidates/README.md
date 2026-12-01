# Audio candidates for review

46 downloaded candidates in 20 categories, with 2–4 choices in every category. All are staged for review; none are assigned to scripts, scenes, prefabs, or SoundSO assets. Your existing `../main-menu-bgm.mp3` is unchanged.

Open `Review.html` in a browser for playback controls, filenames, durations, source links, and notes. You can also select any OGG/WAV file in Unity and preview it in the Inspector.

## Candidate groups

| Folder | Options | Suggested use |
| --- | --- | --- |
| `Ambience/Monitor` | 2 | Monitor-style beep alternatives |
| `Ambience/OperatingRoom` | 2 | Hospital room tone/corridor alternatives |
| `Surgery/Clamp` | 4 | Clamp close/release foley alternatives |
| `Surgery/ClotHandling` | 2 | Clot pickup/disposal wet foley alternatives |
| `Surgery/Incision` | 2 | Incision foley alternatives |
| `Surgery/Packing` | 2 | Packing pickup/placement fabric foley |
| `Surgery/SuctionAir` | 2 | Air-suction foley alternatives |
| `Surgery/SuctionFluid` | 2 | Liquid-suction foley alternatives |
| `Surgery/ToolGrab` | 2 | Instrument pickup foley |
| `Surgery/ToolTray` | 2 | Instrument/tray contact foley |
| `UI/Back` | 2 | Back/cancel |
| `UI/Click` | 4 | Button click |
| `UI/Confirm` | 2 | Confirm/start |
| `UI/Hover` | 4 | Button hover/highlight |
| `UI/PhaseComplete` | 2 | Procedure phase complete |
| `UI/ProcedureComplete` | 2 | Procedure/result complete |
| `UI/QuizCorrect` | 2 | Correct answer feedback |
| `UI/QuizIncorrect` | 2 | Incorrect answer feedback |
| `UI/SimulationStopped` | 2 | Simulation stopped |
| `UI/Warning` | 2 | General warning/penalty |

## Review notes

- The UI options are original OGG files from Kenney's Interface Sounds, UI Audio, and Music Jingles packs. Tool pickup/tray options also use Kenney Impact Sounds. The original pack pages declare CC0; the downloads use public mirrors pinned to repository commits.
- The 16 WAV files are decoded copies of lossy, mono, 80 kbps AAC browsing previews from the Sescape mirror. They are suitable for auditioning choices; converting to WAV does not restore the original source quality. Original Freesound source links, creator names, and per-recording CC0 metadata are in `manifest.json`. After selection, obtain original source audio for the final production assets.
- The surgery candidates are foley alternatives: fabric, kitchen cutting, fruit squelches, scissors, vacuum/industrial suction, and draining water. The beep options are designed tones. Their filenames and individual notes identify their origin so you can judge whether they fit the simulation.
- The hospital choices are empty-room ventilation and a hospital corridor, rather than a recording of a complete operation. Long takes retain their original sequence. Loop points, cuts, and loudness matching will follow your selection.
- `OriginalClinicalReferences.txt` lists actual operating-room suction recordings found during research. Those links are reference-only because direct downloads from their host returned HTTP 403; those recordings are not included among the 46 candidates.
- Your main-menu BGM is already supplied. Additional procedure music and spoken narration are outside this sound-effects shortlist; narration needs the final Indonesian/English script.

## Sources and licenses

All 46 selected recordings are marked CC0 1.0 by their source pack or individual mirror record. Creator and source information is retained for provenance. CC0 permits reuse without mandatory attribution; the source links remain available for review.

- Kenney Interface Sounds: https://kenney.nl/assets/interface-sounds
- Kenney UI Audio: https://kenney.nl/assets/ui-audio
- Kenney Impact Sounds: https://kenney.nl/assets/impact-sounds
- Kenney Music Jingles: https://kenney.nl/assets/music-jingles
- CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/
- Recording mirror and its preview-quality description: https://huggingface.co/datasets/Iuda/sescape-library
- UI mirror: https://github.com/GeorgeQLe/assets-sfx-ui
- Impact/jingle mirror: https://github.com/Mcamento8/open-game-sfx-index

`manifest.json` contains each file's source, license, download URL, duration, format, checksum, and review note. The `approved` fields remain false until you select the sounds.

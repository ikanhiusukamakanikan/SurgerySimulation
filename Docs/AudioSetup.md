# Sound Manager dan audio terpilih

Project memakai 28 file yang masih ada setelah review: BGM menu dan 27 efek/ambience. File tersebut sudah dimasukkan ke 21 SoundSO di `Assets/Resources/Dcl/Audio/Sounds`. File kandidat yang dihapus tidak masuk ke asset suara.

## Mengatur volume setiap rekaman

1. Pilih SoundSO yang sesuai di folder `Assets/Resources/Dcl/Audio/Sounds`.
2. Buka **Variations**. Setiap elemen memiliki **Clip** dan **Base Volume** sendiri.
3. Ubah **Base Volume** untuk menyeimbangkan satu rekaman terhadap variasi lainnya. Nilai 0 membisukan rekaman tersebut; nilai 1 memakai level penuhnya.
4. Ubah **Volume** pada SoundSO untuk menaikkan/menurunkan seluruh variasi dalam kategori itu bersama-sama.

Sebelum mixer dan fade, level AudioSource adalah **Volume SoundSO x Base Volume clip terpilih**. Contohnya, Volume 0.5 dan Base Volume 0.4 menghasilkan level 0.2. Slider Master/BGM/SFX pada UI tetap mengatur mixer sesudahnya. Perubahan Base Volume juga diterapkan pada loop yang sedang berjalan.

Level awal dibuat konservatif. Pada kategori dengan beberapa rekaman, rekaman yang lebih keras diberi Base Volume lebih kecil berdasarkan level aktifnya. File audio aslinya tidak diedit; kamu tetap bisa menyesuaikan semua nilai lewat Inspector.

## Variasi clip dan pitch

- SoundSO memilih satu rekaman valid secara acak setiap kali dimainkan. Kategori dengan satu file memakai file tersebut.
- Semua SoundSO SFX terpilih memakai **Pitch Range X = 0.95, Y = 1.05**. Pitch diacak lagi setiap pemutaran, termasuk bila kategorinya hanya memiliki satu clip.
- BGM, ambience, dan monitor mempertahankan pitch 1. Suction memilih pitch ketika mulai atau berganti antara state udara/cairan; satu loop tidak mengubah pitch di tengah putaran.
- Clip kosong atau referensi yang sudah dihapus dilewati. Asset dengan daftar variasi modern yang kosong seluruhnya tidak memakai daftar clip lama sebagai pengganti.

## Koneksi ke project

`Assets/Resources/Dcl/Audio/Default Sound Library.asset` menghubungkan setiap kategori ke SoundSO-nya. Prefab `Assets/UI/Dcl/Prefabs/DCL UI.prefab` sudah menunjuk library, BGM menu, dan klik terpilih. Manager dibuat otomatis dari prefab yang tersimpan di library ketika audio pertama dibutuhkan; kamu juga bisa menaruh prefab `Assets/UI/Dcl/Audio/Sound Manager.prefab` di root scene.

- Hover berbunyi saat tombol pertama kali disorot, dengan satu cue meskipun dua pointer VR menyentuh tombol yang sama.
- Klik, kembali, dan konfirmasi mengikuti command UI. Cue kuis benar/salah dipakai setelah submit berdasarkan hasil kelulusan, sehingga tidak membocorkan jawaban saat memilih.
- BGM menu mengikuti halaman menu/materi/hasil dan berhenti saat masuk tampilan klinis.
- `DclScenarioAudio` mengikuti event sesi untuk instrumen, packing, clamp, clot, insisi, peringatan, dan penyelesaian fase/prosedur.
- Suction memakai SoundSO udara/cairan sesuai state alat. Pemutaran prosedural lama sudah diganti, sehingga tidak ada lapisan suara suction ganda.
- Ambience dan monitor berbunyi selama prosedur aktif. Loop berhenti saat pause, simulasi dihentikan, atau komponen dinonaktifkan. Audio insisi berhenti saat tidak ada cut yang berlanjut.

Monitor memakai ritme dari file yang dipertahankan; frekuensinya belum digerakkan oleh nilai vital pasien. Rekaman panjang tetap memakai isi aslinya; pengaturan volume tidak memotong atau membuat sambungan loop baru.

## SoundSO yang digunakan

Angka dalam tanda kurung adalah Base Volume awal tiap rekaman. Volume kategori dapat diatur pada SoundSO yang disebutkan.

| SoundSO | Volume | Rekaman dan Base Volume |
| --- | --- | --- |
| `BGM Main Menu` | 0.35 | `main-menu-bgm.mp3` (1) |
| `AMB Operating Room` | 0.12 | `OperatingRoom_01_EmptyHospital.wav` (1) |
| `AMB Monitor` | 0.13 | `MonitorBeep.mp3` (1) |
| `SFX UI Hover` | 0.2 | `UI_Hover_03.ogg` (1) |
| `SFX UI Click` | 0.45 | `UI_Click_01.ogg` (1) |
| `SFX UI Confirm` | 0.45 | `UI_Confirm_01.ogg` (1) |
| `SFX UI Back` | 0.35 | `UI_Back_01.ogg` (1), `UI_Back_02.ogg` (0.7023) |
| `SFX Quiz Correct` | 0.45 | `Quiz_Correct_01.ogg` (1) |
| `SFX Quiz Incorrect` | 0.35 | `Quiz_Incorrect_01.ogg` (1) |
| `SFX Phase Complete` | 0.4 | `Phase_Complete_02.ogg` (1) |
| `SFX Procedure Complete` | 0.45 | `Procedure_Complete_01.ogg` (1) |
| `SFX Warning` | 0.45 | `Warning_02.ogg` (1) |
| `SFX Simulation Stopped` | 0.4 | `Simulation_Stopped_02.ogg` (1) |
| `SFX Tool Grab` | 0.35 | `Tool_Grab_01.ogg` (1), `Tool_Grab_02.ogg` (0.9164) |
| `SFX Tool Tray` | 0.35 | `Tool_Tray_01.ogg` (0.7579), `Tool_Tray_02.ogg` (1) |
| `SFX Incision` | 0.22 | `Incision_Foley_01_FruitSlicing.wav` (0.8521), `Incision_Foley_02_KnifeCutting.wav` (1) |
| `SFX Suction Air` | 0.1 | `Suction_Air_Foley_01_VacuumHose.wav` (1) |
| `SFX Suction Fluid` | 0.14 | `Suction_Fluid_Foley_02_SuctionVent.wav` (1) |
| `SFX Packing` | 0.2 | `Packing_Cloth_01_Comforter.wav` (0.1742), `Packing_Cloth_02_Nylon.wav` (1) |
| `SFX Clamp` | 0.28 | `Clamp_Foley_03_Scissors.wav` (0.6464), `Clamp_Foley_04_Scissors.wav` (1) |
| `SFX Clot Handling` | 0.28 | `Clot_WetFoley_01_Squelch.wav` (0.9604), `Clot_WetFoley_02_WatermelonSplat.wav` (1) |

## Pemakaian dari script

```csharp
using Surgery;

// Setiap panggilan memilih variasi dan pitch baru untuk SFX.
DclAudio.Play(DclAudio.Library.uiClick);
int handle = DclAudio.PlayAttached(DclAudio.Library.suctionAir, transform);
DclAudio.Stop(handle);
```

Untuk suara baru, buat asset melalui **Create > Surgery > Audio > Sound**, isi **Variations**, lalu atur Base Volume masing-masing clip. Atur Category dan Loop sesuai jenis audio.

## Validasi

Kompilasi seluruh assembly runtime dan editor diperiksa. Uji Play Mode terpisah memeriksa pemilihan variasi, batas pitch, volume per rekaman, perubahan volume loop, handle playback, pool, dan crossfade. Hasilnya ada di `Docs/Validation/Audio`.

Untuk mengecek binding pada project yang sedang dibuka, gunakan **Tools > Surgery > Check Selected Audio Assets**. Daftar file yang dipilih dan checksum-nya tersimpan di `Docs/Validation/Audio/SelectedAudio.json`.

# Pemulihan clamp/applier dan selang LineRenderer

Perubahan diuji dengan Unity 6000.4.6f1 pada salinan proyek terisolasi menggunakan aset MainScene asli.

## Clamp dan applier

Fungsi Recover sebelumnya melewati kedua alat ketika clamp berada dalam keadaan MountedOpen atau RecapturedOpen. Keduanya sekarang dipisahkan sebelum transform dipulihkan, sehingga masing-masing kembali ke posisi dan rotasi awal. Grab, collider clamp, serta pose rahang terbuka ikut dipulihkan. Alat yang dikembalikan diparkir kinematik agar tetap di tempatnya; event select Meta berikutnya membangunkan Rigidbody.

Saat fase 4 aktif, rakitan atau alat terpisah yang tidak dipegang otomatis dipulihkan jika jatuh lebih dari 80 cm di bawah frame operasi atau menjauh lebih dari 3 m. Alat di tangan dilindungi. Clamp yang menjepit pembuluh tetap berada pada pembuluh saat applier dipulihkan; riwayat kualitas dan durasi oklusi dipertahankan. Pause membekukan pemulihan otomatis. Tombol Recover menggunakan mekanik pemulihan yang sama tanpa mereset percobaan.

## Selang

Kedua koneksi tetap **SuctionEnd ke ContainerStart** dan **ContainerEnd ke ConnectorEnd**. Komponen DclHoseSimulation diganti dengan DclHoseLine. Setiap LineRenderer menggunakan material sumber **Assets/Assets/3D/Material/HumanModel/White matter.mat**, direferensikan melalui **Suction Hose Material** pada Default Scenario.

Kurva diperbarui dari posisi anchor setiap LateUpdate dengan lengkungan turun yang tetap. Tidak ada probe collider, Rigidbody, mesh tabung, simulasi gravitasi, tegangan atau velocity. Geometry yang bertumpang tindih tidak mendorong selang dan tidak memberi gaya pada mesin. Radius, Segments dan Slack pada DclSceneEquipment mengatur lebar/resolusi/lengkungan visual.

## Bukti

- [Pemeriksaan clamp](clamp-checks.txt): 121 assertion termasuk seluruh regresi Bandage/Pringle, rakitan yang dipegang, tombol pemulihan pada sistem trauma, alat terpisah yang jatuh, rakitan mounted/recaptured yang jatuh, pause, kestabilan setelah beberapa langkah fisika, event select Meta nyata pada kedua alat yang diparkir, pemasangan ulang dan perlindungan clamp di pembuluh.
- [Pemeriksaan alat dan selang](equipment-checks.txt): 189 assertion untuk material persis yang disediakan, kedua sambungan, perpindahan handpiece 2,5 m, posisi finite, kurva yang tetap stabil walaupun bersinggungan dengan collider, serta regresi suction, mangkuk, pause/reset dan cleanup.
- [Alur empat fase](four-phase-checks.txt): 100 assertion termasuk tombol Recover melalui controller/UI skenario yang benar-benar diinisialisasi, pemisahan rakitan jatuh, kestabilan posisi awal, reload, serta prosedur lengkap sampai debrief.
- [Preview mesin dan garis selang](equipment-overview.png) berasal dari render Unity dengan material runtime sebenarnya dan pencahayaan diagnostik.

Fixture: **Tools > Surgery > Run Bandage Supply and New Clamp Checks**, **Run Scene Equipment Checks**, dan **Run DCL Four Phase Checks**. Runtime serta Editor C# berhasil dikompilasi. Log mentah berada pada `Library/DclToolValidation/unity-recovery-line-*.log`. Sumber/aset akhir diidentifikasi pada [source-sha256.json](source-sha256.json).

Validasi ini memakai Play Mode desktop. Performa, tampilan stereo dan ergonomi pada headset belum diuji. Exception indexing UnityEditor.Search.SearchDatabase pada startup berasal dari Editor.

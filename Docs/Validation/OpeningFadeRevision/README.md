# Tangan pembuka, Langenbeck dan fade omentum

Revisi diuji dengan Unity 6000.4.6f1 pada salinan proyek terisolasi yang memakai pasien dan aset MainScene asli. Scene sumber tidak disimpan ulang oleh Editor pengujian.

Pembukaan fase 1 ke 2 menggunakan dua tangan Oculus dengan **PlasticSurgery.mat**. Material yang sama dipakai oleh tangan pembantu fase 3 dan 4. Renderer mengacu ke material yang disediakan; material sumber dan tangan pemain tidak dimodifikasi. Skeleton tangan pembuka dipose menggenggam, sedangkan orientasi telapak diukur terpisah untuk model kiri dan kanan.

Retraktor pembuka adalah dua salinan visual mesh/material **SurgicalTools/RetractorLangenbeck**. Ujung blade mengikuti gerakan tepi luka, hook menghadap ke dalam dan gagang mengarah keluar. Salinan tidak memiliki collider/grab; alat asli tetap bisa diambil pemain. Prefab model-only **Resources/Dcl/Assistant Langenbeck** menyediakan fallback untuk scene uji yang tidak memiliki sumber scene.

**Removed pad tray** beserta collider dan zona accounting tidak lagi dibuat. Sumber BandageSpawnpoint, pool kasa, inventory dan mangkuk bekuan tetap bekerja.

Saat fase 3 dimulai, **Greater omentum** memudar selama dua detik pada posisi, rotasi dan skala aslinya. Shader PBR menggunakan dither dengan tekstur/tint sumber yang dipertahankan. Bercak darah ikut memudar. Saat selesai, renderer dan collider organ dinonaktifkan; perubahan collider membatalkan cache kontak darah sehingga cairan tidak menggantung pada permukaan tersembunyi. Pause membekukan progres. Reset memulihkan organ dan material aslinya. Anggaran waktu persiapan awal memperhitungkan durasi fade.

## Bukti

- [103 pemeriksaan mekanik](checks.txt): model/material semua tangan, mesh Langenbeck, alat asli, gerak retraktor, penghapusan meja, fade tanpa perubahan transform, sinkronisasi bercak/collider/cache, shader, pause/reset, serta regresi sumber kasa dan klem.
- [97 pemeriksaan alur empat fase](four-phase-checks.txt): insisi, pembukaan, suction, disposal, packing semua kuadran, klem, kompresi, pelepasan, pause, restart dan ekspor laporan pada pasien MainScene.
- Run lengkap juga meluluskan 448 pemeriksaan geometri, 246 scoring/lokalisasi dan 26 scoring packing/Pringle. Runtime dan Editor C# berhasil dikompilasi.
- Render aktual: [pembukaan dengan Langenbeck](opening.png), [omentum setengah memudar](omentum-half-faded.png), [omentum setelah hilang](omentum-hidden.png), [tangan fase 3](assistant-packing.png), dan [tangan fase 4](assistant-pringle.png).

Fixture: **Tools > Surgery > Run Bandage Supply and New Clamp Checks** dan **Run DCL Four Phase Checks**. Kamera preview memakai pencahayaan diagnostik dan menyembunyikan objek ruangan yang tidak berkaitan. Capture pembukaan diambil sebelum reservoir darah diaktifkan pada fixture. Capture dibuat setelah update skinning/material pertama. Tes pause mengambil pose acuan setelah Update skenario melatch pause, sehingga langkah fisika sebelum batas pause tidak dianggap sebagai perpindahan saat pause.

Hash sumber/aset tersedia pada [source-sha256.json](source-sha256.json). Log mentah: `Library/DclToolValidation/unity-opening-fade-*.log`. Exception indexing UnityEditor.Search.SearchDatabase pada startup berasal dari Editor.

Validasi ini memakai Play Mode desktop. Tampilan stereo, ergonomi grab, performa headset dan APK Android revisi ini belum diuji.

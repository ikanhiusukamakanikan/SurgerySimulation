# Bandage supply and animated clamp

Revisi memakai Unity 6000.4.6f1, Meta XR interaction asli, pasien MainScene, Bandage.prefab dan FBX ClampApplier yang disediakan. Pengujian dijalankan pada salinan proyek di `Library/DclToolValidation/Project`; scene sumber tidak disimpan ulang oleh Unity pengujian.

## Perilaku

BandageSpawnpoint tersedia pada fase 3 dan 4. Grab langsung memilih penerima sumber yang menjadi kasa hasil spawn; pointer Meta yang sama tetap memegangnya. Penerima berikutnya disiapkan tanpa memindahkan seleksi ke interaktor lain. Tumpukan contoh tetap di tempatnya. Pool membatasi kasa yang sudah diambil menjadi 20, dengan satu penerima sumber tak terlihat. Pengambilan ke-21 mengganti kasa tertua yang belum efektif dan tidak dipegang. Kasa efektif dan kasa di tangan lain dilindungi. Histori kasa yang diganti dicatat terpisah menggunakan spawnOrder; inventori aktif tidak menyimpan item yang sudah diganti.

Ukuran mesh mengikuti contoh pada spawnpoint, sekitar 6,8 x 7 cm. Collider kasa setebal 12 mm; ghost memakai half-thickness 12 mm dan allowance kontak tambahan 12 mm. Target tetap memerlukan overlap 45%, satu kasa per target, dan stabilisasi kontak. Kasa efektif tetap terkunci pada pose pelepasannya dan mengikuti organ.

Material kain mempertahankan tekstur aslinya. MaterialPropertyBlock mengubah warna secara bertahap setelah efektif, sampai bloodiness 32% pada kuadran lain dan 95% pada kuadran hati/kompresi, dalam sekitar 14 detik aktif. Pause menghentikan pewarnaan; reset mengembalikan warna bersih.

ClampApplier dan Clamp memakai model serta pose scene. Collider dibentuk dari mesh pada skala metre; collider kedua bagian klem mengikuti transform bagian tersebut. Titik kerja applier dikalibrasi dari ujung mesh dan titik kontak rahang ditempatkan pada bagian penjepit. Setelah pemasangan valid, ClampTop bergerak dari pose terbuka yang diautori menuju local position nol dan local rotation identity selama 0,3 detik. Occlusion baru dikreditkan setelah penutupan selesai. Kontak ulang dengan applier membuka klem kembali ke pose awal; ghost pengembalian mengikuti posisi meja yang diautori. Benda yang berdekatan di meja tidak saling memuat sebelum applier dipegang.

## Bukti

- [Pemeriksaan mekanik](equipment-checks.txt): event select/release Meta nyata pada penerima sumber, grab yang tetap tersambung, pengambilan lebih dari 20, perlindungan efektif/dipegang, toleransi kontak 18 mm dari pusat ghost, pewarnaan kuadran, animasi buka/tutup, pause, reset dan pemulihan hierarchy.
- [Alur empat fase](four-phase-checks.txt): pasien MainScene menyelesaikan insisi, pembukaan, suction, disposal, seluruh packing, klem, kompresi, pelepasan, laporan dan restart.
- [UI](ui-flow-checks.txt): startup scenario lengkap, menu, penguncian grab, mode, navigasi, penilaian dan reset.
- [Kasa setelah sebagian waktu](bandage-half-stained.png) dan [kasa pada saturasi akhir](bandage-staining.png): kiri bersih, tengah kuadran lain, kanan area hati. Preview memakai mesh, material dan property block aktual.
- Klem [terbuka](clamp-open.png), [sedang menutup](clamp-closing.png), dan [tertutup](clamp-closed.png), dirender dari pose animasi aktual dengan background terisolasi.

Fixture tersedia melalui **Tools > Surgery > Run Bandage Supply and New Clamp Checks**. Runtime dan Editor C# assemblies berhasil dikompilasi. Sumber akhir diidentifikasi dalam [source-sha256.json](source-sha256.json). Log mentah berada pada `Library/DclToolValidation/unity-phase34-*.log`; exception indexing UnityEditor.Search.SearchDatabase berasal dari Editor dan tidak menggagalkan assertion gameplay.

Performa dan ergonomi pada headset, tampilan stereo, serta APK Android untuk revisi ini belum diuji. Validasi desktop ini tidak membuktikan frame time pada Quest.

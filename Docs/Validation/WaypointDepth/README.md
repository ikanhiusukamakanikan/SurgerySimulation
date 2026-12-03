# Penunjuk alat mengikuti kedalaman objek

3 Desember 2026, Unity 6000.4.6f1.

Panah tetap memakai `ArrowPointer.png`, menghadap kamera melalui shader billboard, dan mengikuti sasaran latihan. Render paling depan dihapus: shader memakai queue `Transparent` dan `ZTest LEqual`, material mengikuti queue shader, serta canvas memakai sorting order 0 tanpa override. Mesh di depan menutup panah, dan penunjuk mengikuti pengurutan UI biasa.

[Pengujian UI dan render](ui-checks.txt) lulus **4.127 pemeriksaan**. Uji penunjuk memeriksa tiga sudut kamera, empat kombinasi penghalang mesh/UI, serta mesh yang berada di belakang penunjuk. Panah terlihat tanpa penghalang dan saat mesh berada di belakang; panah tertutup jika mesh atau panel UI berada di depan. Pemilihan sasaran, pembatasan Mode Ujian, jeda, dan sasaran tidak tersedia tetap diperiksa.

Render Unity: [tanpa penghalang](visible.png) dan [tertutup penghalang UI/mesh](occluded.png). Panel magenta adalah UI buram untuk pengujian. [Checksum sumber/aset](source-sha256.json) cocok dengan salinan terisolasi yang diuji. Log: `Logs/WaypointDepthUiChecks.log`. Pemeriksaan dijalankan melalui `Surgery.Editor.DclUiChecks.RunFlowBatch` pada salinan proyek di `Library/DclToolValidation/Project`. Perubahan scene dan kode lain yang sudah ada di workspace dipertahankan. Pengujian ini menggunakan Editor desktop, bukan headset fisik.

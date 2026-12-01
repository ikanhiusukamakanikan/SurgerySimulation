# Assistant hands and clamp ghost contact

Perbaikan memakai Unity 6000.4.6f1 dan aset MainScene asli. Pengujian dijalankan pada salinan proyek terisolasi; prefab tangan sumber dan FBX tetap dipertahankan.

## Tangan pembantu

Fase 3 langsung memulai bantuan kuadran awal. Kedua tangan tetap aktif sesudah animasi akses selesai dan berpindah sesuai kuadran. Pada fase 4 tangan mendukung permukaan hati yang diangkat. Sumbu tangan diukur dari wrist, middle, index dan pinky pada setiap skeleton, sehingga model kanan yang memiliki arah sumbu berbeda mendapat rotasi yang benar. Kedua telapak menghadap pasien tanpa negative scale.

Animator yang tidak dipakai untuk tangan pembantu dinonaktifkan pada instance. SkinnedMeshRenderer tetap diperbarui ketika di luar kamera, bounds mencakup mesh yang dibake dengan margin terbatas, dan dynamic occlusion culling dinonaktifkan. Suspend/resume dan reset mempertahankan pengelolaan visibilitas yang benar.

Lihat [packing](assistant-packing.png), [packing pada pasien](assistant-packing-field.png), [Pringle](assistant-pringle.png), dan [Pringle pada pasien](assistant-pringle-field.png). Preview menggunakan tangan, pose dan material runtime setelah bantuan berlangsung, bukan gambar rancangan.

## Klem

Klem yang dimuat pada applier langsung dipasang ketika salah satu bagian klem menyentuh volume ghost, termasuk sentuhan tepi yang tipis dan sudut bebas. Pose hasil pemasangan diselaraskan ke target, lalu animasi ClampTop tetap berjalan 0,3 detik. Udara di antara klem dan ghost tidak dihitung. Pause menghentikan pemasangan dan animasi.

Ghost pengembalian memakai aturan kontak yang sama. Setelah pengembalian, kontak yang masih berlanjut tidak langsung memuat ulang klem; applier harus keluar dari volume pengembalian terlebih dahulu. Recapture pada pembuluh juga memerlukan keluar dari ghost sebelum pemasangan ulang otomatis.

Volume trigger query terpisah dari objek visual agar kontak tetap berfungsi saat guide disembunyikan dalam Assessment. Trigger berada pada Ignore Raycast dan tidak mendorong alat. Ukuran mengikuti bounds model ghost dengan margin 0,5 mm per sisi. Kesalahan posisi/sudut masukan tetap dicatat untuk diagnostik; penerimaan ditentukan oleh kontak.

## Pemeriksaan

[Hasil mekanik](checks.txt) meliputi durasi bantuan semua kuadran dan fase 4, orientasi kedua telapak, pengaturan renderer/Animator, suspend/resume, sentuhan tepi pada sudut 100 derajat di luar toleransi lama, penolakan celah udara, ghost visual tersembunyi, pause, animasi, recapture, pengembalian, serta regresi spawn/pewarnaan kasa. [Alur empat fase](four-phase-checks.txt) menguji seluruh prosedur dengan pasien MainScene.

Fixture: `Tools > Surgery > Run Bandage Supply and New Clamp Checks`. Log mentah: `Library/DclToolValidation/unity-assistant-clamp-*.log`. Runtime dan Editor assemblies berhasil dikompilasi. Hash sumber akhir tersedia dalam [source-sha256.json](source-sha256.json). Exception indexing UnityEditor.Search.SearchDatabase yang muncul pada startup berasal dari Editor.

Tampilan stereo dan performa pada headset belum diuji; hasil ini berasal dari Play Mode desktop dan render kamera Unity.

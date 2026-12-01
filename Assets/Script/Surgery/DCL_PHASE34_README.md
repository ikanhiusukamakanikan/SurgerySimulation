# Packing dan Pringle pada skenario empat fase

Sistem penalti, diagram hasil, dan penghentian sesi dengan peringatan dijelaskan pada [panduan keselamatan](DCL_SAFETY_README.md). Indeks keselamatan terpisah dari skor tugas; cedera baru yang tidak dapat ditangani skenario menghentikan proses klinis dan memberi akses ke hasil/restart.

MainScene memakai **Default Scenario** dengan **Include Hemorrhage Control** aktif. Setelah insisi dan evakuasi, skenario dilanjutkan ke packing empat kuadran dan kontrol sementara luka hati. Kasa memakai **Bandage.prefab**; applier dan klem memakai objek **ClampApplier** dan **Clamp** yang ditempatkan di scene. Semua tangan asisten, termasuk pembukaan perut, memakai mesh/skeleton Oculus dari proyek dengan **PlasticSurgery.mat**. Material tangan pemain tetap mengikuti pengaturan rig yang sudah ada.

## Cara bermain

1. Buka MainScene, masuk Play/build Quest, pilih Practice/Assessment pada Main Menu, lanjutkan popup anjuran kuis, baca briefing pasien lalu Start Procedure. Lihat [panduan UI](DCL_UI_README.md) untuk aset yang dapat diedit.
2. Selesaikan insisi dan evakuasi seperti sebelumnya. Pada mode empat fase, ada aliran masuk darah ringan selama evakuasi; darah yang dihisap dan darah baru dicatat terpisah.
3. Mulai fase 3 hingga fase 4, grab tumpukan pada **BandageSpawnpoint** untuk mendapatkan kasa baru yang langsung dipegang. Ukurannya mengikuti contoh di spawnpoint. Dekatkan kasa ke koridor akses kuadran. Tangan asisten membantu paparan melalui animasi terarah. Tunggu persiapan ruang, lalu tempatkan dan lepaskan kasa pada target.
4. Gunakan cakupan dan jumlah pada masing-masing kuadran pasien. Default latihan adalah dua kasa per kuadran, bukan jumlah wajib klinis. Ghost menunjukkan zona kontak saat Petunjuk aktif. Cakupan minimal 45% dari permukaan ghost sudah efektif; pusat dan rotasi kasa tidak harus sama persis. Kasa harus menyentuh ketebalan zona target, bukan melayang di atasnya. Setelah stabil dan efektif, kasa terkunci pada posisi pelepasannya, mengikuti organ pendukung dan tidak bisa di-grab kembali sampai percobaan di-reset.
5. Setelah packing awal lengkap, asisten menyiapkan paparan pedikel. Ambil **ClampApplier** dari tempat yang sudah ditata di meja. **Clamp** terpisah berada di dekatnya.
6. Sentuhkan applier yang dipegang ke klem untuk memuatnya. Sentuhkan bagian mana pun dari klem ke ghost pembuluh; sentuhan ringan pada tepi langsung memasang klem pada pose target, tanpa syarat pusat atau sudut yang presisi. ClampTop kemudian menutup selama 0,3 detik menuju local position dan rotation nol. Tarik applier menjauh; klem tetap berada pada target. Klem yang masih terpisah dari ghost tetap berada pada applier.
7. Amati penurunan aliran baru. Genangan lama tetap perlu suction bila mengganggu lapangan. Setelah interval pengamatan latihan, tempatkan kasa tambahan pada zona kompresi/perihepatik. Kasa cadangan yang belum terpasang dapat digunakan; tidak wajib memilih ID kasa tertentu.
8. Tangkap kembali klem dengan applier untuk membukanya. Sentuhkan klem ke ghost pengembalian, termasuk hanya pada tepinya, untuk meletakkannya otomatis di tempat semula. Applier perlu menjauh sebelum kontak baru bisa memuatnya lagi. Kasa kompresi tetap terpasang.
9. Amati respons setelah pelepasan. Kompresi tambahan dan seluruh packing awal perlu tetap efektif; klem kembali ke baki. Kasa yang sudah efektif tetap terkunci agar tidak terambil tanpa sengaja. Debrief menampilkan empat skor. Ini bukan simulasi reparasi definitif atau penutupan abdomen.

Kanan/kiri mengikuti tubuh pasien. Meja **Removed pad tray** beserta zona accounting-nya sudah dihapus. Mangkuk bekuan tetap memakai Bowl pada SurgicalTools. Pemulihan alat tidak memberi kredit tambahan.

**Kembalikan alat / Recover tools** juga menangani clamp yang masih menempel pada applier. Jika rakitan tidak sedang dipegang, keduanya dipisahkan dan dikembalikan ke posisi/rotasi awal masing-masing; collider, grab dan pose clamp terbuka dipulihkan. Alat diparkir kinematik agar tidak jatuh lagi setelah pemulihan, lalu aktif kembali saat di-grab. Clamp yang sedang menjepit pembuluh tetap terpasang saat applier dipulihkan. Alat yang jatuh terlalu jauh di bawah lapangan atau keluar area otomatis dipulihkan selama fase 4 aktif; pause membekukan pemulihan otomatis. Lihat [validasi pemulihan dan selang](../../../Docs/Validation/RecoveryLineRevision/README.md).

Pengambilan kasa tidak terbatas, dengan maksimum **20 kasa yang sudah diambil** sekaligus. Pengambilan ke-21 mengganti kasa tertua yang belum efektif dan tidak sedang dipegang. Kasa efektif dan kasa di tangan lain selalu dilindungi. Bila seluruh kapasitas dilindungi, pengambilan baru dinonaktifkan. Satu penerima grab tak terlihat menunggu di sumber untuk menjaga pegangan Meta tetap tersambung; penerima ini bukan kasa tambahan yang sudah diambil. Contoh tumpukan tetap berada di scene.

Collider kasa setebal 12 mm, ketebalan zona ghost 24 mm, dan allowance kontak tambahan 12 mm mempermudah deteksi kasa yang secara visual tipis. Syarat overlap 45% tetap berlaku. Setelah efektif, kain memerah perlahan selama sekitar 14 detik: kuadran lain berhenti pada bloodiness 32%, area hati dan kompresi pada 95%. Tekstur kain asli dipertahankan. Pause membekukan perubahan warna; reset memutihkan seluruh kasa dan mengosongkan inventori hasil spawn.

Pengaturan ini tersedia pada **DclPhase34Equipment** di **Surgery Cutting System**. Komponen juga menyimpan referensi spawnpoint, bagian klem, waktu animasi, dan kalibrasi titik kontak rahang. Read/Write pada FBX ClampApplier diperlukan untuk collider yang mengikuti bagian klem dan kalibrasi ujung applier. Hierarchy, pose terbuka dan material aset asli dipulihkan saat cleanup.

## Input

- **Touch controller:** grip/grab untuk memegang applier. Kontak dengan klem memuatnya, kecocokan dengan ghost memasangnya, dan kontak ulang menangkapnya kembali. Index trigger tetap tersedia untuk aktuasi eksplisit.
- **Hand tracking:** pegang applier dan gunakan urutan kontak/ghost yang sama. Tidak perlu menekan tuas tambahan untuk alur otomatis. Model fallback lama tetap menyediakan tuas berwarna.
- **Editor:** Space mengoperasikan tuas saat applier disimulasikan sedang dipegang. Pemeriksaan otomatis menggunakan hold simulasi khusus Editor; pengujian ergonomi fisik tetap dilakukan pada headset.
- Applier yang dipegang harus menyentuh klem untuk memuatnya. Aktuasi dari jauh tidak memuat klem. Klem yang sedang menjepit tidak dapat ditarik lepas sebagai objek grab biasa; gunakan applier.

Hand tracking dan controller memakai satu state klem. Pergantian sumber input dicatat; tidak ada penggandaan kontrol atau aliran darah karena kedua input tersedia.

## Bantuan dan asisten

Petunjuk mengatur ghost pad, ghost rahang klem dan panah mengambil alat. Practice mengaktifkannya; Assessment memblokir petunjuk posisi dan permintaan hint. Skor tugas tidak memiliki pengurangan hint tersembunyi.

Asisten akses adalah bagian tetap skenario pada kedua mode. Mematikan ghost tidak mematikan asisten dan tidak mewajibkan pemain menggerakkan organ. Tangan asisten tidak memakai tracking tangan pemain. Gerak organ lain memakai pose terbatas. Saat fase 3 dimulai, **Greater omentum** memudar di posisi aslinya selama dua detik, tanpa translasi, rotasi atau perubahan skala. Bercak darah mengikuti visibilitasnya; setelah hilang, collider-nya juga dinonaktifkan dan cache kontak darah diperbarui. Pause membekukan fade, sedangkan restart memulihkan material, visibilitas dan collider. Ini pendekatan visual kinematik, bukan simulasi gaya atau kain.

Pembukaan fase 1 ke 2 memakai dua salinan visual **SurgicalTools/RetractorLangenbeck** dengan tangan Oculus yang dipose menggenggam gagangnya. Salinan tidak memiliki collider atau interaksi grab; alat asli tetap dapat diambil pemain. Mesh dan material salinan mengikuti sumber scene, dengan prefab **Assistant Langenbeck** sebagai fallback.

Lihat [validasi penggantian tangan, retraktor dan fade](../../../Docs/Validation/OpeningFadeRevision/README.md) untuk hasil pemeriksaan dan render revisi ini.

Kedua tangan muncul sejak fase 3 dimulai dan tetap membantu setelah animasi akses selesai, termasuk ketika player melepaskan kasa. Orientasi mengikuti tulang tangan kiri/kanan masing-masing sehingga kedua telapak menghadap pasien. Animator tracking pada salinan model dinonaktifkan; skinning tetap berjalan di luar kamera, bounds diperbesar secara terbatas, dan dynamic occlusion culling dimatikan untuk kedua tangan. Pada fase 4 tangan mengikuti permukaan hati yang diangkat, bukan titik pedikel di dalam tubuh. Suspend menyembunyikan tangan; resume memulihkan pose bantuannya.

Penerimaan klem memakai overlap volume ghost dengan kedua bagian klem, dengan margin kontak 0,5 mm untuk batas numerik. Volume query tetap aktif meskipun ghost visual disembunyikan dalam Assessment; trigger memakai layer Ignore Raycast dan tidak menghalangi fisika alat. Tidak ada waktu tahan atau syarat sudut untuk pemasangan/pengembalian. Animasi penutupan dan waktu oklusi tetap berjalan seperti sebelumnya. Kesalahan pose awal tetap dicatat sebagai diagnostik; pemasangan yang diterima diselaraskan ke target dan mendapat kualitas kontak penuh. Lihat [validasi tangan dan kontak ghost](../../../Docs/Validation/AssistantClampRevision/README.md).

Waktu animasi akses yang dikecualikan dibatasi pada anggaran persiapan awal: fase 3 memakai tiga kali durasi akses ditambah nilai terbesar antara durasi akses dan fade omentum; fase 4 memakai sekali durasi akses. Mengganti-ganti kuadran tidak memberi pengecualian waktu tanpa batas.

## Pengaturan dan aset

Edit **Assets/Resources/Dcl/Default Scenario.asset**:

| Parameter | Default |
| --- | --- |
| Kasa efektif per kuadran | 2 |
| Sumber kasa MainScene | Unlimited dari BandageSpawnpoint, maksimum 20 kasa yang sudah diambil |
| Stabilitas penempatan | 0,45 detik sebagai filter interaksi |
| Fade Greater omentum | 2 detik, parameter Omentum Fade Seconds |
| Cakupan minimal kasa | 45% luas permukaan ghost, dengan pemeriksaan kontak pada ketebalan target dan allowance 6 mm; tanpa syarat pusat/sudut yang presisi |
| Bobot fase 3 | 50% pose/cakupan, 30% hitungan kuadran, 20% waktu |
| Waktu fase 3 untuk nilai penuh/nol | 120 / 300 detik |
| Toleransi posisi/sudut klem | 12 mm / 25 derajat, serta pemeriksaan cakupan penampang pedikel |
| Panjang rahang/bukaan | 65 / 45 mm untuk model sementara |
| Bobot fase 4 | 70% pose/cakupan klem, 30% waktu pemasangan benar pertama |
| Waktu pemasangan untuk nilai penuh/nol | 60 / 180 detik |
| Pengamatan sebelum/sesudah pelepasan | 3 / 3 detik waktu simulasi |

Nilai tersebut adalah parameter prototipe. Interval stabilitas/pengamatan tidak menyatakan waktu kompresi klinis atau batas aman oklusi. Waktu total fase 4, kesalahan, kebutuhan bantuan dan durasi oklusi tetap dicatat terpisah dari skor pemasangan.

Prefab aktif di **Resources/Dcl** mencakup **Bandage**, **Assistant Left**, **Assistant Right**, dan **Assistant Langenbeck**. Material tangan asisten diatur melalui **Assistant Glove Material** pada profil. MainScene memakai applier/klem yang ditata di scene; prefab **Bulldog Applier**, **Bulldog Clamp**, serta **Laparotomy Pad** lama tetap tersedia untuk fixture lama. Kalibrasi ulang collider, titik sambungan, panjang rahang dan offset bila dimensi aset berubah.

Target pedikel mengacu landmark **Porta hepatis.j** ditambah **Pedicle Offset/Rotation**. Model pedikel adalah representasi pengajaran sementara. Zona packing diproyeksikan ke permukaan anatomi pendukung. Offset dan pose perlu ditinjau ahli sebelum konten dipakai sebagai penilaian klinis.

Target kontak ini memvalidasi mekanik penempatan, bukan membuktikan kedalaman atau posisi pack klinis pada semua ruang perihepatik, perisplenik dan parakolik. Penyusunan ruang packing pada aset final tetap merupakan bagian review anatomi dengan dokter, termasuk memastikan pack tidak hanya berada di atas permukaan usus.

**Assistant Liver Tilt/Offset** mengatur pose paparan hati di sekitar pedikel. Ini menghindari translasi seluruh hati tanpa mempertahankan titik acuan. Kesesuaian gerak terhadap anatomi serta jaringan penunjang tetap perlu review pada aset final.

Untuk kembali ke latihan dua fase, nonaktifkan **Include Hemorrhage Control** sebelum Play. Mode ini mempertahankan reservoir awal tetap dan gabungan skor dua fase. Jangan membandingkan waktu evakuasi dari dua konfigurasi kasus tersebut sebagai beban tugas yang sama.

## Laporan dan pemeriksaan

JSON/CSV tetap tersimpan di `Application.persistentDataPath/DclSessions`. Run empat fase menyertakan snapshot konfigurasi, pose pedikel, catatan tiap pad, hitungan akhir fase 3, skor/timer terpisah, kesalahan klem, durasi oklusi, keadaan kompresi dan klem kembali ke baki. Nilai fase 3 disimpan sebelum fase 4 agar pad tambahan tidak mengubah hasil sebelumnya.

Ledger cairan menggunakan unit simulasi: jumlah awal + aliran masuk = tersisa + tersuction + limpahan yang tercatat. Warna basah pad merupakan feedback visual, tidak diklaim sebagai takaran darah terserap. Packing menekan laju sumber, bukan menghapus genangan lama. Darah dapat meningkat kembali setelah klem dibuka bila kompresi belum efektif.

- **Tools > Surgery > Prepare Phase 3 and 4 Assets** membuat prefab sementara yang belum tersedia tanpa menimpa visual yang sudah ada.
- **Tools > Surgery > Configure DCL Four Phases** menghubungkan skenario dan mengaktifkan mode empat fase.
- **Run Packing and Pringle Scoring Checks** memeriksa pose, distribusi hitungan, cakupan rahang dan kurva waktu.
- **Run DCL Four Phase Checks** menjalankan urutan lengkap dengan pasien MainScene dan menghasilkan laporan/preview di `Library/dcl-*`.
- **Run Bandage Supply and New Clamp Checks** memeriksa grab sumber, batas 20, perlindungan kasa efektif/dipegang, toleransi kontak, pewarnaan tiap kuadran, animasi klem, reset dan pemulihan hierarchy. Lihat [validasi aset fase 3/4](../../../Docs/Validation/Phase34Equipment/README.md).
- **Run DCL Phase Checks** tetap memeriksa regresi dua fase melalui profil uji terpisah.

Baseline verifikasi sebelum penggantian aset ini (hasil terbaru tersedia pada tautan validasi revisi di atas):

| Pemeriksaan | Hasil |
| --- | --- |
| Alur empat fase pada pasien MainScene | 126 assertion lulus |
| Scoring insisi dan semua string ID/EN | 206 assertion lulus |
| Scoring packing, distribusi dan cakupan rahang | 14 pemeriksaan lulus |
| Geometri pemotongan dasar | 476 assertion lulus |
| Regresi alur dua fase | 91 assertion lulus |
| Regresi efek darah pembuluh | 33 assertion lulus |
| Android player assemblies dan bundle aset/shader | Lulus Vulkan dan OpenGL ES 3 |

Laporan ada di `Library/dcl-four-phase-checks.txt`, `dcl-trauma-scoring-checks.txt`, `dcl-procedure-checks.txt` dan `dcl-android-checks.txt`. [Preview hasil empat fase](../../../Library/dcl-four-phase-finished.png) dan `dcl-four-phase-example-report.json/csv` berasal dari sesi otomatis, bukan benchmark performa manusia. Pemeriksaan Android ini bukan pembuatan APK lengkap.

Pemeriksaan otomatis tidak menggantikan uji Quest 2/3S untuk tracking, kenyamanan grab/tuas, jangkauan baki, stereo dan frame time. Zona, gerak asisten, representasi pedikel, kecocokan alat dan rubrik belum merupakan konten klinis tervalidasi. Lihat [rencana medis dan desain](../../../Docs/Plans/DCL-Phases-3-4.md).

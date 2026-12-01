# Rencana fase packing empat kuadran dan manuver Pringle

Status: fase 3–4 sudah diimplementasikan dan terhubung ke MainScene. Pemeriksaan desktop mencakup 126 assertion alur empat fase, 206 scoring/lokalisasi, 14 scoring packing/Pringle serta 476 geometri dasar. Verifikasi Android dan regresi dua fase dicatat pada panduan implementasi. Default tetap merupakan rubrik prototipe yang dapat diubah, dengan review klinis dan pengujian perangkat masih diperlukan.

Target tetap Meta Quest 2 dan Quest 3S, dengan hand tracking serta Touch controller, Bahasa Indonesia/English, mode Training dan Assessment, bantuan yang dapat dimatikan, dan laporan sesi lokal. Fase 3–4 akan tersambung ke fase 1–2 yang sudah ada. Splenektomi, reparasi definitif, penutupan abdomen, dan penanganan cedera vena besar tetap di luar lingkup.

## Dasar dari skripsi dan penyesuaian medis

Referensi pengguna: [140810230057_Orlando Bloem Sutono_Skripsi.docx](../../140810230057_Orlando%20Bloem%20Sutono_Skripsi.docx). Bagian yang digunakan adalah Bab II tentang Damage Control Packing dan Pringle Maneuver, serta Bab III tentang alur skenario, LO-03/LO-05, FR-05/FR-07/FR-08, storyboard, dan Tabel 3.10. Paragraf dan tabel DOCX ditinjau, termasuk tabel tujuan pembelajaran dan penilaian.

Skripsi mendukung packing berdasarkan distribusi perdarahan, penilaian zona/jumlah/waktu, respons darah terhadap tindakan, serta interpretasi respons Pringle. Skripsi tidak memberikan angka kasa yang wajib untuk masing-masing kuadran atau toleransi pemasangan klem. Tabel 3.10 memuat rancangan skor kognitif umum, bukan rubrik klinis tervalidasi atau bobot khusus dua tugas ini.

| Hal yang perlu dibedakan | Keputusan desain |
| --- | --- |
| Four-quadrant packing dan directed packing | Skenario sekarang secara eksplisit melatih packing empat kuadran pada perdarahan luas/belum terlokalisasi. Jangan mengajarkan bahwa seluruh kasus harus selalu dipacking pada empat kuadran. |
| Jumlah kasa | Hitungan target adalah parameter skenario yang bergantung pada ukuran kasa dan zona model. Angka prototipe tidak ditampilkan sebagai jumlah wajib operasi nyata. |
| Kasa yang dipakai | Gunakan representasi laparotomy pad berukuran besar, berlipat, dengan penanda radiopak visual; bukan kapas kecil atau kasa balut yang dimasukkan sembarang ke rongga. |
| Tamponade | Posisi, kontak, cakupan dan kestabilan menjadi proksi komputasional. Quest tidak mengukur tekanan jaringan atau membuktikan tamponade klinis. |
| Target Pringle | Targetnya pedikel di ligamentum hepatoduodenale, dengan tujuan kontrol inflow hati sementara. Klem di permukaan hati atau cabang tunggal yang salah tidak dianggap setara. |
| Instrumen laparoskopi pada DCL terbuka | Mekanik applier dan bulldog dapat diprototipekan, tetapi konteks tetap laparotomi terbuka. Tidak ditambahkan trocar/pneumoperitoneum atau klaim bahwa ini simulasi laparoskopi lengkap. Kesesuaian klem harus ditinjau untuk kasus yang dipilih. |
| Simulasi berurutan dan praktik nyata | Pemisahan fase adalah untuk latihan dan pencatatan. Pembersihan lapangan, kompresi, resusitasi dan kontrol perdarahan di dunia nyata dapat berlangsung bersamaan. |

Penelitian Jakob dkk. mempertanyakan penggunaan rutin packing empat kuadran ketika perdarahan terlokalisasi. Temuan ini mendukung konteks kasus yang jelas, bukan larangan packing luas. [Jakob dkk., 2021](https://pubmed.ncbi.nlm.nih.gov/33454792/)

Pedoman WSES mendukung kontrol perdarahan dan packing pada trauma hati berat. Perdarahan yang menetap setelah kontrol inflow perlu dinilai lebih lanjut; respons tersebut tidak boleh otomatis diterjemahkan sebagai salah posisi klem. [WSES, 2020](https://link.springer.com/article/10.1186/s13017-020-00302-7)

Studi He dkk. menggunakan bulldog khusus dengan forceps yang sesuai untuk oklusi hepatoduodenal dalam reseksi hati laparoskopi. Ini menjadi referensi bentuk dan interaksi dua objek, bukan validasi universal untuk trauma terbuka atau seluruh ukuran bulldog. [He dkk., 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC8202581/)

## Alur skenario

```text
Insisi → akses dibantu → evakuasi darah/bekuan
       → packing empat kuadran
       → evaluasi sumber hati yang masih berdarah dan paparan pedikel dibantu
       → pemasangan Pringle → pengamatan respons
       → penempatan kasa kompresi/perihepatik terarah
       → pelepasan klem oleh pemain → evaluasi ulang perdarahan
       → debrief empat fase
```

Kasus utama memiliki perdarahan luas pada awal kontrol, lalu tersisa komponen perdarahan hati yang merespons kontrol inflow. Sesuai pilihan pengguna, respons Pringle yang benar pada kasus ini adalah aliran baru berhenti atau berkurang drastis; tidak ada cabang vena hepatika/IVC sebagai kasus aktif saat ini. Packing dapat memenuhi tujuan fase 3 tanpa harus mematikan seluruh perdarahan hati; jika packing sudah menghentikan seluruh perdarahan, jangan memaksa pemain melakukan Pringle tanpa indikasi skenario.

Mode latihan lengkap akan memakai sumber perdarahan berkelanjutan yang terlihat sejak akses terbuka, dengan laju yang memungkinkan lapangan dibersihkan. Darah lama tetap perlu disuction; perdarahan berkurang tidak langsung menghapus genangan. Mode fase 1–2 lama yang memakai reservoir awal tetap dipertahankan untuk membandingkan sesi dengan konfigurasi yang sama. Mode lengkap memerlukan versi konfigurasi/rubrik baru karena beban evakuasinya berubah.

Urutan kuadran tidak dikunci sebagai satu aturan universal. Panduan mengarahkan prioritas berdasarkan sumber yang dominan pada kasus. Alternatif urutan yang sah dapat dikonfigurasi. Progres memerlukan seluruh zona wajib pada kasus ini terpenuhi, bukan sekadar pemain mengikuti nomor panah.

## Fase 3 dan interaksi packing

1. Panel memberi brief bahwa tugas sekarang adalah kontrol sementara pada empat kuadran. Istilah kanan/kiri selalu mengikuti pasien.
2. Asisten mempertahankan retractor. Ketika kasa yang sedang dipegang mendekati koridor akses kuadran, tangan asisten dari aset XR muncul dan membantu menggeser organ penghalang melalui animasi yang dibatasi. Pemain fokus pada penempatan kasa; tidak ada kewajiban memindahkan organ dengan fisika tangan pemain.
3. Pemain mengambil laparotomy pad dari baki. Pad memiliki identitas unik, keadaan bersih/terpakai/terpasang/dikeluarkan, collider sederhana dan dukungan grab yang sama untuk kedua input.
4. Pemain membawa dan menempatkan pad pada ruang target. Penempatan dievaluasi dari posisi, orientasi, kedalaman, cakupan kontak dan jalur masuk yang dapat dicapai. Melewati hati/usus atau dinding abdomen tidak menjadi jalan pintas yang sah.
5. Penempatan dikonfirmasi setelah pad dilepas dan stabil di zona selama interval teknis singkat. Interval ini menyaring getaran tracking; ini bukan durasi kompresi klinis.
6. Packing efektif mengurangi laju perdarahan lokal sesuai state kasus. Warna pad dapat menjadi lebih basah/gelap, tetapi perubahan warna saja tidak membuktikan hemostasis. Mengambil kembali pad menghapus kontribusinya dan dapat menaikkan kembali laju perdarahan.
7. Setelah seluruh zona wajib efektif dan jumlah dalam rentang skenario, fase 3 menyimpan hasil lalu mengarahkan evaluasi sumber hati yang masih aktif.

| Kuadran pasien | Jenis ruang target pada model |
| --- | --- |
| Kanan atas | Zona perihepatik yang dipersiapkan di sekitar hati, dengan subzona yang mendukung cakupan packing. |
| Kiri atas | Zona sekitar limpa yang dipersiapkan, sambil melindungi struktur di sekitarnya. |
| Kanan bawah | Ruang intraperitoneal kanan bawah/parakolik/pelvis sesuai anatomi kasus. |
| Kiri bawah | Ruang intraperitoneal kiri bawah/parakolik/pelvis sesuai anatomi kasus. |

Keempatnya bukan empat stiker di atas permukaan usus. Target dibuat sebagai volume ruang dan permukaan pendukung. Packing intraperitoneal ini juga tidak diberi label sebagai preperitoneal pelvic packing untuk fraktur pelvis.

### Tangan asisten dan akses organ

- Gunakan mesh/skeleton tangan yang sudah tersedia di paket Meta XR. Inventaris lokal mencakup `com.meta.xr.sdk.core/Meshes/HandTracking/OculusHand_L.fbx` dan `OculusHand_R.fbx`; model XR Hands juga tersedia. Buat prefab asisten visual dengan pose tersendiri, material menyerupai sarung tangan dan animasi terarah.
- Asisten memiliki rig sendiri. Komponen tracking/interactor milik tangan pemain tidak diduplikasi sebagai pengendali asisten; tangan asisten tidak mengikuti posisi tangan pemain atau mengambil alih tracking.
- Pemicu menggunakan kasa yang sedang dipegang di koridor akses yang cukup luas, bukan hanya menyentuh titik jawaban benar. Dengan demikian asisten tidak menjadi petunjuk posisi tersembunyi pada Assessment. Gunakan ambang masuk/keluar berbeda dan jeda agar tangan tidak berkedip saat tracking bergetar.
- Gerak organ memakai pose lokal dan jalur yang dipersiapkan untuk tiap zona, bukan simulasi soft body atau tarikan fisika bebas. Akar pembuluh dan struktur yang dilindungi tidak ikut terseret sembarang. Setelah pad terpasang, jangan mengembalikan organ ke pose awal yang menembus atau mengeluarkan pad.
- Asisten menyelesaikan persiapan ruang sebelum posisi pad dinilai. Waktu animasi wajib yang menghalangi aksi pemain dikecualikan dari jam tugas secara konsisten dan dicatat.
- Bantuan akses adalah bagian tetap skenario untuk Training maupun Assessment. Mematikan ghost tidak mematikan asisten, dan kemunculan asisten wajib tidak dihitung sebagai permintaan hint. Label penjelasan serta ghost tetap bantuan opsional yang dicatat.
- Semua pose organ, tangan, retractor dan target dikembalikan saat restart. Pause/tracking loss membekukan animasi bersama model prosedur.

### Hitungan dan penilaian

Usulan untuk uji interaksi pertama adalah dua pad lipat per kuadran, delapan total, ditambah stok cadangan yang tetap tercatat. Nilai ini harus dapat diubah per kuadran dan akan ditinjau setelah ukuran pad serta target sesuai model. Dua pad per kuadran bukan rekomendasi klinis.

Satu pad hanya dapat mengisi satu penempatan sah. Dua pad yang menempati tempat persis sama tidak menghasilkan cakupan ganda. Sistem mencatat jumlah sedang terpasang, jumlah pernah digunakan, reposisi, pad keluar dan pad berlebih secara terpisah. Pad yang hilang tidak dihapus diam-diam dari hitungan.

Progres memeriksa posisi efektif, jumlah dalam rentang, dan kestabilan. Kurang atau berlebih mengurangi komponen hitungan; menambah pad pada tempat yang salah tidak otomatis meningkatkan kontrol perdarahan. Kesalahan komputasional dicatat dengan alasan yang jelas. Label klinis seperti critical error atau abdominal compartment syndrome tidak ditetapkan hanya dari jumlah pad buatan pengembang.

Pad yang dikeluarkan memakai area penampungan dan pencatatan tersendiri, terpisah dari disposal bekuan. Pencatatan item diperlukan; kasa yang sengaja tetap dipasang untuk damage control dibedakan dari benda yang tidak sengaja tertinggal. Tidak ada simulasi penutupan abdomen pada lingkup ini. [AORN, 2026](https://www.aorn.org/article/5-retained-surgical-items-questions-answered)

### Bantuan visual

- Ghost pad menunjukkan ruang, arah dan lipatan penempatan. Target berikutnya dipilih berdasarkan kebutuhan cakupan, bukan sekadar titik terdekat tangan.
- Warna dan teks membedakan belum sesuai, hampir sesuai dan efektif. Warna bukan satu-satunya petunjuk.
- Training menampilkan lokasi serta hitungan latihan per kuadran dan petunjuk mengambil pad berikutnya. Assessment menyembunyikan jawaban posisi; bantuan tetap dapat diminta dan dicatat.
- Ghost tidak menarik pad menembus organ. Bila stabilisasi kecil setelah release digunakan, posisi sebelum stabilisasi menjadi dasar skor dan bantuan tersebut dicatat.
- Target tetap mengikuti anatomi yang dipaparkan; bagian dalam tubuh tidak dibuat transparan terus-menerus untuk mempermudah penilaian.

## Fase 4 dan interaksi Pringle

### Anatomi dan prasyarat

MainScene sudah memiliki objek Liver, Lesser omentum, Proper hepatic artery, Hepatic portal vein dan Bile duct. Penelusuran nama scene belum menemukan objek tersendiri bernama hepatoduodenal ligament. Nama objek saja belum memvalidasi letak dan hubungan anatominya.

Sebelum mekanik dinilai, perlu memeriksa geometri dan menyiapkan representasi ligamentum/pedikel yang terhubung ke struktur sebenarnya. Jika belum memadai, gunakan model sementara berlabel yang dapat diganti. Jangan menaruh target klem pada koordinat perkiraan yang tidak sesuai anatomi. Akses di belakang pedikel dan retraksi hati disiapkan asisten; diseksi halus tidak dinilai pada lingkup ini.

Selubung target menggambarkan pedikel sebagai satu kesatuan. Adanya struktur saluran empedu di dalam wilayah ligamentum tidak boleh membuat seluruh pemasangan yang benar ditolak oleh aturan collider. Sebaliknya, menjepit saluran empedu saja atau melewatkan komponen inflow tidak dianggap keberhasilan Pringle. Bagian anatomi dan panjang rahang harus diperiksa bersama.

### Dua objek sementara

Pasangan objek yang dipilih pengguna adalah applier/remover yang dipegang pemain dan bulldog clamp yang dapat dipasang/dilepas dari ujungnya. Klem memiliki rahang bergerak dan pegas visual; applier memiliki sambungan yang hanya menerima model klem yang cocok. Klem tetap pada pedikel setelah applier dilepas.

Produsen menyediakan pasangan clip applier/remover serta beberapa ukuran dan bentuk bulldog. Katalog menjadi referensi visual, bukan bukti bahwa setiap pilihan sesuai untuk pedikel kasus ini. Model rahang dan cakupannya akan menjadi konfigurasi yang dapat diganti. [Aesculap, katalog instrumen](https://www.aesculapusa.com/content/dam/aesculap-us/us/website/aesculap-inc/healthcareprofessionals/or-soultions/pdfs/26-0028-doc465-rev-s-laparoscopic-catalog-compressed.pdf)

### Urutan interaksi

1. Pemain melihat perdarahan hati masih berlangsung setelah kontrol awal dan akses target telah disiapkan.
2. Ambil applier dan muat klem pada sambungan yang sesuai. Sistem tidak menganggap applier dan klem sebagai satu objek permanen.
3. Buka/operasikan klem melalui aksi sengaja. Klem pegas memiliki keadaan dasar tertutup; aktuasi applier membukanya dan pelepasan aktuasi memungkinkan rahang menutup sesuai mekanisme pasangan instrumen. Jangan menyalin gerak rahang applier ke rahang bulldog dengan arah yang keliru. Controller memakai trigger terpisah dari grab. Untuk hand tracking, rencanakan tuas virtual yang dapat ditekan tangan lain; jangan memakai pinch yang sama sekaligus sebagai grab dan perintah menutup tanpa uji ergonomi.
4. Bawa rahang terbuka mengelilingi wilayah pedikel melalui ruang akses yang tersedia. Ghost menunjukkan pose dan arah rahang, bukan hanya pusat objek.
5. Konfirmasi penutupan. Validasi meliputi posisi, orientasi, cakupan seluruh target inflow, prasyarat akses, serta tidak melintasi jaringan di luar jalur yang diperbolehkan.
6. Lepaskan sambungan applier. Rahang klem harus tetap tertutup dan berada pada target; baru tahap ini menghasilkan keberhasilan pemasangan.
7. Amati respons perdarahan. Pada kasus luka hati yang dipilih, aliran baru berhenti atau berkurang drastis ketika oklusi benar; darah yang sudah ada tidak hilang seketika. Pilihan interpretasi singkat dapat digunakan untuk memenuhi LO-05, dengan jawaban dan bantuan dilaporkan terpisah dari skor posisi/waktu.
8. Tempatkan kasa penekan/perihepatik terarah pada zona yang disiapkan di sekitar cedera. Kasa tidak dimasukkan ke dalam robekan hati. Tangan asisten membantu akses bila perlu. Pemeriksaan kontak, cakupan dan kestabilan adalah proksi kompresi untuk simulasi, bukan pengukuran gaya nyata.
9. Tangkap kembali klem dengan applier, buka, keluarkan dan tempatkan di baki. Kasa penekan tetap pada posisi; packing fase 3 yang masih dibutuhkan tidak dihapus atau dihitung ulang sebagai pemasangan baru.
10. Evaluasi kembali aliran setelah pelepasan. Fase baru selesai jika penanganan awal pada kasus ini tetap efektif dan semua langkah wajib terkonfirmasi. Jika darah kembali deras, pemain perlu menilai ulang posisi kasa/kontrol sementara; sistem tidak mengumumkan keberhasilan hanya karena klem pernah terpasang.

State klem dicatat sebagai tersedia, dimuat, dibuka, diposisikan, tertutup, dilepas dari applier, ditangkap kembali dan dikeluarkan. Kedekatan dengan ghost tidak otomatis menutup klem. Klem tertutup tidak dapat ditarik lepas langsung dengan tangan sebagai cara normal melepasnya.

Durasi oklusi dicatat terpisah dari waktu menuju pemasangan benar. Interval pengamatan singkat dalam VR tidak diberi label batas aman iskemia. Bila kelak tersedia kasus dengan perdarahan yang tidak merespons Pringle, respons itu menjadi petunjuk evaluasi sumber lain; manipulasi vena besar tidak dibuka otomatis sebagai tugas baru.

### Kasa penekan dan respons setelah pelepasan

Kasa penekan diterjemahkan sebagai kompresi/packing perihepatik yang mendukung cedera dari luar. Ini berbeda dari sekadar menutup permukaan luka dengan kasa, atau menyumpal kasa ke dalam robekan. Perihepatic packing dipakai untuk kompresi ekstrinsik; penambahan kasa tidak otomatis berarti perdarahan terkontrol. [Western Trauma Association, Note B](https://www.westerntrauma.org/western-trauma-association-algorithms/operative-management-of-adult-blunt-hepatic-trauma/note-b/)

Untuk uji interaksi, sediakan satu target pad kompresi tambahan di fase 4 dengan jumlah dan cakupan yang dapat diubah setelah kalibrasi aset. Angka ini bukan jumlah yang direkomendasikan pada operasi nyata. Nilai fase 3 disimpan saat transisinya selesai; pad tambahan fase 4 memiliki kelompok penilaian sendiri agar tidak mengubah skor atau menggandakan kredit fase 3. Seluruh pad tetap masuk inventaris pasien yang sama.

Model kasus membedakan tiga keadaan: inflow masih aktif; inflow ditekan sementara oleh klem; inflow sudah kembali setelah pelepasan dengan derajat perdarahan yang dipengaruhi packing efektif. Klem tidak menyembuhkan sumber cedera. Pada kasus latihan yang dipilih, packing terarah yang efektif dapat mempertahankan kontrol sementara setelah klem dilepas. Jika tidak efektif, aliran meningkat lagi. Ini merupakan konfigurasi kasus, bukan janji bahwa langkah tersebut cukup untuk semua luka hati.

Pelepasan dengan applier tetap dapat dilakukan lebih dini; kondisi kasa yang belum sesuai tidak membuat mekanisme klem terkunci secara tidak realistis. Yang dibatasi adalah kredit penyelesaian. Setelah pelepasan dini, aliran kembali sesuai state kasus dan percobaan dicatat. Pemain dapat memperbaiki penanganan sementara menggunakan alat yang tersedia; tidak ada aturan gagal/kematian berdasarkan tenggat buatan yang diklaim klinis.

Penyelesaian latihan tidak berarti pasien telah mendapat hemostasis definitif. Akhir segmen menjeda simulasi untuk debrief dan mencatat kontrol sementara serta kebutuhan penanganan lanjutan; tidak menampilkan pesan pasien sembuh atau abdomen siap ditutup hanya karena Pringle dan packing sementara pernah berhasil.

## Rancangan skor yang dapat diubah

Bobot dan waktu berikut merupakan usulan pengembangan untuk pilot. Kebenaran tindakan adalah syarat penyelesaian; waktu cepat tidak dapat meluluskan penempatan yang salah.

| Fase | Komponen skor tugas | Usulan kurva waktu |
| --- | --- | --- |
| 3 | 50% kesesuaian posisi/cakupan, 30% kesesuaian jumlah per kuadran, 20% efisiensi waktu | Nilai waktu penuh sampai 120 detik, turun linear sampai nol pada 300 detik. |
| 4 | 70% kesesuaian pose/cakupan rahang, 30% waktu menuju pemasangan benar dan pelepasan applier | Nilai waktu penuh sampai 60 detik, turun linear sampai nol pada 180 detik. |

Kesesuaian kasa penekan, urutan penempatannya sebelum pelepasan dan evaluasi respons setelah pelepasan menjadi syarat penyelesaian fase 4. Metrik posisi kasa tambahan dan durasi seluruh rangkaian tetap dilaporkan, tanpa mengubah bobot 70/30 menjadi penalti tersembunyi. Durasi pemasangan klem dan durasi total fase 4 dibedakan agar efisiensi pemasangan tidak menyamarkan langkah pengamatan/penanganan akhir yang dilewati.

Jam aktif dimulai setelah brief selesai dan prasyarat/aset yang diperlukan tersedia. Waktu mengambil alat termasuk waktu tugas. Animasi akses asisten yang tidak dapat dipercepat pemain dikecualikan. Pause dan kehilangan tracking membekukan model serta jam aktif, dicatat sebagai interupsi; waktu dinding disimpan terpisah. Membaca hint selama tugas aktif tidak menghentikan waktu secara tersembunyi.

Simpan kesalahan posisi dalam milimeter, kesalahan sudut, cakupan, kedalaman, waktu per kuadran, waktu pemasangan, hitungan penggunaan, percobaan gagal dan durasi oklusi sebagai data mentah. Toleransi pose/volume harus dikalibrasi terhadap model dan dapat diedit. Pemasangan awal yang salah tidak hilang dari laporan setelah diperbaiki. Percobaan tidak selesai diberi label incomplete, bukan sukses dengan skor waktu.

Skor operasional fase 3–4 ini dipisahkan dari rancangan skor kognitif Tabel 3.10 skripsi: urutan 30%, keputusan 30%, penghindaran critical error 20%, efisiensi 10%, kemandirian 10%. Raw events memungkinkan pemetaan ke sana setelah aturan ahli ditetapkan. Jangan mengklaim skor tugas baru sudah sama dengan indeks kognitif tersebut atau sudah membuktikan kompetensi klinis.

Skor fase 1–2 dan gabungan lamanya tetap tersedia dengan versi semula. Untuk run empat fase, tampilkan empat hasil dan usulan rata-rata berbobot sama sebagai agregat latihan baru. Konfigurasi bantuan dan versi kasus disertakan agar hasil berbeda tidak dibandingkan tanpa konteks.

## Implementasi Unity yang direncanakan

| Komponen | Tanggung jawab |
| --- | --- |
| Pengembangan `DclScenarioController` | Tambahkan state packing, evaluasi sumber, persiapan/pemasangan/pengamatan Pringle, kompresi perihepatik terarah, pelepasan, evaluasi ulang dan debrief; enum lama tidak diubah maknanya secara tidak sengaja. |
| Profil kasus fase 3–4 | Sumber perdarahan, target lokal terhadap anatomi, hitungan, pose rahang, kurva skor dan visual pengganti. |
| Sistem sumber perdarahan | Aliran masuk terukur dalam unit simulasi; efek packing dan klem berlaku pada sumber terkait, bukan menghapus seluruh efek darah global. |
| Evaluator packing | Penugasan pad unik ke subzona, cakupan, hitungan, stabilitas, reposisi dan penolakan penetrasi. |
| Presenter akses asisten | Tangan visual dari aset XR, pemicu koridor akses, gerak organ pada jalur terbatas, pose saat pad terpasang dan pemulihan pose saat restart. |
| Applier/klem dan evaluator Pringle | State dua objek, muat/lepas/tangkap kembali, pose dan cakupan rahang serta pencatatan oklusi. |
| Panduan, UI dan laporan | Ghost yang dapat dimatikan, instruksi ID/EN, hint Assessment, timeline, data mentah serta skor tiap fase. |

Prefab sementara yang dibuat saat implementasi: laparotomy pad lipat, baki pad bersih, penampungan pad keluar, tangan asisten dari mesh XR, applier, bulldog clamp, model pedikel jika perlu, ghost pad dan ghost klem. Pivot, ukuran dalam meter dan titik sambungan didokumentasikan agar aset final dapat mengganti visual tanpa mengubah scoring.

Untuk Quest, gunakan mesh sederhana, sedikit collider per pad, deformasi visual terbatas dan pool objek. Hindari simulasi kain/soft body seluruh kasa dan solver cairan penuh. Ghost hanya aktif ketika perlu; bahan dipakai bersama. Kinerja harus diprofilkan pada kedua headset, termasuk ketika pad, darah dan UI tampil bersamaan.

Refaktor reservoir perlu menjaga pencatatan darah: jumlah awal + aliran masuk = tersisa + tersuction + tertahan pada pad + keluar dari reservoir yang tercatat. Tampilan darah dibatasi untuk kinerja, tetapi pembatas tampilan tidak boleh menghapus volume dari laporan tanpa catatan.

## Tahap pengerjaan dan pemeriksaan

1. Gunakan keputusan pengguna di bawah, periksa anatomi/akses dan buat profil kasus beserta diagram zona serta pose klem yang dapat ditinjau.
2. Buat prefab sementara dan tutorial interaksi bebas skor, termasuk pengoperasian applier pada kedua input.
3. Implementasikan sumber perdarahan, packing serta feedback, kemudian transisi yang beralasan ke kasus hati.
4. Implementasikan pasangan applier/klem, validasi target, respons darah, pad kompresi tambahan, pelepasan dan evaluasi respons ulang.
5. Integrasikan UI, bantuan Assessment, laporan empat fase, pause, restart dan recovery tanpa duplikasi hitungan.
6. Uji scoring dan state: jumlah kurang/lebih, pad ganda, salah kuadran, penetrasi, target tertutup, ukuran rahang tidak mencukupi, klem salah arah, applier belum dilepas, kasa kompresi belum efektif, pelepasan dini/reklamping dan kehilangan tracking. Periksa bahwa asisten tetap bekerja saat ghost mati, tidak membuka jawaban posisi Assessment, tidak menghilangkan pad dari inventaris dan tidak memindahkan tangan pemain.
7. Jalankan regresi fase 1–2 dan efek darah, lalu uji alur empat fase pada anatomi MainScene dan kompilasi Android. Periksa tampilan sebelum/sesudah packing serta clamp dari kedua mata pada perangkat.
8. Lakukan uji Quest 2/3S dan review ahli terhadap zona, alat, urutan alternatif, respons perdarahan, hitungan/rubrik dan interpretasi hasil. Hasil desktop atau shader compile saja tidak membuktikan kenyamanan, frame rate atau validitas klinis.

## Keputusan pengguna yang sudah diterima

| Pertanyaan | Keputusan |
| --- | --- |
| Dua objek fase 4 | Applier dan klem bulldog terpisah; klem tetap pada target saat applier dilepas. |
| Kasus dan akhir fase 4 | Luka hati; amati aliran berhenti/berkurang drastis setelah Pringle benar, tempatkan kasa penekan sebagai penanganan awal, lalu pemain melepas klem. Evaluasi ulang aliran melengkapi rangkaian sebelum debrief. |
| Akses organ | Tangan asisten dari aset XR muncul saat kasa mendekat dan membantu memindahkan organ melalui gerak terbatas. Pemain fokus menempatkan kasa. |
| Rubrik dan instrumen final | Belum tersedia arahan dokter. Gunakan default prototipe yang dapat diubah, dengan model/pose anatomi dan instrumen tetap memerlukan review ahli. |

Tidak ada pertanyaan desain tambahan yang harus dijawab untuk menyelesaikan perencanaan. Verifikasi anatomi, kesesuaian alat dan uji ergonomi merupakan bagian pekerjaan implementasi/review, bukan konfirmasi ulang atas pilihan pengguna.

## Catatan implementasi

- MainScene menggunakan `Default Scenario` dengan `includeHemorrhageControl` aktif; opsi nonaktif mempertahankan alur dua fase. Enum lama tetap memiliki nilai 0–4, dan state baru ditambahkan tanpa mengubahnya.
- Kelas baru adalah `DclTraumaAnatomy`, `DclPackingSystem`, `DclPackingEvaluator`, `DclPackingPad`, `DclPringleTool`, `DclHemorrhage`, dan `DclHemorrhageProcedure`. Panduan aktual ada di [kontrol fase 3–4](../../Assets/Script/Surgery/DCL_PHASE34_README.md).
- Tangan asisten memakai mesh Meta XR dan rig tersendiri. Paparan organ memakai pose kinematik terbatas; omentum diberi presentasi terlipat sementara. Tilt/offset hati, offset pedikel dan offset kompresi dapat dikalibrasi. Ini bukan model gaya jaringan atau diseksi halus.
- Target perisplenic dikalibrasi ke permukaan lateral limpa agar jalurnya tidak salah melewati mesocolon. Dasar reservoir disesuaikan agar setiap sampel keterlihatan dapat terpapar meskipun ada inflow kecil yang berlanjut.
- Kasa dinilai pada pose pelepasan dan distabilkan saat kontak sesuai tanpa ditarik ke pusat ghost. Kasa cadangan biasa dapat memenuhi kompresi fase 4. Kredit hitungan memakai ID unik; slot yang sama tidak dapat dihitung dua kali.
- Uji empat fase juga memeriksa pelepasan klem dini yang mengembalikan perdarahan, hilangnya packing awal yang mencegah debrief sukses, pause/restore pose, pemulihan role kasa setelah restart serta penyembunyian pad yang sudah diparent ke anatomi ketika skenario dinonaktifkan.
- Alat/aset/proksi dan nilai skenario belum merupakan instrumen atau rubrik klinis tervalidasi. Tidak ada klaim bahwa kompilasi Android membuktikan tracking, kenyamanan, stereo atau frame time pada headset.
- Android player assemblies, shader Vulkan/OpenGL ES 3 dan bundle prefab termasuk tangan XR lulus kompilasi. Regresi dua fase lulus 91 assertion; efek darah pembuluh lulus 33 assertion. Ruang/kedalaman packing final tetap memerlukan review anatomi agar target kontak prototipe tidak disalahartikan sebagai teknik penempatan klinis yang sudah tervalidasi.

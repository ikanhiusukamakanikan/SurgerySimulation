# Rancangan penalti dan diagram Highest Penalty Occurrence

Status: rancangan telah diterapkan sebagai sistem insiden, detektor geometri/event, diagram hasil, dan penghentian klinis dengan peringatan. Lihat `Assets/Script/Surgery/DCL_SAFETY_README.md` untuk perilaku dan batas implementasi. Keputusan pengguna: indeks keselamatan terpisah, cedera virtual dengan respons visual/perdarahan yang sesuai, dan urutan diagram berdasarkan total dampak.

Versi usulan: `prototype-penalties-1`. Poin berikut adalah keputusan desain awal yang dapat diubah; bukan bobot klinis tervalidasi, perkiraan mortalitas, atau data prevalensi kesalahan. Istilah risiko tinggi menunjukkan prioritas evaluasi simulator. Label clinical critical error tetap memerlukan review ahli, sebagaimana rancangan skripsi.

## Hasil yang ditampilkan

- **Skor tugas:** empat skor posisi, cakupan, jumlah dan waktu yang sudah ada, beserta gabungannya. Rumus lama tidak diubah.
- **Indeks keselamatan:** `max(0, 100 - total poin penalti unik)`.
- **Highest Penalty Occurrence / Kesalahan dengan Dampak Penalti Tertinggi:** diagram batang horizontal, dari total poin tertinggi ke terendah.
- Status penyelesaian, bantuan dan cakupan detektor ditampilkan terpisah. Sesi yang dihentikan tetap incomplete, meskipun indeks keselamatannya tinggi.

Tidak ada penjumlahan tersembunyi antara indeks keselamatan dan skor tugas. Kesalahan posisi dapat berpengaruh pada skor keterampilan serta tercatat pada indeks prosedur, tetapi kedua angka tidak dikurangkan lagi dari satu skor akhir yang sama. Indeks ini merupakan umpan balik untuk debrief, bukan sertifikasi kompetensi atau prediksi kondisi pasien.

Training dan Assessment menggunakan definisi insiden serta bobot yang sama. Training dapat memberi feedback dan koreksi langsung. Assessment tetap menampilkan konsekuensi nyata seperti darah baru dan peringatan keselamatan generik, tetapi rincian jawaban/skor kesalahan dibuka di debrief atau melalui hint yang dicatat. Bantuan tidak masuk sebagai penalti keselamatan.

## Daftar penalti yang diusulkan

Status deteksi:

- **E:** ada event/data dasar pada implementasi sekarang; tetap memerlukan klasifikasi dan penghitung insiden.
- **D:** memerlukan detektor, interaksi atau model tambahan. Belum boleh dilaporkan sebagai sudah dinilai.

| ID | Kesalahan yang dapat diberi penalti | Poin | Unit kejadian dan syarat | Dasar deteksi |
| --- | --- | ---: | --- | --- |
| P01 | Cedera baru pada pembuluh besar yang dilindungi | 40 | Satu cedera terkonfirmasi pada struktur berisiko tinggi yang ditetapkan dalam kasus, bukan sekadar label semua arteri | D: penerima cedera dan sumber perdarahan baru |
| P02 | Perforasi baru dinding usus | 35 | Satu defek menembus dinding yang terkonfirmasi; kontak atau sentuhan serosa tidak cukup | D: model cedera/defek |
| P03 | Robekan baru hati, limpa atau organ padat lain | 25 | Satu lokasi luka bermakna baru, dengan bukti cedera virtual yang sesuai | D: cedera visual dan sumber darah |
| P04 | Cedera baru pembuluh lain | 20 | Satu lokasi cedera vaskular terkonfirmasi yang bukan P01 | D: penerima cedera vaskular |
| P05 | Struktur non-target benar-benar terjepit | 25 | Rahang benar-benar tertutup pada struktur salah, misalnya usus atau saluran empedu terisolasi; tidak untuk aplikasi yang sudah ditolak | D: state salah-jepit dan identifikasi struktur |
| P06 | Kasa dimasukkan ke dalam robekan hati atau zona terlarang | 20 | Satu penempatan terkonfirmasi ke zona terlarang; salah posisi biasa hanya P11 | D: zona terlarang yang divalidasi |
| P07 | Pelepasan Pringle tanpa kontrol pengganti yang memicu perdarahan kembali pada kasus ini | 15 | Satu episode pelepasan tidak terencana disertai kenaikan aliran dan kompresi belum efektif | E: `early_clamp_release`, state klem/kompresi dan aliran |
| P08 | Menyatakan kontrol selesai ketika perdarahan masih tidak terkontrol | 15 | Satu deklarasi selesai yang salah, bukan sekadar sedang membutuhkan waktu untuk mengontrol | D: aksi konfirmasi dan pemeriksaan sumber aktif |
| P09 | Hilangnya packing efektif yang menyebabkan perdarahan tak terkontrol tanpa pengganti | 10 | Satu episode hilang kontrol setelah masa toleransi reposisi; mengambil pad untuk penilaian/penyesuaian tidak otomatis salah | E: `pad_removed`, cakupan dan sumber darah |
| P10 | Oklusi melebihi batas waktu skenario latihan | 5 per 30 detik; maksimum 20 per episode | Satu episode oklusi, dengan poin bertambah menurut durasi; peringatan dulu | E: timer oklusi; perlu timer per episode |
| P11 | Kasa dilepas pada posisi, orientasi atau kontak yang tidak efektif | 4 | Satu upaya placement di area operasi setelah akses siap; tidak dihitung setiap frame | E: `pad_rejected_*`, pose dan state asisten |
| P12 | Kasa tambahan melampaui rentang skenario di suatu kuadran | 3 per pad tambahan | Satu pad-ID yang menambah kelebihan terkonfirmasi; bukan semua pad di kuadran dianggap salah | E: hitungan/ID pad; perlu aturan rentang dan konfirmasi |
| P13 | Kuadran wajib belum efektif ketika pemain menyatakan packing selesai | 8 per kuadran | Dinilai pada deklarasi selesai, bukan saat fase baru dimulai atau saat sedang mengisi kuadran | D: konfirmasi fase; data hitungan/cakupan sudah ada |
| P14 | Upaya penempatan klem ditolak karena pose, cakupan atau jalur tidak sesuai | 5 | Satu aktuasi penutupan yang gagal di area operasi; berbeda dari salah-jepit nyata P05 | E: `clamp_rejected`, perlu reason code |
| P15 | Mempertahankan suction yang terhalang jaringan | 2 | Satu kontak terhalang yang berlanjut lebih dari 2 detik; tidak menyatakan jaringan sudah cedera | E: `tip_obstructed` dan state suction |
| P16 | Bekuan dilepas di luar wadah tujuan | 2 | Satu release salah pada tugas pembuangan, bukan sekadar sedang membawa bekuan | D: klasifikasi release; event disposal benar sudah ada |
| P17 | Insisi baru menyimpang di luar koridor yang disetujui | 5 | Satu stroke potongan berkomitmen di luar jalur; gerak di udara tidak dihitung | E: `CutCommitted` dan footprint insisi |
| P18 | Menyatakan sesi selesai dengan klem masih menjepit tanpa rencana handover | 10 | Satu deklarasi selesai; berlaku untuk skenario ini yang memang mewajibkan pelepasan | D: konfirmasi akhir; state klem sudah tersedia |
| P19 | Selisih inventaris kasa/klem yang belum direkonsiliasi saat deklarasi akhir | 8 | Satu ketidaksesuaian audit, bukan semua kasa yang sengaja tetap dipasang dianggap tertinggal | D: audit inventaris dan konfirmasi akhir |
| P20 | Cedera baru saluran empedu | 30 | Satu defek baru terkonfirmasi; dipisahkan dari perdarahan pembuluh | Tambahan implementasi; aktif jika receiver saluran empedu tersedia |

Kolom E/D di atas menyimpan penilaian awal sebelum implementasi. Runtime sekarang menyediakan event/detektor tersebut sesuai cakupan geometri pasien; status aktif, tidak tersedia, atau dinonaktifkan diekspor per aturan. Deteksi tidak mengukur gaya atau menyediakan validasi klinis. P12 pada runtime dikhususkan untuk kasa tambahan pada kontak valid yang telah terisi; tambahan dengan pose buruk memakai P11 agar satu placement tidak dikenai dua penalti.

Permintaan tambahan pengguna: kesalahan yang membuat fase sekarang/berikutnya tidak dapat dilanjutkan menghentikan simulasi. Implementasi membekukan fase, darah, timer dan interaksi klinis serta menyimpan status belum selesai, dengan peringatan dan akses hasil/restart. Default: cedera baru yang tidak memiliki penanganan dalam skenario dan salah-jepit nyata menghentikan sesi; kesalahan yang masih dapat diperbaiki tetap berlanjut. Ini batas kemampuan kasus, bukan diagnosis kematian pasien.

P01 dan P04 saling eksklusif pada satu luka. Keparahan P03 dapat dibagi lagi setelah definisi cedera superfisial dan bermakna disetujui ahli. Seluruh kategori perlu pengujian bersama pembimbing sebelum digunakan sebagai penilaian klinis.

## Dasar medis dan batas penafsiran

Packing hati bertujuan memberi kompresi dari sekitar organ. Memasukkan pad ke dalam laceration bukan padanan dari packing perihepatik. Ini mendasari pemisahan salah posisi ringan P11 dan penempatan ke zona berbahaya P06. [Western Trauma Association, Note B](https://www.westerntrauma.org/western-trauma-association-algorithms/operative-management-of-adult-blunt-hepatic-trauma/note-b/), [Liver injury: What you need to know](https://doi.org/10.1097/ta.0000000000004684)

Pringle mengontrol inflow hati sementara. Perdarahan yang tetap berlangsung dapat memiliki sumber lain; sistem tidak boleh menyimpulkan posisi klem salah hanya karena darah belum berhenti. Penilaian pose dan interpretasi respons harus dibedakan. [WSES, 2020](https://link.springer.com/article/10.1186/s13017-020-00302-7)

Ligamentum hepatoduodenale dinilai sebagai pedikel dalam target manuver ini. Adanya saluran empedu di dalam wilayah pedikel yang benar tidak otomatis memicu P05. Salah-jepit saluran empedu terisolasi atau struktur non-target lain harus dibedakan dari oklusi pedikel yang memang dimaksud.

Durasi dan pola oklusi memerlukan konteks klinis. P10 adalah batas waktu tugas, bukan diagnosis iskemia, nekrosis, atau batas aman universal. Durasi kumulatif dan episode kontinu sama-sama disimpan untuk review; interval latihan tidak dikonversi otomatis menjadi waktu operasi nyata.

Semua benda yang digunakan harus dapat dipertanggungjawabkan. Pada DCL, pad yang sengaja dipasang dan dicatat tidak sama dengan benda yang tidak sengaja tertinggal. Skenario sekarang belum menyimulasikan penutupan abdomen, sehingga P19 diberi label selisih inventaris, bukan diagnosis retained surgical item. [AORN, 2026](https://www.aorn.org/article/5-retained-surgical-items-questions-answered)

## Cara menghitung satu kejadian

### Insiden, bukan frame

Setiap insiden menyimpan ID unik, jenis, fase, waktu awal/akhir, tool-ID, target-ID, posisi, aktor, bukti, poin dan penyelesaiannya. Perubahan collider enter/stay atau log berulang menjadi bukti untuk insiden yang sama.

- Kontak biasa, gerak di udara dan hover pada ghost bukan kejadian cedera.
- P11 dinilai saat pad dilepas dengan niat placement di area operasi, setelah asisten siap. Pengembalian pad ke baki bersih, drop karena tracking hilang, atau release di luar tugas perlu klasifikasi tersendiri.
- P14 dinilai pada satu perintah penutupan yang ditolak. Memegang klem dalam pose salah selama beberapa frame tidak menambah kejadian sebelum ada upaya baru.
- Untuk kontak kontinu seperti suction, toleransi awal 2 detik diberikan. Setelah dinilai, kontak yang sama selama 10 detik tetap satu episode. Episode diakhiri setelah keluar dari kondisi buruk selama 0,5 detik; masuk kembali dapat membuka insiden baru.
- P17 memakai stroke-ID dan footprint potongan unik. Banyak triangle dari satu luka bukan banyak kesalahan. Potongan berulang pada luka yang sama hanya menjadi kejadian tambahan bila menambah cedera/ekstensi baru yang terkonfirmasi.
- P09 memakai masa toleransi reposisi awal 3 detik serta bukti kehilangan kontrol aliran tanpa pengganti. Nilai ini parameter anti-noise latihan, bukan waktu klinis.

### Hubungan sebab dan akibat

Gunakan `parentIncidentId` atau kelompok sebab yang sama. Satu penutupan klem salah yang menyebabkan robekan organ tidak otomatis mendapat P05 + P03 + penalti perdarahan akibat luka yang sama. Simpan seluruh bukti, lalu pilih kategori utama yang paling sesuai/berat dalam kelompok tersebut. Penyebab dan akibat tetap dapat dibaca pada rincian bar.

Demikian juga, pelepasan klem dini dan perdarahan yang meningkat karena tindakan itu menggunakan satu P07. P08 hanya dapat menjadi kejadian terpisah jika pemain kemudian membuat keputusan baru yang jelas, misalnya mengonfirmasi kontrol sudah selesai meskipun cue yang relevan masih menunjukkan sebaliknya.

Insiden independen di lokasi lain atau tindakan baru yang menambah kerusakan dapat dihitung lagi. Pengelompokan tidak boleh menjadi cara menyembunyikan cedera tambahan yang sebenarnya berbeda.

### Kasus yang memerlukan deklarasi

Game berpindah fase secara otomatis hanya saat syarat terpenuhi. Implementasi juga menyediakan deklarasi eksplisit agar P08, P13, P18 dan P19 tidak menafsirkan setiap state belum lengkap sebagai kesalahan.

Aksi **Periksa/Selesaikan tahap** mengaktifkan pemeriksaan deklarasi tersebut. Pengulangan menekan tombol pada keadaan dan target yang sama adalah satu insiden sampai kondisinya dipulihkan. Menutup aplikasi, pause, restart atau berhenti karena tracking bukan deklarasi bahwa kontrol klinis sudah memadai.

## Timer oklusi P10

Usulan untuk alur latihan singkat saat ini:

| Parameter | Default prototipe |
| --- | --- |
| Peringatan | 90 detik waktu simulasi aktif |
| Penalti mulai | 120 detik oklusi kontinu |
| Tambahan | 5 poin setiap 30 detik setelah itu, termasuk 5 poin pertama saat ambang tercapai |
| Batas per episode | 20 poin |
| Poin pada 120 / 150 / 180 / 210 detik | 5 / 10 / 15 / 20 |

Peringatan bersifat netral dan konsisten pada kedua mode. Ambang dapat diubah instruktur melalui profil; UI menyebut batas skenario latihan. Jangan menampilkan pesan jaringan telah nekrosis pada detik tersebut.

Timer dimulai ketika klem benar-benar tertutup pada target, dan berhenti ketika aliran dibuka kembali. Pause/tracking loss membekukan seluruh model serta jam simulasi; waktu dinding dan interupsi dilaporkan terpisah. Buka-tutup satu frame tidak mereset episode: reset memerlukan pelepasan yang sah sesuai state manuver. Simpan pula waktu oklusi kumulatif agar beberapa episode tidak menyamarkan totalnya.

Peringatan dan penalti durasi bukan alasan untuk selalu melepas klem tanpa kontrol pengganti. Pelepasan terencana/reperfusi yang sah atau instruksi pengajar harus dapat dikecualikan dari P07. Rencana tersebut bergantung pada versi kasus dan aturan ahli.

## Cedera baru dan respons visual

Pilihan pengguna adalah cedera virtual nyata dalam state permainan, bukan hanya penolakan input. Implementasinya direncanakan sebagai berikut:

1. Struktur yang relevan mendapat kategori risiko dan penerima cedera. Label pembuluh besar dipilih secara eksplisit dalam kasus; tidak disimpulkan hanya dari nama material arteri.
2. Detektor alat tajam memeriksa lintasan bilah yang sedang dipegang, penetrasi/gerak yang memenuhi definisi cedera, serta aktor penyebab. Pengurangan gaya/tegangan jaringan tidak diklaim terukur pada Quest.
3. Cedera yang terkonfirmasi membuat marker luka lokal yang mengikuti organ dan menambahkan sumber perdarahan untuk cedera vaskular/organ padat. Darah baru masuk ledger yang sama, bukan hanya efek partikel kosmetik. Luka bawaan kasus tetap terpisah dari cedera iatrogenik baru.
4. Efek disesuaikan dengan struktur. Perforasi usus atau masalah saluran empedu tidak otomatis diberi semburan darah arteri. Jika kontaminasi/kebocoran empedu belum dimodelkan, batas itu ditandai dalam cakupan detektor dan feedback.
5. Salah-jepit aktual memerlukan state baru selain `clamp_rejected`. Aplikasi yang diblokir tetap P14. Model belum boleh menyatakan cedera akibat tekanan hanya dari menyentuh collider.
6. Luka tidak sembuh otomatis setelah poin dikurangi. Kontrol sementara hanya memengaruhi sumber yang memang dapat dikompresi/dikontrol sesuai kasus. Pergerakan asisten dan artefak sistem tidak menjadi kesalahan pemain.
7. Jika muncul cedera yang penanganannya di luar empat fase, simpan hasil dan sediakan jalan ke debrief/handover instruktur dengan status incomplete. Jangan membuat pemain terjebak pada prosedur perbaikan yang belum tersedia atau memalsukan kesembuhan.

Keterbatasan implementasi: insisi terarah tetap dibatasi pada skin patch; setelah pembukaan, receiver organ/pembuluh mendeteksi committed cuts dengan geometri terbatas. Salah-jepit aktual dibedakan dari aplikasi ditolak. Organ tidak dapat ditarik bebas oleh pemain dan gaya robekan/tekan tidak diukur. Cakupan per aturan mengikuti receiver yang tersedia, bukan jaminan seluruh anatomi dan jenis cedera dinilai.

## Diagram hasil

Untuk tiap jenis kesalahan, jumlahkan poin insiden yang dapat ditagihkan setelah pengelompokan:

`TotalJenis = jumlah(poin unik tiap insiden)`

Jika poin tiap insiden konstan, ini sama dengan `JumlahKejadian × PoinPerKejadian`. Untuk P10, satu kejadian dapat bernilai 5–20 menurut durasinya; jumlah episode dan lama oklusi tetap terlihat.

Urutan:

1. Total poin jenis, menurun.
2. Tingkat risiko, menurun bila total seri.
3. Jumlah kejadian, menurun bila masih seri.
4. ID aturan untuk urutan stabil.

Judul yang diusulkan: **Highest Penalty Occurrence**; subjudul **Kesalahan menurut total dampak penalti**. Ejaan Inggris yang benar adalah occurrence. Panjang bar memakai poin total, label menampilkan jumlah kejadian dan perhitungan poin. Warna menandai risiko: rendah, sedang dan tinggi, disertai teks/ikon agar warna bukan satu-satunya pembeda.

Tampilkan lima jenis teratas pada panel VR, dengan scroll/halaman untuk sisanya. Sumbu semua bar menggunakan skala poin yang sama, tidak dinormalisasi per bar. Nilai total tidak berhenti di 100: diagram tetap menunjukkan beban sebenarnya walaupun indeks keselamatan sudah 0.

Jika tidak ada kejadian, tampilkan pesan tidak ada kesalahan terdeteksi pada detektor aktif, bukan bar palsu. Jika belum ada detektor yang aktif, indeks belum tersedia; jangan menampilkan 100/100. Skala sumbu mengikuti maksimum data dalam satu diagram dan semua bar berbagi skala tersebut.

Klik/ray/poke pada bar membuka fase, target, waktu kejadian, bukti ringkas, durasi, tindakan perbaikan dan apakah masalah sudah diselesaikan. Memperbaiki kesalahan memperbaiki state klinis dan progres, tetapi tidak menghapus riwayat kejadian.

Contoh buatan, bukan data pemain:

```text
Robekan organ padat       █████████████████████████  1 × 25 = 25
Placement kasa salah      ████████████████           4 ×  4 = 16
Percobaan klem ditolak    ██████████                 2 ×  5 = 10
Suction terhalang lama    ██                         1 ×  2 =  2

Total penalti 53       Indeks keselamatan 47/100
Skor tugas, misalnya 84/100, tetap ditampilkan terpisah.
```

Frekuensi tinggi dapat mengangkat jenis ringan di atas satu jenis lebih berat jika total dampaknya lebih besar, sesuai pilihan pengguna. Insiden berisiko tinggi tetap diberi badge/callout tersendiri agar tidak terlewat saat berada di luar enam bar teratas.

Detektor yang belum tersedia diberi status **Belum dinilai**, bukan 0 kejadian. Jika detektor cedera utama belum aktif, angka keselamatan disebut **indeks parsial/prototipe** dan cakupannya terlihat. Tidak ada klaim 100/100 berarti seluruh risiko klinis sudah diperiksa.

## Yang tidak mendapat penalti otomatis

- Pause, tracking loss, frame stall, perpindahan hand/controller, atau animasi asisten.
- Meminta hint atau menyalakan ghost; tetap dicatat sebagai bantuan sesuai keputusan sebelumnya.
- Suction di udara, mencari posisi sambil masih memegang alat, atau reposisi pad yang sah; efisiensi sudah tercermin pada waktu tugas.
- Packing yang memang sengaja tetap dipasang dan inventarisnya sesuai.
- Perdarahan bawaan kasus atau perdarahan yang tetap berlangsung karena sumber di luar inflow Pringle.
- Waktu total fase yang lama sebagai penalti tambahan; kurva waktu tugas yang sudah ada tetap menangani efisiensi. P10 khusus episode oklusi, bukan pengulangan penalti karena fase lambat.

## Struktur data dan pemeriksaan implementasi berikutnya

Rencanakan `DclPenaltyProfile`, `DclPenaltyIncident`, `DclPenaltyTracker`, penerima cedera dan presenter diagram yang terpisah dari evaluator skor tugas. Profil menyimpan poin, satuan kejadian, toleransi waktu, batas per episode, kelompok sebab, status detektor, versi rubrik dan istilah ID/EN.

Laporan menambahkan total penalti, indeks keselamatan, cakupan detektor, insiden rinci dan agregat tiap jenis. Gunakan CSV terpisah untuk insiden/agregat agar ringkasan lama tetap dapat dibaca. Reset menyimpan sesi sebelumnya dan membersihkan insiden aktif, timer serta luka tambahan pada percobaan baru.

Pemeriksaan wajib saat diimplementasikan: satu kontak 300 frame tetap satu insiden; kontak kedua yang terpisah terhitung lagi; satu luka multi-triangle tidak digandakan; sebab/akibat tidak ditagihkan dua kali; pad 0/2 saat awal fase tidak dianggap underpacking; klem ditolak tidak menjadi salah-jepit nyata; timer pause tidak berjalan; P10 menghasilkan tepat 5/10/15/20 pada ambangnya; sort seri stabil; total lebih dari 100 tetap tergambar; detektor nonaktif tidak tampil sebagai risiko nol; reset tidak membawa luka/penalti ke percobaan baru.

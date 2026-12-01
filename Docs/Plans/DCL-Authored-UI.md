# Rencana UI prefab dan sprite DCL

Status: UI sudah diimplementasikan sebagai prefab tersimpan pada MainScene, dengan sprite template yang dapat diganti, font yang diberikan, 14 halaman Learning dan 10 soal ScriptableObject. Panduan aset dan penggunaan tersedia pada `Assets/Script/Surgery/DCL_UI_README.md`; bukti validasi disimpan pada `Docs/Validation/DclUi`.

## Referensi dan keputusan pengguna

Referensi visual: `Assets/Assets/Main UI.png`, `Patient UI.png`, dan `Result UI.png`. Semua teks memakai TextMeshPro dengan `Assets/Assets/Font/PlusJakartaSans-VariableFont_wght SDF.asset`.

- UI dibuat sebagai hierarchy Canvas/panel/prefab yang tersimpan dan dapat dilihat serta diedit di Editor. Sprite bentuk/ikon terpisah dan dapat diganti melalui Inspector. Teks tidak dibakar ke gambar.
- Empat menu: Learning, Case Study, Practice, Assessment; ditambah Settings dan Exit.
- Practice maupun Assessment boleh dimulai tanpa lulus Case Study. Keduanya menampilkan popup anjuran; tidak ada penguncian berdasarkan kuis.
- Case Study: 10 soal ABCD, lulus minimal 80%, boleh mengulang. Jawaban dan nilai hanya digunakan untuk layar hasil kuis saat itu; tidak disimpan ke PlayerPrefs, berkas, riwayat kelulusan atau laporan operasi.
- Kasus tetap liver laceration dengan hemoperitoneum untuk skenario operasi. Tidak ada cedera jantung baru.
- Result menggunakan Completed/Stopped, tanpa batas kelulusan simulasi. Skor tugas dan Indeks Keselamatan terpisah.
- Review kembali ke Main Menu kemudian membuka Learning Mode.
- Bahasa Indonesia/Inggris dan dukungan tangan/controller Quest 2/3S diteruskan.

## Cara membuat aset UI

Semua panel utama, tombol, label, slider, slot gambar, tab, popup dan empat batang grafik dibuat sebagai objek UI yang disimpan dalam scene/prefab. Komponen Image memiliki Source Image yang dapat diganti. Kode hanya menghubungkan tindakan, memilih panel, mengisi teks/gambar, memperbarui nilai slider dan panjang/fill grafik. Tidak ada builder UI yang membuat kembali layout di Awake/Start.

UI lama pada `DclProcedureUi` dan `DclPenaltyChart` sekarang membuat hierarchy dan memakai font LegacyRuntime. Jalur itu akan dimigrasikan ke view prefab dengan referensi terserialisasi. Data penilaian/penalti yang sudah ada dipakai kembali. UI klinis, warning dan hasil juga dimigrasikan agar desain baru konsisten.

Paket visual:

- Sprite transparan untuk rounded panel/card, tombol, outline/focus, tab aktif, badge, popup dan lapisan dim.
- Sprite track/fill grafik dan slider; handle slider, radio pilihan ABCD, panah Next/Back.
- Ikon terpisah: buku, studi kasus, alat praktik, penilaian, settings, exit, retry dan review.
- PNG Sprite untuk Unity, sumber bentuk/ikon yang dapat diedit, border 9-slice untuk kartu/tombol, dan prefab reusable untuk setiap komponen.
- Tampilan normal, hover/focus, pressed, selected dan disabled. Ikon dan label menjelaskan keadaan selain warna.
- Gaya mengikuti referensi: abu gelap hangat, kartu hampir hitam, teks terang, biru untuk pilihan aktif, amber/merah untuk perhatian.

Font SDF yang diberikan tersedia, tetapi tabel glyph/character masih kosong dan atlas awal sangat kecil. Karakter UI Indonesia/Inggris, angka, SpO₂, simbol poin dan tanda navigasi akan disiapkan dan diperiksa agar tidak muncul kotak kosong atau jeda rasterisasi saat dipakai di Quest. Referensi font tetap aset yang diminta.

## Alur aplikasi

Rencana awal memakai MainScene yang sudah ada dengan UI root yang ditempatkan di scene. Ini menjaga satu XR rig dan satu pengaturan input. Panel World Space ditempatkan pada jarak baca yang nyaman; tidak mengikuti gerakan kepala setiap frame.

1. Aplikasi dibuka pada Main Menu; tindakan klinis dan waktu penilaian belum aktif.
2. Learning membuka buku satu halaman. Back mengembalikan ke Main Menu.
3. Case Study membuka soal satu per satu, lalu hasil kuis.
4. Klik Practice atau Assessment membuka popup anjuran Case Study, dengan Continue, Back dan akses ke Case Study.
5. Continue membuka Patient Details sesuai mode yang dipilih.
6. Start Procedure memulai fase 1–4. Keluar dari briefing tidak menambah waktu operasi.
7. Selesai normal membuka Result dengan Completed. Kondisi yang menghentikan skenario tetap menampilkan warning terlebih dahulu dan menyediakan akses hasil dengan Stopped.
8. Review membawa pengguna ke Main Menu dan langsung membuka halaman awal Learning.
9. Retry membuka briefing percobaan baru dalam mode yang sama, membuat identitas pasien baru, dan tetap menyimpan hasil operasi sebelumnya sesuai sistem laporan yang sudah ada.

Popup anjuran berlaku untuk kedua mode, bukan hanya Practice. Karena nilai kuis tidak diarsipkan, aplikasi tidak membangun status unlock atau mengklaim pengguna sudah memenuhi prasyarat klinis. Jika kuis dibuka dari popup, tujuan Practice/Assessment diingat hanya selama navigasi itu; Continue pada hasil menuju briefing tujuan tersebut tanpa mengulang popup yang sama. Nilai di bawah 80 tetap boleh melanjutkan dengan status belum lulus dan opsi ulang.

## Main Menu dan Learning

Main Menu mengikuti grid dua kali dua pada referensi, judul Surgery Simulation dan tombol Settings/Exit di bagian bawah. Ikon tiap mode dapat dibedakan dan semuanya dapat diganti sebagai sprite. Label bahasa memakai mekanisme pilihan bahasa yang sama pada seluruh panel.

Learning berbentuk buku/resep dengan satu halaman aktif: judul, nomor halaman, fase, satu gambar, penjelasan ringkas, serta Next/Back. Tidak ada dua halaman terbuka sekaligus. Halaman awal/akhir menonaktifkan navigasi yang tidak tersedia.

Konten disimpan pada aset data pembelajaran agar gambar dan tulisan dapat diedit tanpa mengubah script. Rencana materi sekitar 12–16 halaman:

- Tujuan kasus, anatomi yang relevan, alat dan cara interaksi.
- Landmark dan jalur insisi, lalu pembukaan lebih dalam oleh asisten.
- Suction cairan, penanganan bekuan dan evaluasi keterlihatan.
- Empat kuadran, akses asisten, kontak/posisi kasa dan jumlah dalam profil latihan.
- Target Pringle yang sudah dipersiapkan, pemasangan dengan applier, penarikan applier dan observasi respons.
- Kompresi, recapture/pelepasan klem, pengembalian alat dan evaluasi ulang.
- Kesalahan, penghentian skenario dan cara membaca hasil.

Gambar tutorial memakai capture/ilustrasi dari anatomi dan alat simulasi yang ada, dengan penanda yang dapat diedit. Jumlah kasa dan waktu latihan ditandai sebagai aturan prototipe, bukan aturan klinis universal. Tutorial tetap menyebut pembukaan/akses organ sebagai bantuan asisten.

## Case Study

Aset ScriptableObject yang direncanakan:

- Bank soal: identitas/versi bank, daftar soal, jumlah soal dan ambang nilai; default 10 dan 80%.
- Soal: ID stabil, fase/topik, pertanyaan Indonesia/Inggris, gambar opsional, empat pilihan, jawaban benar, penjelasan dan sumber materi.
- Halaman pembelajaran: judul, gambar, teks, fase dan urutan untuk buku Learning.

Empat tombol jawaban merupakan objek prefab tetap; isinya berubah saat berganti soal. Jawaban dapat dipilih dan diperiksa kembali sebelum submit. Hasil memperlihatkan skor, jumlah benar, lulus/belum lulus, penjelasan, Ulangi dan Lanjut. Tidak ada penalti operasi yang berasal dari nilai kuis.

Jika kuis dibuka langsung dari Main Menu, Lanjut mengembalikan pengguna ke Main Menu untuk memilih mode. Jika kuis dibuka dari popup suatu mode, Lanjut menuju briefing mode tersebut. Setelah layar hasil kuis ditinggalkan, nilai dan jawaban sementara dibersihkan.

Materi soal mencakup anatomi/landmark, tujuan evakuasi, perbedaan cairan dan bekuan, prinsip packing, target dan respons Pringle, penilaian setelah pelepasan serta batas skenario. Soal menghindari klaim bahwa semua trauma hati harus dioperasi, semua pasien memakai jumlah kasa yang sama, atau timer prototipe merupakan batas aman iskemia.

## Practice dan Assessment

Practice memakai seluruh fase yang sudah ada dengan instruksi, ghost, panah dan bantuan yang dapat ditoggle. Assessment mengikuti permintaan terbaru: instruksi langkah demi langkah, ghost, panah, label pembukaan dan hint jawaban tidak tersedia. Pembatasan dilakukan pada controller juga, bukan hanya menyembunyikan tombol.

Asisten yang diperlukan untuk akses dan mekanik pasien tetap hadir pada kedua mode. Peringatan keselamatan, status alat yang diperlukan, pause dan penghentian sesi tetap berfungsi. Kesalahan Assessment dicatat untuk hasil, tanpa menampilkan petunjuk koreksi prosedur saat operasi berjalan.

Saat menu, kuis, buku dan briefing aktif, aksi klinis serta jam penilaian diblokir. Mengganti panel tidak boleh memulai operasi atau memungkinkan penempatan alat dinilai lebih awal. Hasil hanya menggunakan laporan percobaan yang sedang ditinjau.

## Patient Details

Identitas dibuat sekali untuk satu percobaan dan tidak berubah saat panel ditutup/dibuka:

- Nama fiktif dari kombinasi nama depan pria berbahasa Inggris dan nama keluarga.
- Umur acak 19–28 inklusif.
- Gender Male; mechanism of injury Blunt abdominal trauma.
- Clinical Summary hanya menampilkan Liver laceration — Suspected. Baris splenic injury pada mockup tidak digunakan.
- Latar kecelakaan dipilih dari lima parafrasa yang setara. Semuanya mempertahankan pengemudi, tabrakan kecepatan tinggi di persimpangan, benturan abdomen ke setir dan transportasi segera ke IGD.
- Tekanan darah, heart rate, SpO₂ dan estimasi kehilangan darah berasal dari preset skenario yang konsisten, dengan variasi terbatas. Nilai tidak diacak bebas sehingga kombinasi yang bertentangan dengan konteks kasus dapat dihindari.

Nilai ini menggambarkan presentasi awal fiktif, bukan monitor fisiologi dinamis. Estimasi darah awal tidak dihitung dengan mengonversi reservoir normalisasi game menjadi mL. Jika estimasi numerik digunakan, ia disimpan sebagai parameter skenario tersendiri dengan label/unit yang jelas; alternatif kategori mengikuti referensi.

Patient UI referensi sangat tinggi. Panel VR mempertahankan kelompok Identity, Initial Assessment, Accident Background dan Clinical Summary dengan tata letak kolom atau bagian yang dapat dinavigasi, sehingga teks tetap terbaca. Tombol Start Procedure dan Back jelas tersedia. Detail kasus disertakan pada laporan operasi untuk konteks, tetapi bukan nilai/jawaban Case Study.

Lima parafrasa sumber Inggris:

1. While driving through an intersection, the patient was involved in a high-speed collision. His abdomen struck the steering wheel, causing significant blunt abdominal trauma. He was promptly taken to the emergency department for urgent evaluation.
2. A high-speed crash occurred as the patient drove across an intersection. The impact forced his abdomen against the steering wheel and caused substantial blunt abdominal trauma. Emergency responders transported him immediately for hospital assessment.
3. The patient sustained a forceful abdominal impact against the steering wheel during a high-speed collision at an intersection. He was brought directly to the emergency department for urgent evaluation of blunt abdominal trauma.
4. During a high-speed collision while driving through an intersection, the patient's abdomen hit the steering wheel. Significant blunt abdominal trauma was suspected, and he was rapidly transported to the emergency department for evaluation.
5. The patient was driving through an intersection when a high-speed collision threw his abdomen against the steering wheel. He sustained significant blunt abdominal trauma and was taken immediately to the emergency department for urgent assessment.

## Result UI

Layout mengikuti referensi: navigasi tab di kiri, isi di kanan, skor/status di bagian atas, Retry dan Review di bawah. Tidak ada badge Passed/Failed untuk simulasi.

| Bagian | Isi |
| --- | --- |
| Badge | Skor tugas pada percobaan selesai dan status Completed. Percobaan Stopped tidak memperoleh skor gabungan final palsu; nilai fase yang selesai tetap tersedia. |
| Overview: Your Time | Waktu aktif prosedur dengan mm:ss; briefing, menu, pause/tracking loss dan waktu bantuan akses wajib dipisahkan. Feedback memakai ambang prototipe yang dapat diubah. |
| Overview: kartu kedua | Indeks Keselamatan 0–100, total penalti dan status cakupan penilaian. Tidak digabung/dikurangkan lagi dari skor tugas. |
| Highest Penalty Occurrence | Empat jenis kesalahan teratas berdasarkan total poin, kemudian keparahan, jumlah dan ID. Empat slot bar sudah ada dalam prefab; fill/nilai diperbarui dari data. |
| Penalty Analysis | Semua kategori kesalahan yang benar-benar terjadi, jumlah, poin, fase, waktu, alat/struktur terkait, tindakan pemicu dan status koreksi; rincian insiden memakai paging. |
| Recommendations | Prioritas latihan berdasarkan total dampak dan keparahan, disertai langkah yang perlu ditinjau. Tidak mengarang kesalahan jika tidak ada kejadian terdeteksi. |
| Additional Data | Waktu per fase, waktu bantuan/pause, penalti per fase, akurasi insisi, packing, data klem, bantuan, cakupan penilaian dan data cairan dengan unit simulasi yang benar. |

Data memakai `DclSessionReport`, tracker insiden dan agregat yang sudah ada. Jumlah bar maksimum empat; jika hanya dua kategori terjadi, hanya dua ditampilkan. Nol kejadian memakai empty state. Durasi oklusi tidak dipaksa menjadi perkalian poin tetap jika nilainya meningkat dalam satu episode.

Definisi waktu akan dibuat eksplisit dalam laporan: waktu aktif pemain per fase, bantuan akses wajib, pause dan durasi total. Penjumlahan fase aktif harus sama dengan Your Time. Nilai Pringle placement yang sudah ada tetap ditampilkan terpisah dari durasi seluruh fase Pringle.

Usulan feedback waktu awal: sampai 8 menit Within prototype target; 8–12 menit Workflow could be more efficient; di atas 12 menit Review the procedure sequence. Semuanya dapat diedit dan bukan standar kecepatan bedah klinis. Percobaan Stopped menampilkan Stopped before completion, sehingga waktu pendek akibat berhenti tidak dipuji sebagai hasil cepat. Keamanan/ketepatan tetap menjadi konteks feedback.

## Settings dan Exit

Settings hanya memuat Master, BGM dan SFX, dengan slider, persentase dan Back. Mixer memisahkan ketiga jalur; suara suction yang sudah ada diarahkan ke SFX. Kanal BGM dan slot AudioClip dapat diisi/diganti melalui Inspector; proyek saat ini belum menyediakan sistem BGM tersendiri. Nilai volume dapat disimpan lokal. Penyimpanan volume tidak mencakup data kuis.

Exit menutup aplikasi pada build. Pengujian di Unity Editor cukup menghentikan Play Mode. Tidak menutup Editor atau mengubah proyek pengguna.

## Urutan pengerjaan dan pemeriksaan

1. Buat sprite/ikon template, impor Sprite/9-slice dan siapkan font.
2. Susun prefab komponen dan semua panel di Editor/scene, termasuk state interaksi dan popup.
3. Hubungkan navigasi, buku Learning, soal ScriptableObject dan hasil kuis sementara.
4. Hubungkan pemilihan mode, patient briefing dan penguncian input/timer sebelum Start.
5. Migrasikan HUD klinis, warning dan Result UI ke prefab baru, termasuk empat tab hasil.
6. Hubungkan mixer dan Exit, lalu verifikasi desktop, kompilasi Android dan interaksi Quest yang tersedia.

Pemeriksaan utama: sprite dan konten benar-benar dapat diganti lewat Inspector; seluruh objek UI dasar ada sebelum Play; tidak ada builder layout saat runtime; font tidak kehilangan glyph; kedua mode dapat bypass kuis dengan popup; nilai/jawaban kuis tidak dipersistenkan; Assessment tidak dapat mengaktifkan hint; nama/umur/narasi pasien stabil selama satu percobaan; grafik dan rekomendasi sesuai laporan; sesi berhenti tidak mendapat status Completed atau pujian waktu; Review membuka Learning melalui Main Menu; slider bekerja dengan ray/poke/controller dan tidak mengaktifkan alat klinis di belakangnya.

## Penyesuaian medis

Cedera hati ringan pada pasien stabil sering sesuai jalur nonoperatif. Karena permainan sekarang menilai laparotomi, packing dan Pringle, konteks kasus menggunakan hemoperitoneum/perdarahan dengan alasan tindakan operatif, bukan sekadar luka hati kecil yang stabil. Evaluasi awal/resusitasi dan keputusan operasi oleh tim trauma dijelaskan sebagai konteks sebelum empat fase, bukan mekanik baru yang harus dimainkan. Penentuan operasi tidak didasarkan hanya pada satu angka vital acak. [WSES](https://link.springer.com/article/10.1186/s13017-020-00302-7)

Pringle pada kasus ini berkaitan dengan kontrol inflow hati. Halaman dan soal tetap membedakan kontrol inflow, observasi respons serta penanganan definitif yang berada di luar cakupan permainan. [WTA](https://www.westerntrauma.org/western-trauma-association-algorithms/operative-management-of-adult-blunt-hepatic-trauma/note-d/)

# Main Menu dari hasil dan penalti ringan

Revisi diuji dengan Unity 6000.4.6f1 pada salinan proyek terisolasi yang memakai aset MainScene asli.

## Tombol hasil dan teleportasi

Tombol **Review** pada prefab UI sekarang bernama **Menu Utama / Main Menu** dan memakai perintah MainMenu. Perintah Review lama tetap dipetakan ke Main Menu agar referensi serialized lama juga bekerja. Tombol membuka menu, tanpa membuka Learning.

FinishProcedure hanya mengakhiri waktu prosedur dan masuk Debrief. Pemain tetap di lokasi operasi saat Results muncul. Teleportasi ke spawn menu dipanggil oleh navigasi Main Menu atau konfirmasi keluar dari sesi aktif. Show/refresh layar dan persiapan UI untuk Retry tidak memicu teleportasi. Spawn awal tetap memakai DclPlayerMovement.

## Bobot penalti

Rubric **prototype-penalties-2** disimpan pada Default Penalties dan nilai default C#. Snapshot konfigurasi/version tetap disertakan dalam laporan percobaan.

| Penalti | Pengurangan per kejadian |
| --- | ---: |
| P11: kasa tidak efektif | 1 |
| P12: kasa tambahan pada kontak kuadran yang sudah penuh | 1 |
| P14: percobaan pemasangan clamp ditolak | 1 |
| P15: suction terhalang melewati grace period | 1 |
| P16: bekuan dilepas di luar wadah | 1 |
| P08: deklarasi selesai sebelum kontrol tercapai | 2 |
| P13: kuadran belum efektif saat deklarasi | 2 per kuadran |
| P17: stroke insisi baru di luar jalur | 2 |
| P18: deklarasi akhir dengan clamp masih tertutup | 2 |
| P19: inventori belum direkonsiliasi | 2 per audit yang belum terselesaikan |

Deteksi kejadian, deduplikasi, persyaratan fase dan rumus skor tugas tetap memakai mekanik yang ada. Total penalti memengaruhi safety index terpisah. Contoh berbobot dalam tes kini menghasilkan 32 poin penalti dan safety index 68, termasuk satu cedera organ serta beberapa kesalahan ringan.

## Bukti

- [120 pengecekan teleportasi](spawn-checks.txt): locomotor Meta asli, posisi/yaw kepala, height offset, dua mode, FinishProcedure, Results tanpa teleport, tombol Main Menu, reset UI, konfirmasi keluar, pengulangan, crouch dan marker kosong. Fixture memisahkan kedatangan ke lokasi operasi dari inisialisasi darah/anatomi; controller FinishProcedure dan aksi menu dipanggil langsung.
- [50 pengecekan penalti](penalty-checks.txt): resource rubric termuat sesuai default, total berbobot, satu kejadian tidak berulang per callback, agregasi, severity, durasi dan feedback dua bahasa.
- [2.784 pengecekan UI](ui-flow-checks.txt): inisialisasi skenario asli, tombol hasil yang benar-benar ditekan melalui Button, Main Menu tanpa Learning, caption ID/EN, hasil completed/stopped, seluruh tab, input ray dan batas teks.
- Render aktual: [hasil berbahasa Indonesia](results-id.png) dan [hasil berbahasa Inggris](results-en.png).

Capture uji menggunakan Mobile URP dan posisi/rotasi panel yang aktif, karena layar/modal dapat memiliki pose scene tersendiri. Canvas dan mesh teks diperbarui sebelum render. Pengaturan pose UI pada MainScene dipertahankan.

Log mentah: `Library/DclToolValidation/unity-result-menu-*.log`. Hash sumber/aset tersedia pada [source-sha256.json](source-sha256.json). Pemeriksaan ini berjalan di Editor; kenyamanan dan tampilan stereo headset belum diuji. Exception indexing UnityEditor.Search.SearchDatabase pada startup berasal dari Editor.

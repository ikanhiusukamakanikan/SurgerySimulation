# Revisi darah fase 1 dan penempatan kasa

24 November 2026, Unity 6000.4.6f1.

Warna organ, decal dan liquid aktif melalui `DclScenarioController.StartProcedure()` saat fase 1 dimulai. Bloodiness berkurang dari 50% ke 20% berdasarkan volume yang benar-benar disedot sampai target drainase. Briefing tetap memakai tampilan awal pasien.

Penempatan kasa fase 3 memakai overlap luas permukaan ghost dengan footprint collider kasa. Default minimal 45%, dengan pemeriksaan kontak pada ketebalan target dan allowance 6 mm. Posisi pusat dan sudut bukan lagi syarat presisi. Kasa yang melayang atau memiliki cakupan terlalu kecil ditolak. Setiap kasa hanya mengisi satu target dan target yang sudah terisi tidak dapat dihitung lagi.

Setelah kontak stabil, kasa mempertahankan pose pelepasannya dan terkunci pada organ pendukung. Grabbable, controller grab dan hand grab dinonaktifkan; badan fisik dibuat kinematik. Kasa mengikuti pergerakan organ/asisten dan tetap terkunci setelah pause/resume. Reset percobaan mengembalikan pose awal, fisika dan kemampuan grab.

[Pemeriksaan Play Mode](checks.txt) lulus 28 kasus pada FBX pasien dan komponen Meta XR asli: aktivasi darah fase 1, overlap 46% pada yaw 70 derajat, penolakan 35%, penolakan duplikat, percobaan grab/pergeseran pad efektif, seluruh kuadran, kompresi tambahan, perpindahan organ, pause dan reset. [Pemeriksaan geometri](geometry-checks.txt) lulus 26 kasus, termasuk batas tepat 45%, rotasi dan kemiringan tanpa pose presisi, serta penolakan pad melayang.

Fixture [Editor](PackingRevisionEntry.cs) dan [Play Mode](PackingRevisionPlayChecks.cs) berjalan terpisah dalam `Library/DclToolValidation/Project`. Log mentah: `Library/DclToolValidation/unity-packing-revision.log`. Pemeriksaan menggunakan komponen Meta XR asli pada Editor desktop; headset dan performa perangkat belum diuji. Lihat juga [validasi cairan](../ParticleBlood/README.md) dan [preview warna](../BloodDecals/README.md).

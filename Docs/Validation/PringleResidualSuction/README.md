# Suction sisa darah pada akhir fase 4

27 November 2026, Unity 6000.4.6f1.

Kasa kompresi yang efektif menghentikan inflow liquid dan membersihkan partikel visual perdarahan baru. Setelah klem dilepas, dikembalikan, dan kontrol diobservasi, fase Pringle memasuki `ResidualEvacuation`. Pemain mendapat instruksi dan progres suction menuju 50% dari volume yang tersisa saat tahap ini dimulai. Sedotan fase sebelumnya tidak dihitung.

Saat target tercapai, seluruh partikel liquid yang tersisa beserta mesh permukaannya langsung dibersihkan sebelum debrief dan status selesai. Pembersihan mempertahankan ledger darah; laporan JSON memisahkan `residualBloodAtStart`, `residualBloodRemoved`, dan `autoClearedBlood`. Tampilan jumlah cairan dihisap mengecualikan pembersihan otomatis. Petunjuk dan kuis tersedia dalam bahasa Indonesia dan Inggris.

Regresi `Surgery.Editor.DclSetup.RunFourPhaseChecks` pada MainScene dengan rendering aktif lulus **115 assertion**. Cakupan mencakup empat fase, tidak selesai pada 49%, penyelesaian melalui suction yang dipegang setelah melewati 50%, penghentian inflow, mesh/partikel kosong, tidak muncul kembali setelah selesai, konservasi darah, pause, reset, dan ekspor laporan.

Contoh hasil: volume awal tahap akhir 2.868232 unit simulasi, disedot pemain 1.434874, dibersihkan otomatis 1.433357, volume akhir 0. Regresi memakai komponen Meta XR dalam Editor desktop; headset belum diuji.

Hasil: [checks.txt](checks.txt). Log lengkap: `Logs/PringleResidualGraphicsChecks.log`. Screenshot sebelum target dan setelah selesai: `Library/dcl-final-suction.png` dan `Library/dcl-four-phase-finished.png`.

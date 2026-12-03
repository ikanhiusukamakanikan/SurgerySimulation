using System.Collections.Generic;

namespace Surgery
{
    public static class DclText
    {
        static readonly Dictionary<string,(string id,string en)> words=new Dictionary<string,(string,string)>
        {
            {"stopped_title",("Simulasi dihentikan","Simulation stopped")},
            {"unfinished",("Belum selesai","Incomplete")},
            {"assessment_active",("Mode Ujian berlangsung · tanpa petunjuk prosedur","Assessment in progress · no procedural hints")},
            {"stop_user_exit",("Percobaan diakhiri oleh pemain.","Attempt ended by the player.")},
            {"stopped_warning",("PERINGATAN: kondisi ini memerlukan penanganan di luar skenario. Tahap dan interaksi klinis dibekukan. Tinjau hasil atau ulangi sesi setelah melepas alat.","WARNING: this condition needs treatment outside this case. Phase progression and clinical interactions are frozen. Review results or release the instruments and restart.")},
            {"stopped_status",("Sesi belum selesai • pelepasan alat tetap tersedia","Session incomplete • instruments can still be released")},
            {"stop_unsupported_injury",("Cedera baru tidak memiliki penanganan dalam empat fase ini.","This additional injury has no treatment in these four phases.")},
            {"stop_wrong_clamp",("Struktur di luar sasaran terjepit dan memerlukan evaluasi di luar skenario.","A non-target structure is clamped and needs assessment outside the case.")},
            {"wrong_clamp",("Struktur di luar sasaran terjepit","Non-target structure clamped")},
            {"occlusion_warning",("Peringatan waktu oklusi skenario; periksa urutan pelepasan. Ini bukan batas aman klinis.","Scenario occlusion-time warning; review the release sequence. This is not a clinical safe limit.")},
            {"safety_event",("Kejadian keselamatan tercatat untuk tinjauan hasil.","A safety event has been recorded for debrief.")},
            {"penalty_review",("Diagram penalti","Penalty chart")},{"task_review",("Kembali ke skor tugas","Back to task scores")},
            {"confirm_stage",("Periksa/Selesaikan tahap","Check/Complete stage")},
            {"title",("LATIHAN DCL • AKSES DAN EVAKUASI","DCL PRACTICE • ACCESS AND EVACUATION")},
            {"briefing",("Persiapan","Briefing")},{"incision",("1  Insisi garis tengah","1  Midline incision")},
            {"opening",("Bantuan pembukaan abdomen","Assisted abdominal opening")},{"evacuation",("2  Evakuasi hemoperitoneum","2  Hemoperitoneum evacuation")},
            {"debrief",("Hasil dua tahap","Two-phase results")},
            {"brief",("Buat insisi garis tengah. Asisten membantu pembukaan dan retraksi. Hisap darah cair, lalu pindahkan bekuan ke mangkuk logam.\n\nLatihan memakai darah awal yang tetap; pengendalian perdarahan adalah tahap berikutnya.","Make the midline incision. An assistant helps open and retract the wall. Aspirate liquid blood and place large clots in the metal bowl.\n\nThis exercise uses a fixed initial blood pool; hemorrhage control is the next task.")},
            {"cut",("Ambil skalpel dan buat jalur insisi yang tersambung. Beberapa gerakan potong diperbolehkan.","Pick up the scalpel and make a connected incision. Several cutting strokes are allowed.")},
            {"clear_blade",("Pindahkan skalpel keluar dari area luka agar asisten dapat bekerja.","Move the scalpel clear of the wound so the assistant can work.")},
            {"deep",("Pembukaan lapisan lebih dalam dibantu asisten. Ini adalah penyederhanaan pembelajaran.","An assistant opens the deeper abdominal wall. This is an educational abstraction.")},
            {"retract",("Retraktor menahan tepi luka agar lapangan operasi terlihat.","The retractors hold the wound edges apart to expose the operative field.")},
            {"clean",("Pegang alat pengisap dan sentuhkan ujung berlubang ke darah. Pindahkan bekuan besar ke mangkuk logam.","Hold suction with its ports in the blood. Move the large clots into the metal bowl.")},
            {"done",("Lapangan siap untuk tahap berikutnya. Pengendalian perdarahan belum dinilai dalam latihan ini.","The field is ready for the next task. Hemorrhage control has not been assessed in this exercise.")},
            {"coverage",("Cakupan","Coverage")},{"deviation",("Simpangan rata-rata","Mean deviation")},{"gap",("Celah terpanjang","Longest gap")},
            {"drained",("Darah dievakuasi / target","Blood drained / target")},
            {"liquid",("Darah tersisa","Liquid remaining")},{"clots",("Bekuan dibuang","Clots disposed")},{"visibility",("Keterlihatan minimum","Minimum visibility")},
            {"time",("Waktu evakuasi","Evacuation time")},{"score1",("Skor insisi","Incision score")},{"score2",("Skor evakuasi","Evacuation score")},{"total",("Skor gabungan","Combined score")},
            {"practice",("Mode Latihan","Practice Mode")},{"assessment",("Mode Ujian","Assessment Mode")},{"assisted",("Dengan bantuan","Assisted")},{"independent",("Tanpa petunjuk tambahan","No requested hints")},
            {"prototype",("Ukuran latihan prototipe • dapat disesuaikan","Adjustable prototype training measures")},
            {"map",("Jalur target putih • simpangan merah","White target path • red deviation")},
            {"start",("Mulai","Start")},{"mode",("Mode","Mode")},{"guidance",("Petunjuk","Guidance")},{"language",("Bahasa","Language")},
            {"labels",("Label pembukaan","Opening labels")},{"demo",("Demonstrasi","Demonstration")},{"pause",("Jeda","Pause")},{"resume",("Lanjut","Resume")},
            {"hint",("Minta petunjuk","Request hint")},{"restart",("Ulangi sesi","Restart attempt")},{"recover",("Kembalikan alat","Recover tools")},
            {"on",("Aktif","On")},{"off",("Nonaktif","Off")},
            {"idle",("Alat pengisap siap","Suction ready")},{"air",("Alat pengisap: tidak ada cairan","Suction: no liquid")},{"fluid",("Alat pengisap: menghisap darah","Suction: aspirating blood")},{"blocked",("Alat pengisap terhalang jaringan; pindahkan ujungnya","Tissue obstructs suction; reposition the tip")},
            {"release",("Lepaskan alat sebelum mengulang sesi.","Release the instruments before restarting.")},
            {"hint1",("Periksa sasaran yang belum selesai pada tahap ini.","Review the unfinished objective for this phase.")},
            {"hint2cut",("Periksa bagian jalur insisi yang masih terputus.","Check for gaps along the intended incision.")},
            {"hint2clean",("Periksa kantong darah tersisa dan mangkuk bekuan.","Check remaining blood pockets and the clot bowl.")},
            {"paused",("Sesi dijeda • alat klinis dinonaktifkan","Paused • clinical interactions suspended")},
            {"tracking",("Sesi dijeda saat pelacakan atau fokus aplikasi terputus.","Session paused while tracking or application focus is unavailable.")},
            {"scalpel",("Ambil skalpel","Pick up scalpel")},{"suction",("Ambil alat pengisap","Pick up suction")},{"tray",("Mangkuk bekuan","Clot disposal bowl")},
            {"layers",("Kulit → lapisan subkutan → linea alba → peritoneum","Skin → subcutaneous layer → linea alba → peritoneum")},
            {"error",("Persiapan gagal. Periksa Console dan kalibrasi abdomen.","Setup failed. Check the Console and abdominal calibration.")},
            {"title4",("LATIHAN DCL • KONTROL PERDARAHAN","DCL PRACTICE • HEMORRHAGE CONTROL")},
            {"brief4",("Lakukan insisi, evakuasi, tamponade kasa empat kuadran, lalu kontrol sementara luka hati dengan Pringle dan kasa kompresi. Asisten membantu akses organ. Semua skor adalah ukuran prototipe.","Perform incision, evacuation, four-quadrant packing, then temporary liver control with Pringle and compression packing. An assistant prepares organ access. Scores are prototype measures.")},
            {"packing",("3  Tamponade kasa empat kuadran","3  Four-quadrant packing")},{"pringle",("4  Manuver Pringle","4  Pringle maneuver")},{"debrief4",("Hasil empat tahap","Four-phase results")},
            {"pack_objective",("Ambil kasa bersih dari tumpukan kasa. Dekati area akses agar asisten membantu. Lepaskan kasa saat cukup menutupi zona tamponade kasa; kasa efektif akan terkunci.","Take a clean bandage from the supply stack. Approach the access region for assistant exposure. Release it with enough coverage of the packing zone; effective pads lock in place.")},
            {"pack_ready",("Kasa siap; posisi dan cakupan menentukan efektivitas.","Pads ready; position and coverage determine effectiveness.")},
            {"pack_path",("Masukkan kasa melalui luka terbuka; hindari menembus dinding tubuh.","Bring the pad through the open wound; avoid passing through the body wall.")},
            {"pack_blocked",("Jalur kasa terhalang organ; gunakan ruang yang dibuka asisten.","An organ blocks the pad path; use the assistant's prepared access.")},
            {"pack_position",("Kasa belum efektif. Tambah tumpang tindih dan pastikan kasa menyentuh zona target.","The pad is not effective yet. Increase its overlap and make contact with the target zone.")},
            {"pack_effective",("Tamponade kasa efektif. Kasa terkunci pada tempatnya.","Packing is effective. The pad is locked in place.")},
            {"assistant_access",("Asisten membantu paparan organ. Tunggu ruang akses siap.","The assistant is exposing the organs. Wait for prepared access.")},
            {"clear_applier",("Jauhkan aplikator klem dari organ atau letakkan kembali di baki. Asisten menunggu sampai jalur gerakan bebas.","Move the applier away from the organs or return it to the tray. The assistant will wait until the movement path is clear.")},
            {"organ_restore",("Asisten mengembalikan organ ke posisi semula. Jauhkan aplikator klem dari jalur gerakan.","The assistant is returning the organ to its original position. Keep the applier clear of its movement path.")},
            {"pringle_apply",("Sentuhkan aplikator klem ke klem agar menempel, lalu sentuhkan bagian klem ke penanda transparan pada pedikel. Sentuhan ringan pada tepi penanda transparan langsung memasang klem.","Touch the applier to the clamp, then touch any part of the clamp to the pedicle ghost. Even a light edge contact automatically seats the clamp.")},
            {"pringle_observe",("Amati aliran darah baru yang berkurang setelah oklusi. Darah lama tetap berada di lapangan.","Observe reduced new bleeding after occlusion. Existing blood remains in the field.")},
            {"pringle_compress",("Tempatkan kasa kompresi di zona perihepatik yang disiapkan. Kasa mendukung kompresi dari luar cedera.","Place the compression pad in the prepared perihepatic region to support external compression of the injury.")},
            {"pringle_remove",("Sentuhkan aplikator klem ke klem untuk menangkapnya kembali, lalu sentuhkan klem ke penanda transparan di tempat semula agar otomatis diletakkan. Pertahankan kasa kompresi.","Touch the applier to the clamp to recapture it, then touch the return ghost to place it automatically at its original location. Keep compression packing in place.")},
            {"pringle_recheck",("Amati kembali perdarahan setelah klem dilepas dan dikembalikan. Tamponade kasa perlu mempertahankan kontrol sementara pada kasus ini.","Reassess bleeding after clamp release and return. Packing must maintain temporary control in this case.")},
            {"pringle_suction",("Perdarahan sudah berhenti. Sedot 50% darah yang tersisa dengan alat pengisap. Sisa cairan akan dibersihkan otomatis, lalu prosedur selesai.","Bleeding has stopped. Suction 50% of the remaining blood. The residual liquid will clear automatically, then the procedure is complete.")},
            {"residual_suction",("Ambil alat pengisap dan sedot darah yang tersisa hingga 50%.","Pick up the suction and remove 50% of the remaining blood.")},
            {"residual_drained",("Darah sisa tersedot","Residual blood suctioned")},
            {"clamp_load",("Sentuhkan aplikator klem ke klem. Bagian dan arah mana pun bisa; klem akan otomatis menempel tanpa tombol pemicu.","Touch the applier to the clamp from any part or direction. The clamp attaches automatically without a trigger press.")},
            {"clamp_loaded",("Klem terkunci pada aplikator klem. Sentuhkan ke penanda transparan untuk memasangnya; melepas tombol pemicu atau pegangan tidak akan menjatuhkan klem.","Clamp locked to the applier. Touch the ghost to place it; releasing the trigger or hand grip will not drop it.")},
            {"clamp_coupling",("Sentuhkan bagian mana pun dari aplikator klem ke klem agar menempel.","Touch any part of the applier to the clamp to attach it.")},
            {"clamp_position",("Klem tetap terkunci. Cocokkan posisi dan arah dengan penanda transparan untuk melepasnya.","Clamp stays locked. Match the ghost position and orientation to release it.")},
            {"clamp_returned",("Klem sudah kembali ke tempat semula.","Clamp returned to its original location.")},
            {"clamp_closed",("Klem tertutup; tarik aplikator klem untuk mengevaluasi respons.","Clamp closed; withdraw the applier to assess the response.")},
            {"clamp_early",("Klem dibuka sebelum pengamatan/kompresi selesai; nilai kembali kontrol perdarahan.","Clamp opened before observation/compression was complete; reassess bleeding control.")},
            {"bleed_reduced",("Aliran baru berkurang drastis pada kasus luka hati ini.","New bleeding is markedly reduced in this liver-injury case.")},
            {"bleed_rebound",("Perdarahan meningkat kembali; periksa kompresi dan kontrol sementara.","Bleeding has increased again; review compression and temporary control.")},
            {"recheck_flow",("Menilai kontrol sementara setelah pelepasan.","Reassessing temporary control after release.")},
            {"restore_packing",("Periksa kembali tamponade kasa awal: seluruh kuadran wajib tetap efektif sebelum mengakhiri segmen.","Reassess initial packing: all required quadrants must remain effective before ending the segment.")},
            {"temporary_control",("Segmen kontrol sementara selesai. Penanganan definitif dan penutupan abdomen belum disimulasikan.","Temporary-control segment complete. Definitive treatment and abdominal closure are outside this simulation.")},
            {"ruq",("Kanan atas","Right upper")},{"luq",("Kiri atas","Left upper")},{"rlq",("Kanan bawah","Right lower")},{"llq",("Kiri bawah","Left lower")},
            {"score3",("Skor tamponade kasa","Packing score")},{"score4",("Skor Pringle","Pringle score")},{"task_time",("Waktu aktif","Active time")},{"occlusion",("Durasi oklusi simulasi","Simulated occlusion")},
            {"control_state",("Kontrol","Control")},{"inflow_restricted",("Aliran masuk tertekan","Inflow restricted")},{"packing_control",("Tamponade kasa sementara","Temporary packing")},{"inflow_active",("Aliran masuk aktif","Inflow active")},
            {"hint2pack",("Periksa kuadran yang belum memiliki cakupan dan jumlah kasa efektif.","Review quadrants missing effective pad coverage and count.")},
            {"hint2pringle",("Ikuti urutan: klem, jauhkan aplikator klem agar organ kembali, amati respons, kasa kompresi, pelepasan, lalu langsung sedot 50% sisa darah.","Follow the sequence: clamp, clear the applier for organ return, observe, compression packing, release, then suction 50% of the remaining blood.")}
        };
        public static string Get(string key,DclLanguage language)
        {return words.TryGetValue(key,out var value)?language==DclLanguage.Indonesian?value.id:value.en:key;}
        static readonly Dictionary<string,string> entityNames=new Dictionary<string,string>(System.StringComparer.OrdinalIgnoreCase)
        {
            {"abdominal skin","kulit abdomen"},{"tissue contact","kontak jaringan"},
            {"hepatoduodenal pedicle","pedikel hepatoduodenal"},{"liver injury","cedera hati"},
            {"hemorrhage control","kontrol perdarahan"},{"inventory","inventaris"},
            {"scalpel","skalpel"},{"suction","alat pengisap"},{"pad","kasa"},
            {"applier","aplikator klem"},{"Bulldog applier","aplikator klem bulldog"},
            {"bulldog","klem bulldog"},{"hand","tangan"},{"confirmation","konfirmasi"},
            {"Liver","hati"},{"Spleen","limpa"},{"Stomach","lambung"},
            {"portal vein","vena porta"},{"hepatic portal vein","vena porta hepatika"},
            {"inferior vena cava","vena kava inferior"},{"abdominal aorta","aorta abdomen"},
            {"proper hepatic artery","arteri hepatika propria"},{"hepatic artery proper","arteri hepatika propria"},
            {"common hepatic artery","arteri hepatika komunis"},{"superior mesenteric artery","arteri mesenterika superior"},
            {"superior mesenteric vein","vena mesenterika superior"},{"common hepatic duct","duktus hepatikus komunis"},
            {"common bile duct","duktus koledokus"}
        };
        // Translate display values only; recorded tool/target identifiers stay stable.
        public static string Entity(string name,DclLanguage language)
        {
            if(string.IsNullOrEmpty(name)||language!=DclLanguage.Indonesian)return name;
            if(entityNames.TryGetValue(name,out var label))return label;
            if(name.StartsWith("Large clot ",System.StringComparison.OrdinalIgnoreCase))return "Bekuan besar "+name.Substring(11);
            if(name.StartsWith("Bandage ",System.StringComparison.OrdinalIgnoreCase))return "Kasa "+name.Substring(8);
            return name;
        }
        public static IEnumerable<string> Keys=>words.Keys;
    }
}

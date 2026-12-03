namespace Surgery
{
    public static class DclPenaltyText
    {
        static readonly string[] id={"Cedera pembuluh besar","Perforasi usus","Robekan organ padat","Cedera pembuluh lain","Struktur salah terjepit","Tamponade kasa dalam robekan/zona terlarang","Pringle dilepas tanpa kontrol pengganti","Deklarasi kontrol yang belum tercapai","Tamponade kasa efektif hilang","Oklusi melebihi waktu skenario","Posisi kasa tidak efektif","Kasa tambahan melebihi rentang","Kuadran belum efektif saat deklarasi","Percobaan klem ditolak","Alat pengisap terhalang terlalu lama","Bekuan dilepas di luar mangkuk","Insisi di luar koridor","Klem masih menjepit saat deklarasi","Inventaris belum sesuai","Cedera saluran empedu","Packing sebelum evakuasi selesai","Klem sebelum packing selesai","Klem sebelum evakuasi selesai"};
        static readonly string[] en={"Major vessel injury","Bowel perforation","Solid-organ tear","Other vessel injury","Wrong structure clamped","Packing in laceration/exclusion zone","Pringle release without replacement control","Premature control declaration","Effective packing lost","Scenario occlusion time exceeded","Ineffective pad placement","Extra pad beyond scenario range","Quadrant incomplete at declaration","Rejected clamp attempt","Sustained obstructed suction","Clot released outside bowl","Incision outside corridor","Clamp closed at completion declaration","Inventory discrepancy","Bile duct injury","Packing before evacuation","Clamp before packing","Clamp before evacuation"};
        static readonly string[] adviceId={
            "Cedera baru ini memerlukan penanganan di luar skenario; tinjau ulang jalur alat bersama pembimbing.",
            "Defek usus memerlukan penilaian dan penanganan khusus di luar empat fase ini.",
            "Tinjau posisi ujung tajam dan hindari membuat luka baru saat mengakses organ.",
            "Tinjau jalur alat dan identitas pembuluh sebelum mengulangi latihan.",
            "Pastikan identitas target dan cakupan rahang sebelum aktuasi klem.",
            "Gunakan zona kompresi yang disiapkan; tamponade kasa ke dalam robekan bukan sasaran latihan.",
            "Nilai respons dan kontrol pengganti sebelum pelepasan pada kasus ini.",
            "Periksa sumber aktif dan efektivitas kontrol sebelum menyatakan tahap selesai.",
            "Pertahankan kontrol pengganti selama penyesuaian tamponade kasa.",
            "Amati penghitung waktu oklusi latihan dan ikuti urutan pelepasan. Ambang ini bukan batas aman klinis.",
            "Periksa kontak, posisi dan orientasi kasa setelah akses asisten siap.",
            "Sesuaikan kasa dengan rentang skenario; jumlah prototipe bukan kuota klinis universal.",
            "Periksa cakupan tiap kuadran sebelum deklarasi selesai.",
            "Periksa pose rahang, cakupan pedikel dan jalur akses sebelum menutup klem.",
            "Pindahkan ujung alat pengisap dari jaringan yang menghalanginya.",
            "Pindahkan bekuan ke mangkuk logam dan lepaskan di dalamnya.",
            "Gunakan koridor insisi yang ditetapkan untuk pasien dalam skenario ini.",
            "Pada skenario ini, pertahankan kontrol sementara, lepaskan klem dan evaluasi ulang.",
            "Cocokkan setiap kasa/klem dengan lokasi yang tercatat. Tamponade kasa terencana tetap diperhitungkan.",
            "Cedera saluran empedu memerlukan penanganan di luar skenario; tinjau identifikasi struktur.",
            "Selesaikan evakuasi darah dan bekuan sebelum memulai packing pada skenario ini.",
            "Selesaikan packing setiap kuadran sebelum prosedur klem pada skenario ini.",
            "Selesaikan evakuasi dan packing sebelum prosedur klem pada skenario ini."
        };
        static readonly string[] adviceEn={
            "This additional injury needs treatment outside the case; review the instrument path with an instructor.",
            "A bowel defect needs assessment and treatment outside these four phases.",
            "Review the sharp tip position and avoid creating additional organ wounds.",
            "Review the instrument path and vessel identity before repeating the exercise.",
            "Confirm target identity and jaw coverage before actuating the clamp.",
            "Use the prepared external compression region; packing into a laceration is not the exercise target.",
            "Assess response and replacement control before release in this case.",
            "Review active sources and effective control before declaring completion.",
            "Maintain replacement control while adjusting packing.",
            "Monitor the exercise timer and release sequence. This is not a clinical safe ischemia limit.",
            "Review pad contact, position and orientation after assistant access is ready.",
            "Use the scenario range; the prototype count is not a universal clinical quota.",
            "Review each quadrant's effective coverage before declaring completion.",
            "Review jaw pose, pedicle span and access before closing the clamp.",
            "Reposition suction away from obstructing tissue.",
            "Bring the clot to the metal bowl and release it inside.",
            "Follow the incision corridor approved for this patient scenario.",
            "In this case maintain temporary control, release the clamp and reassess.",
            "Reconcile every pad/clamp with its recorded location, including planned packing.",
            "Bile duct injury needs treatment outside this case; review structure identification.",
            "Complete blood and clot evacuation before packing in this exercise.",
            "Complete quadrant packing before clamping in this exercise.",
            "Complete evacuation and packing before clamping in this exercise."
        };
        static int Index(string rule)=>rule!=null&&rule.Length>1&&int.TryParse(rule.Substring(1),out var n)?n-1:-1;
        public static string Name(string rule,DclLanguage language)
        {int n=Index(rule);return n<0||n>=id.Length?rule:language==DclLanguage.Indonesian?id[n]:en[n];}
        public static string Advice(string rule,DclLanguage language)
        {int n=Index(rule);return n<0||n>=adviceId.Length?"":language==DclLanguage.Indonesian?adviceId[n]:adviceEn[n];}
        public static string Severity(int severity,DclLanguage language)=>language==DclLanguage.Indonesian?(severity>=4?"Risiko tinggi":severity==3?"Serius":severity==2?"Sedang":"Ringan"):(severity>=4?"High risk":severity==3?"Serious":severity==2?"Moderate":"Minor");
    }
}

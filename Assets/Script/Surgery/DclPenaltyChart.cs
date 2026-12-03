using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Surgery
{
    // Binds four saved bar slots. No UI hierarchy or artwork is created at runtime.
    public static class DclPenaltyChart
    {
        public static void Refresh(DclScenarioController owner,GameObject[] rows,Image[] fills,TMP_Text[] labels,TMP_Text[] values)
        {
            var data=owner.Penalties.Tracker.Aggregates;
            for(int n=0;n<rows.Length;n++)
            {
                bool active=n<data.Count;rows[n].SetActive(active);if(!active)continue;var r=data[n];
                labels[n].text=DclPenaltyText.Name(r.rule,owner.language);
                values[n].text=r.count+(owner.language==DclLanguage.Indonesian?" kejadian · ":r.count==1?" event · ":" events · ")+r.points+"p";
                if(r.rule=="P10")values[n].text=r.count+"× · "+r.duration.ToString("0")+"s · "+r.points+"p";
                fills[n].fillAmount=data[0].points>0?r.points/(float)data[0].points:0;
                fills[n].color=r.severity>=4?new Color(0.9f,0.21f,0.18f):r.severity==3?new Color(0.77f,0.4f,0.19f):new Color(0.37f,0.57f,0.68f);
            }
        }
        public static string Phase(string phase,DclLanguage l)
        {return System.Enum.TryParse(phase,out DclPhase p)?DclText.Get(p==DclPhase.Incision?"incision":p==DclPhase.Evacuation?"evacuation":p==DclPhase.Packing?"packing":p==DclPhase.Pringle?"pringle":"opening",l):phase;}
        public static string Recommendations(DclScenarioController owner)
        {
            bool id=owner.language==DclLanguage.Indonesian;var data=owner.Penalties.Tracker.Aggregates;var s=new StringBuilder();
            if(data.Count==0)return id?"Tidak ada kesalahan terdeteksi dalam kategori yang dinilai. Tinjau waktu per fase untuk berlatih alur kerja.":"No errors detected within the assessed categories. Review phase timings to practice your workflow.";
            for(int i=0;i<Mathf.Min(3,data.Count);i++){var r=data[i];s.AppendLine((i+1)+". "+DclPenaltyText.Name(r.rule,owner.language));s.AppendLine(r.points+"p · "+r.count+(id?" kejadian":" events"));s.AppendLine(DclPenaltyText.Advice(r.rule,owner.language));s.AppendLine();}
            s.Append(id?"Utamakan ketepatan dan keselamatan sebelum meningkatkan kecepatan.":"Prioritize accuracy and safety before increasing speed.");return s.ToString();
        }
        public static string Trigger(string rule,DclLanguage l)
        {
            string[] ind={"Potongan baru mengenai pembuluh besar.","Potongan menembus kedalaman dinding usus yang dikonfigurasi.","Potongan baru merobek organ padat.","Potongan baru mengenai pembuluh lain.","Rahang klem ditutup pada struktur di luar sasaran.","Kasa dilepas di dalam zona robekan/terlarang.","Klem dilepas dan aliran kembali tanpa kontrol pengganti.","Pemain menyatakan selesai saat kontrol belum tercapai.","Tamponade kasa efektif diambil tanpa pengganti setelah toleransi reposisi.","Durasi oklusi melewati ambang skenario latihan.","Kasa dilepas pada kontak/pose yang belum efektif.","Kasa tambahan dilepas pada kontak kuadran yang sudah terisi.","Pemain menyatakan tamponade kasa selesai dengan kuadran belum efektif.","Penutupan klem dicoba pada pose atau akses yang ditolak.","Alat pengisap dipertahankan pada kondisi terhalang jaringan.","Bekuan dilepas di luar baki pembuangan.","Potongan kulit baru dibuat di luar koridor insisi.","Pemain menyatakan sesi selesai ketika klem masih menjepit.","Pemain menyatakan selesai ketika inventaris belum sesuai.","Potongan baru mengenai saluran empedu.","Kasa dilepas di tubuh sebelum evakuasi selesai.","Klem ditutup sebelum packing kuadran selesai.","Klem ditutup sebelum evakuasi darah dan bekuan selesai."};
            string[] eng={"A new committed cut struck a major vessel.","A committed cut crossed the configured bowel wall depth.","A new cut tore a solid organ.","A new cut struck another vessel.","The clamp jaws closed on a non-target structure.","A pad was released inside a laceration/exclusion zone.","The clamp was released with recurrent inflow and no replacement control.","Completion was declared before bleeding control was achieved.","Effective packing was removed without replacement beyond the reposition allowance.","Occlusion exceeded the exercise-time threshold.","A pad was released with ineffective contact or pose.","An extra pad was released on an already occupied quadrant contact.","Packing completion was declared with an ineffective quadrant.","Clamp closure was attempted with a rejected pose or access path.","Obstructed suction was maintained beyond the grace interval.","A clot was released outside the disposal tray.","A new skin cut was committed outside the incision corridor.","Completion was declared while the clamp remained closed.","Completion was declared with unresolved inventory.","A new cut struck a bile duct.","A pad was released in the patient before evacuation was complete.","The clamp was closed before quadrant packing was complete.","The clamp was closed before blood and clot evacuation was complete."};
            return int.TryParse(rule.Substring(1),out int n)&&n>0&&n<=ind.Length?(l==DclLanguage.Indonesian?ind:eng)[n-1]:"";
        }
    }
}

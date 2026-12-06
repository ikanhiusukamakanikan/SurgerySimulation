using System;
namespace Surgery
{
    [Serializable] public sealed class DclPatient
    {
        public int seed,age,systolic,diastolic,heartRate,spo2,backgroundIndex;
        // Additional authored monitor values; no physiological response or scoring is inferred.
        public int respiratoryRate=22,etco2=35;
        public float temperatureC=36.5f;
        public string name,gender="Male",mechanism="Blunt abdominal trauma",suspectedInjury="Superficial Liver Laceration",estimatedBloodLoss="High";
        public string measurementContext="Fictional initial presentation; scenario estimate, not a physiological monitor";
        static readonly string[] first={"James","Oliver","Henry","William","Thomas","Jack","George","Daniel","Samuel","Edward","Alexander","Benjamin"};
        static readonly string[] last={"Morgan","Walker","Bennett","Parker","Hughes","Turner","Collins","Reed","Carter","Hayes","Brooks","Foster"};
        // Coherent authored fictional presentations of the same operative case, not a severity diagnosis from numbers.
        static readonly int[,] presentations={{82,50,130,98},{86,54,124,97},{88,56,120,99},{84,52,128,98},{89,58,118,97}};
        public static DclPatient Generate(int seed)
        {
            var random=new Random(seed);int preset=random.Next(presentations.GetLength(0));
            return new DclPatient{seed=seed,name=first[random.Next(first.Length)]+" "+last[random.Next(last.Length)],age=random.Next(19,29),systolic=presentations[preset,0],diastolic=presentations[preset,1],heartRate=presentations[preset,2],spo2=presentations[preset,3],backgroundIndex=random.Next(5)};
        }
        static readonly string[] backgroundsEn={
            "While driving through an intersection, he was involved in a high-speed collision. His abdomen struck the steering wheel, causing significant blunt abdominal trauma. He was promptly taken to the emergency department for urgent evaluation.",
            "A high-speed crash occurred as he drove across an intersection. The impact forced his abdomen against the steering wheel. Emergency responders immediately transported him for assessment of significant blunt abdominal trauma.",
            "He sustained a forceful abdominal impact against the steering wheel during a high-speed collision at an intersection. He was brought directly to the emergency department for urgent evaluation of blunt abdominal trauma.",
            "During a high-speed collision while driving through an intersection, his abdomen hit the steering wheel. Significant blunt abdominal trauma was suspected, and he was rapidly transported to the emergency department.",
            "He was driving through an intersection when a high-speed collision threw his abdomen against the steering wheel. He sustained significant blunt abdominal trauma and was taken immediately to the emergency department for urgent assessment."};
        static readonly string[] backgroundsId={
            "Saat mengemudi melewati persimpangan, ia mengalami tabrakan berkecepatan tinggi. Abdomennya membentur setir dan mengalami trauma tumpul bermakna. Ia segera dibawa ke IGD untuk evaluasi darurat.",
            "Tabrakan berkecepatan tinggi terjadi ketika ia melintasi persimpangan. Benturan mendorong abdomennya ke setir. Petugas segera membawanya ke rumah sakit untuk menilai trauma tumpul abdomen.",
            "Abdomennya menghantam setir dengan kuat saat tabrakan berkecepatan tinggi di persimpangan. Ia langsung dibawa ke IGD untuk evaluasi darurat trauma tumpul abdomen.",
            "Ketika mengemudi melalui persimpangan, ia mengalami tabrakan berkecepatan tinggi dan abdomennya mengenai setir. Trauma tumpul abdomen bermakna dicurigai dan ia segera dibawa ke IGD.",
            "Ia sedang melintasi persimpangan ketika tabrakan berkecepatan tinggi mendorong abdomennya ke setir. Ia mengalami trauma tumpul abdomen bermakna dan segera dibawa ke IGD untuk pemeriksaan darurat."};
        public string Background(DclLanguage l)=>(l==DclLanguage.Indonesian?backgroundsId:backgroundsEn)[Math.Max(0,Math.Min(4,backgroundIndex))];
    }
}

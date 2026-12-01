using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Surgery.Editor
{
    public static class DclGeometryChecks
    {
        [MenuItem("Tools/Surgery/Run DCL Scoring Checks")]
        public static void Run()
        {
            int assertions=0;void Check(bool value,string message){assertions++;if(!value)throw new Exception("DCL scoring check failed: "+message);}
            var profile=ScriptableObject.CreateInstance<DclScenarioProfile>();var host=new GameObject("DCL scoring fixture");var tissue=host.AddComponent<CuttableTissue>();
            try
            {
                Check(Mathf.Approximately(profile.requiredDrainFraction,0.6f)&&!profile.requireEvacuationVisibility,"default evacuation needs 60% drainage without a hidden visibility gate");
                Check(!profile.DrainageTargetMet(0.401f)&&profile.DrainageTargetMet(0.4f),"60% drainage boundary");
                profile.requiredDrainFraction=0.8f;Check(!profile.DrainageTargetMet(0.21f)&&profile.DrainageTargetMet(0.2f),"drainage target is configurable");
                profile.requiredDrainFraction=1;Check(!profile.DrainageTargetMet(0.01f)&&profile.DrainageTargetMet(0),"100% remains available");profile.requiredDrainFraction=0.6f;
                Check(profile.TimeScore(90)==100&&profile.TimeScore(240)==0,"time-score endpoints");Check(Mathf.Abs(profile.TimeScore(165)-50)<0.001f,"time-score midpoint");
                Check(profile.TimeScore(0)==100&&profile.TimeScore(999)==0,"time score clamps");Check(profile.Accuracy(0)==1&&profile.Accuracy(0.02f)==0,"spatial score clamps");
                var curve=new Vector3[41];for(int i=0;i<curve.Length;i++)curve[i]=new Vector3(0,0,-0.1f+i*0.005f);
                var evaluator=new MidlineIncisionEvaluator(profile,curve);
                Vector3[] polygon={new Vector3(-0.001f,0,-0.11f),new Vector3(-0.001f,0,0.11f),new Vector3(0.001f,0,0.11f),new Vector3(0.001f,0,-0.11f)};
                var cuts=new[]{new CutSurface(0,Vector3.zero,Vector3.up,0.0004f,polygon)};
                evaluator.Record(tissue,cuts,host.transform);Check(evaluator.Complete&&evaluator.Coverage==1,"continuous committed footprint completes coverage");
                Check(evaluator.Score>99,"precise complete incision receives full credit");int samples=evaluator.Trace.Count;
                evaluator.Record(tissue,cuts,host.transform);Check(evaluator.Trace.Count==samples&&evaluator.Coverage==1,"duplicate footprint does not inflate trace or coverage");
                evaluator.Reset();Check(evaluator.Coverage==0&&!evaluator.Complete&&evaluator.Score==0,"reset clears score evidence");
                var remote=(Vector3[])polygon.Clone();for(int i=0;i<remote.Length;i++)remote[i]+=Vector3.right*0.08f;
                evaluator.Record(tissue,new[]{new CutSurface(0,Vector3.right*0.08f,Vector3.up,0.0004f,remote)},host.transform);
                Check(evaluator.Coverage==0&&!evaluator.Complete,"remote cut earns no intended path coverage");evaluator.Record(tissue,cuts,host.transform);
                Check(evaluator.Complete&&evaluator.Score<90&&evaluator.Precision<1,"off-route cuts remain penalized after the intended path is completed");
                evaluator.Reset();
                var tilted=(Vector3[])polygon.Clone();
                for(int i=0;i<tilted.Length;i++){tilted[i].x+=0.012f+tilted[i].z*0.025f;tilted[i].y+=0.004f;}
                evaluator.Record(tissue,new[]{new CutSurface(0,Vector3.zero,Vector3.up,0.0004f,tilted)},host.transform);
                Check(evaluator.Complete&&evaluator.Precision>0.99f,"slightly tilted and offset real skin cuts still complete the incision");
                float tolerantCoverage=evaluator.Coverage;profile.incisionDetectionOffset=0;evaluator.Reset();
                evaluator.Record(tissue,new[]{new CutSurface(0,Vector3.zero,Vector3.up,0.0004f,tilted)},host.transform);
                Check(evaluator.Coverage<tolerantCoverage,"setting the offset to zero restores stricter acceptance");
                profile.incisionDetectionOffset=0.01f;
                foreach(var key in DclText.Keys){Check(!string.IsNullOrWhiteSpace(DclText.Get(key,DclLanguage.English)),"English text "+key);Check(!string.IsNullOrWhiteSpace(DclText.Get(key,DclLanguage.Indonesian)),"Indonesian text "+key);}
                File.WriteAllText("Library/dcl-scoring-checks.txt","PASS: "+assertions+" assertions; score boundaries, committed footprint coverage, retrace protection, off-route penalties, reset and complete bilingual string set.");Debug.Log("DCL SCORING CHECKS PASSED: "+assertions);
            }
            finally{UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(profile);}
        }
    }
}

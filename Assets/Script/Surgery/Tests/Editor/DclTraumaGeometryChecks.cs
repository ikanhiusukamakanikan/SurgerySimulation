using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace Surgery.Editor
{
    public static class DclTraumaGeometryChecks
    {
        [MenuItem("Tools/Surgery/Run Packing and Pringle Scoring Checks")]
        public static void Run()
        {
            int count=0;void Check(bool v,string reason){count++;if(!v)throw new Exception(reason);}
            var p=ScriptableObject.CreateInstance<DclScenarioProfile>();
            var fixture=new GameObject("Packing projection regression");
            try
            {
                var target=new Pose(Vector3.zero,Quaternion.identity);
                Check(DclPackingEvaluator.PoseQuality(target,target,0.035f,45,out _,out _)>0.999f,"exact pad pose full credit");
                Check(DclPackingEvaluator.PoseQuality(new Pose(Vector3.zero,Quaternion.Euler(0,180,0)),target,0.035f,45,out _,out _)>0.999f,"pad half-turn symmetry");
                Check(DclPackingEvaluator.PoseQuality(new Pose(Vector3.right*0.2f,Quaternion.identity),target,0.035f,45,out _,out _)==0,"remote pad rejected");
                var half=new Vector3(.029f,.007f,.0215f);
                float Overlap(Vector3 position,Quaternion rotation)=>DclPackingEvaluator.FootprintOverlap(Matrix4x4.TRS(position,rotation,Vector3.one),Vector3.zero,half,half,.006f);
                Check(Overlap(Vector3.zero,Quaternion.identity)>.999f,"matching ghost footprints have full overlap");
                Check(Mathf.Abs(Overlap(Vector3.right*(half.x*1.1f),Quaternion.identity)-.45f)<.0001f,"45% ghost coverage does not require matching centres");
                Check(Overlap(Vector3.right*(half.x*1.3f),Quaternion.identity)<p.minimumPackingOverlap,"35% coverage is insufficient");
                Check(Overlap(Vector3.zero,Quaternion.Euler(0,90,0))>p.minimumPackingOverlap,"quarter-turn pad rotation still has effective contact");
                Check(Overlap(Vector3.zero,Quaternion.Euler(20,65,15))>p.minimumPackingOverlap,"tilted and rotated pads are evaluated by actual footprint coverage");
                Check(Overlap(Vector3.up*.05f,Quaternion.identity)==0,"floating pad with matching screen footprint has no contact");
                Check(Overlap(Vector3.down*.05f,Quaternion.identity)==0,"pad far below ghost has no contact");
                Check(Overlap(Vector3.right*.2f,Quaternion.Euler(0,90,0))==0,"rotated remote pad has no overlap");
                Check(DclPackingEvaluator.CountScore(new[]{2,2,2,2},2)==100,"per-quadrant matching counts");
                Check(DclPackingEvaluator.CountScore(new[]{4,0,2,2},2)<100,"total count alone cannot replace quadrant coverage");
                Check(DclPackingEvaluator.CountScore(new[]{3,2,2,2},2)<100,"excess padding reduces count score");
                Check(DclPackingEvaluator.Score(1,new[]{2,2,2,2},2,100)==100,"packing score bound");
                Check(p.PackingTimeScore(120)==100&&p.PackingTimeScore(300)==0,"packing time endpoints");
                Check(p.PringleTimeScore(60)==100&&p.PringleTimeScore(180)==0,"Pringle time endpoints");
                Check(DclPringleTool.ValidPose(target,target,p,out _,out _,out float quality)&&quality==1,"clamp pose and jaw span valid");
                Check(!DclPringleTool.ValidPose(new Pose(Vector3.right*0.03f,Quaternion.identity),target,p,out _,out _,out _),"wrong clamp position rejected");
                Check(!DclPringleTool.ValidPose(new Pose(Vector3.zero,Quaternion.Euler(0,90,0)),target,p,out _,out _,out _),"wrong clamp direction rejected");
                p.clampJawLength=0.02f;Check(!DclPringleTool.ValidPose(target,target,p,out _,out _,out _),"undersized jaws cannot score correct despite matching center");
                p.clampJawLength=0.03f;Check(!DclPringleTool.ValidPose(new Pose(Vector3.right*0.01f,Quaternion.identity),target,p,out _,out _,out _),"offset within position tolerance must still enclose the full pedicle cross-section");
                fixture.transform.SetPositionAndRotation(new Vector3(3,1,-2),Quaternion.Euler(0,35,0));
                var support=GameObject.CreatePrimitive(PrimitiveType.Cube);support.name="Small intestine";support.transform.SetParent(fixture.transform,false);
                support.transform.localPosition=new Vector3(0.12f,-0.06f,-0.12f);support.transform.localScale=Vector3.one*0.03f;
                UnityEngine.Object.DestroyImmediate(support.GetComponent<BoxCollider>());
                var collider=support.AddComponent<MeshCollider>();collider.sharedMesh=support.GetComponent<MeshFilter>().sharedMesh;
                Physics.SyncTransforms();
                Check(DclTraumaAnatomy.TryProjectSupport(new[]{collider},fixture.transform,new Vector2(0.08f,-0.12f),null,out var projected)&&projected.collider==collider,"packing point in a bowel gap finds nearby real support on a rotated patient");
                Check(!DclTraumaAnatomy.TryProjectSupport(new[]{collider},fixture.transform,new Vector2(0.08f,-0.12f),"Liver",out _),"required liver target cannot fall back onto bowel");
                support.transform.localPosition=new Vector3(0.12f,0.35f,-0.12f);Physics.SyncTransforms();
                Check(DclTraumaAnatomy.TryProjectSupport(new[]{collider},fixture.transform,new Vector2(0.12f,-0.12f),null,out _),"projection ray starts above high anatomy rather than inside it");
                support.transform.localPosition=new Vector3(-0.02f,-0.06f,-0.12f);Physics.SyncTransforms();
                Check(!DclTraumaAnatomy.TryProjectSupport(new[]{collider},fixture.transform,new Vector2(0.02f,-0.12f),null,out _),"packing search never crosses the anatomical midline");
                File.WriteAllText("Library/dcl-trauma-scoring-checks.txt","PASS: "+count+" packing-count, pose, jaw coverage and time-score checks.");Debug.Log("DCL TRAUMA SCORING CHECKS PASSED: "+count);
            }finally{UnityEngine.Object.DestroyImmediate(fixture);UnityEngine.Object.DestroyImmediate(p);}
        }
    }
}

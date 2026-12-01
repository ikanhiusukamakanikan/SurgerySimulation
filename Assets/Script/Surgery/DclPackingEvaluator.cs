using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    [Serializable] public sealed class DclPackingTarget
    {
        public int quadrant;
        public Transform anchor;
        public Vector3 halfSize=new Vector3(0.029f,0.007f,0.0215f);
        public int occupant=-1;
    }
    [Serializable] public sealed class DclPadRecord
    {
        public int id,quadrant=-1,slot=-1,placements,repositions;
        public int spawnOrder;
        public bool recycled;
        public bool compression,effective,everUsed;
        public float positionErrorMm,angleError,quality,stable,overlap;
        public Vector3 position;
        public Quaternion rotation;
    }
    /// <summary>Coverage is measured before stabilization. Each physical pad and target count once.</summary>
    public static class DclPackingEvaluator
    {
        public static float ContactOverlap(BoxCollider pad,Transform target,Vector3 targetHalfSize,float contactOffset)
        {
            if(!pad||!target)return 0;
            return FootprintOverlap(target.worldToLocalMatrix*pad.transform.localToWorldMatrix,pad.center,pad.size*0.5f,targetHalfSize,contactOffset);
        }
        /// <summary>Ghost surface covered by the real pad footprint, with a thickness/contact check.</summary>
        public static float FootprintOverlap(Matrix4x4 padToTarget,Vector3 centre,Vector3 halfSize,Vector3 targetHalfSize,float contactOffset)
        {
            float minY=float.PositiveInfinity,maxY=float.NegativeInfinity;
            for(int corner=0;corner<8;corner++)
            {
                var p=padToTarget.MultiplyPoint3x4(centre+Vector3.Scale(halfSize,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1)));
                minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
            }
            if(minY>targetHalfSize.y+contactOffset||maxY< -targetHalfSize.y-contactOffset)return 0;
            Span<Vector2> a=stackalloc Vector2[12];Span<Vector2> b=stackalloc Vector2[12];
            for(int i=0;i<4;i++)
            {
                var p=padToTarget.MultiplyPoint3x4(centre+new Vector3(i<2?-halfSize.x:halfSize.x,0,i==0||i==3?-halfSize.z:halfSize.z));a[i]=new Vector2(p.x,p.z);
            }
            int count=4;
            for(int face=0;face<4&&count>=3;face++)
            {
                int axis=face/2;float sign=face%2==0?1:-1,limit=axis==0?targetHalfSize.x:targetHalfSize.z;
                var previous=a[count-1];float dp=previous[axis]*sign-limit;int kept=0;
                for(int i=0;i<count;i++)
                {
                    var current=a[i];float dc=current[axis]*sign-limit;
                    if((dp<=0)!=(dc<=0))b[kept++]=Vector2.LerpUnclamped(previous,current,dp/(dp-dc));
                    if(dc<=0)b[kept++]=current;previous=current;dp=dc;
                }
                var swap=a;a=b;b=swap;count=kept;
            }
            if(count<3)return 0;float area=0;
            for(int i=0;i<count;i++){var p=a[i];var q=a[(i+1)%count];area+=p.x*q.y-p.y*q.x;}
            return Mathf.Clamp01(Mathf.Abs(area)*0.5f/Mathf.Max(1e-8f,4*targetHalfSize.x*targetHalfSize.z));
        }
        public static float PoseQuality(Pose actual,Pose target,float positionTolerance,float angleTolerance,out float distance,out float angle)
        {
            distance=Vector3.Distance(actual.position,target.position);
            // A rectangular folded pad is equivalent after a half turn around its normal.
            float ordinary=Quaternion.Angle(actual.rotation,target.rotation);
            angle=Mathf.Min(ordinary,Quaternion.Angle(actual.rotation,target.rotation*Quaternion.Euler(0,180,0)));
            if(distance>positionTolerance||angle>angleTolerance)return 0;
            return 0.7f*(1-Mathf.Clamp01(distance/Mathf.Max(0.001f,positionTolerance)))+0.3f*(1-Mathf.Clamp01(angle/Mathf.Max(1,angleTolerance)));
        }
        public static float CountScore(int[] counts,int required)
        {
            float score=0;foreach(int count in counts)score+=Mathf.Clamp01(1-Mathf.Abs(count-required)/(float)Mathf.Max(1,required));
            return counts.Length==0?0:100*score/counts.Length;
        }
        public static float Score(float quality,int[] counts,int required,float timeScore)=>Mathf.Clamp(50*quality+0.3f*CountScore(counts,required)+0.2f*timeScore,0,100);
    }
}

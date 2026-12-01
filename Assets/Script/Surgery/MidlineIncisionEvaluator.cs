using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Scores committed removed skin footprints, never uncommitted blade poses.</summary>
    public sealed class MidlineIncisionEvaluator
    {
        readonly DclScenarioProfile profile;
        readonly Vector3[] reference;
        readonly bool[] covered;
        readonly HashSet<long> traceCells=new HashSet<long>();
        readonly List<Vector3> trace=new List<Vector3>();
        float deviationSum;
        int precise;
        public IReadOnlyList<Vector3> Trace=>trace;
        public IReadOnlyList<bool> Covered=>covered;
        public Vector3[] Reference=>reference;
        public float Coverage {get;private set;}
        public float MeanDeviation=>trace.Count==0?0:deviationSum/trace.Count;
        public float Precision=>trace.Count==0?0:precise/(float)trace.Count;
        public float LongestGap {get;private set;}
        public float Score=>trace.Count==0?0:100*(0.6f*profile.Accuracy(Mathf.Max(0,MeanDeviation-profile.incisionDetectionOffset))+0.25f*Coverage+0.15f*Precision);
        public bool Complete=>Coverage>=profile.requiredCoverage&&covered[0]&&covered[covered.Length-1]&&LongestGap<=profile.maximumGap+0.00001f;

        public MidlineIncisionEvaluator(DclScenarioProfile settings,Vector3[] curve)
        {profile=settings;reference=curve;covered=new bool[curve.Length];}
        public void Reset(){Array.Clear(covered,0,covered.Length);traceCells.Clear();trace.Clear();deviationSum=0;precise=0;Coverage=0;LongestGap=0;}
        public void Record(CuttableTissue tissue,IReadOnlyList<CutSurface> surfaces,Transform frame)
        {
            foreach(var surface in surfaces)
            {
                if(surface.material!=0||surface.boundary==null||surface.boundary.Length<3)continue;
                var polygon=surface.boundary;
                for(int j=1;j+1<polygon.Length;j++)
                {
                    var a=frame.InverseTransformPoint(tissue.transform.TransformPoint(polygon[0]));
                    var b=frame.InverseTransformPoint(tissue.transform.TransformPoint(polygon[j]));
                    var c=frame.InverseTransformPoint(tissue.transform.TransformPoint(polygon[j+1]));
                    for(int k=0;k<reference.Length;k++)
                        if(!covered[k]&&(TissueSpatialIndex.ClosestTriangle(reference[k],a,b,c)-reference[k]).sqrMagnitude<=profile.IncisionAcceptanceRadius*profile.IncisionAcceptanceRadius)covered[k]=true;
                    // Rasterize a bounded trace in surface space to deduplicate subdivisions and retracing.
                    int steps=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a-b).magnitude,(b-c).magnitude,(c-a).magnitude)/0.0025f),1,96);
                    for(int row=0;row<=steps;row++)
                    {
                        float t=row/(float)steps;
                        var left=Vector3.Lerp(a,b,t);var right=Vector3.Lerp(a,c,t);
                        int across=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(left,right)/0.0025f),1,96);
                        for(int x=0;x<=across;x++)AddTrace(Vector3.Lerp(left,right,x/(float)across));
                    }
                }
            }
            int count=0;float gap=0;LongestGap=0;
            for(int i=0;i<covered.Length;i++)
            {
                float step=i>0?Vector3.Distance(reference[i-1],reference[i]):0;
                if(covered[i]){count++;gap=0;}else{gap+=step;LongestGap=Mathf.Max(LongestGap,gap);}
            }
            Coverage=count/(float)covered.Length;
        }
        void AddTrace(Vector3 point)
        {
            int x=Mathf.RoundToInt(point.x/0.0025f),z=Mathf.RoundToInt(point.z/0.0025f);
            long key=((long)x<<32)^(uint)z;if(!traceCells.Add(key))return;
            float distance=float.PositiveInfinity;
            for(int i=1;i<reference.Length;i++)
            {var a=reference[i-1];var edge=reference[i]-a;float t=Mathf.Clamp01(Vector3.Dot(point-a,edge)/Mathf.Max(1e-12f,edge.sqrMagnitude));distance=Mathf.Min(distance,Vector3.Distance(point,a+edge*t));}
            trace.Add(point);deviationSum+=distance;if(distance<=profile.IncisionAcceptanceRadius)precise++;
        }
    }
}

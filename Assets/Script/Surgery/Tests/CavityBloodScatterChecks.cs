#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>Checks that the evacuable liquid stays in many small, disconnected drops.</summary>
    internal static class CavityBloodScatterChecks
    {
        public static void Run(CavityBloodLiquid fluid,Action<bool,string> check)
        {
            int count=fluid.ParticleCount,groups=0;float largest=0,smallest=float.PositiveInfinity;
            var visited=new bool[count];var queue=new int[count];
            float connection=fluid.ParticleRadius*3.5f;
            for(int start=0;start<count;start++)
            {
                if(visited[start])continue;
                groups++;int head=0,tail=1;queue[0]=start;visited[start]=true;float amount=0;
                while(head<tail)
                {
                    int i=queue[head++];amount+=fluid.GetParticleAmount(i);
                    for(int j=0;j<count;j++)
                    {
                        if(visited[j]||(fluid.GetParticlePosition(i)-fluid.GetParticlePosition(j)).sqrMagnitude>connection*connection)continue;
                        visited[j]=true;queue[tail++]=j;
                    }
                }
                largest=Mathf.Max(largest,amount);
                smallest=Mathf.Min(smallest,amount);
            }
            check(groups>=24,"blood is scattered into at least 24 separate drops; actual="+groups);
            check(largest<fluid.RemainingAmount*0.18f,"no connected blood patch holds 18% of the liquid; largest="+largest);
            check(largest>=smallest*3,"isolated drops and merged patches have varied sizes rather than equal amounts");
            Debug.Log($"Blood scatter: {groups} separate drops and merged patches; largest contains {largest/Mathf.Max(fluid.RemainingAmount,0.000001f):P1} of the liquid; largest/smallest={largest/Mathf.Max(smallest,0.000001f):F1}.");
        }
    }
}
#endif

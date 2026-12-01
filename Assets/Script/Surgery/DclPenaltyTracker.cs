using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    [Serializable] public sealed class DclPenaltyIncident
    {
        public string id,parentIncidentId,rule,phase,target,tool,evidence;
        public int severity,points;
        public float started,ended,duration;
        public Vector3 position;
        public bool resolved;
    }
    [Serializable] public sealed class DclPenaltyAggregate
    {public string rule;public int count,points,severity;public float duration;}
    [Serializable] public sealed class DclDetectorCoverage
    {public string rule,status,detail;}

    /// <summary>One charged primary rule per causal incident. Rendering and recorder events never create counts.</summary>
    public sealed class DclPenaltyTracker
    {
        readonly DclPenaltyProfile profile;
        readonly Dictionary<string,DclPenaltyIncident> byId=new Dictionary<string,DclPenaltyIncident>();
        readonly List<DclPenaltyIncident> incidents=new List<DclPenaltyIncident>();
        readonly List<DclPenaltyAggregate> aggregates=new List<DclPenaltyAggregate>();
        public IReadOnlyList<DclPenaltyIncident> Incidents=>incidents;
        public IReadOnlyList<DclPenaltyAggregate> Aggregates=>aggregates;
        public int Total {get;private set;}
        public int SafetyIndex=>Mathf.Max(0,100-Total);
        public int Revision {get;private set;}
        public DclPenaltyTracker(DclPenaltyProfile settings){profile=settings;}
        public DclPenaltyIncident Record(string id,DclPenaltyKind kind,DclPhase phase,float time,string target="",string tool="",string evidence="",Vector3 position=default,int overridePoints=-1)
        {
            var rule=profile?profile.Rule(kind):null;
            if(!profile||!profile.enabled||rule==null||!rule.enabled||string.IsNullOrEmpty(id))return null;
            int points=overridePoints<0?rule.points:Mathf.Max(0,overridePoints);
            if(byId.TryGetValue(id,out var existing))
            {
                // Related consequences share an id. Keep the highest impact primary rule, with severity as tie-breaker.
                if(points<existing.points||points==existing.points&&rule.severity<=existing.severity)return existing;
                existing.rule=Code(kind);existing.points=points;existing.severity=rule.severity;existing.evidence=evidence;existing.ended=time;Rebuild();return existing;
            }
            var incident=new DclPenaltyIncident{id=id,parentIncidentId=id,rule=Code(kind),phase=phase.ToString(),started=time,ended=time,target=target,tool=tool,evidence=evidence,position=position,points=points,severity=rule.severity};
            byId.Add(id,incident);incidents.Add(incident);Rebuild();return incident;
        }
        public void Duration(string id,float seconds,float time,bool resolved=false)
        {
            if(!byId.TryGetValue(id,out var incident))return;
            if(Mathf.Abs(incident.duration-seconds)<0.05f&&incident.resolved==resolved)return;
            incident.duration=Mathf.Max(0,seconds);incident.ended=time;incident.resolved=resolved;Rebuild();
        }
        public void Resolve(string id,float time)
        {if(byId.TryGetValue(id,out var i)&&!i.resolved){i.resolved=true;i.ended=time;Revision++;}}
        void Rebuild()
        {
            aggregates.Clear();Total=0;
            foreach(var i in incidents)
            {
                Total+=i.points;DclPenaltyAggregate row=null;
                foreach(var a in aggregates)if(a.rule==i.rule){row=a;break;}
                if(row==null){row=new DclPenaltyAggregate{rule=i.rule,severity=i.severity};aggregates.Add(row);}
                row.count++;row.points+=i.points;row.duration+=i.duration;row.severity=Mathf.Max(row.severity,i.severity);
            }
            aggregates.Sort((a,b)=>a.points!=b.points?b.points.CompareTo(a.points):a.severity!=b.severity?b.severity.CompareTo(a.severity):a.count!=b.count?b.count.CompareTo(a.count):string.CompareOrdinal(a.rule,b.rule));Revision++;
        }
        public void Reset(){byId.Clear();incidents.Clear();aggregates.Clear();Total=0;Revision++;}
        public static string Code(DclPenaltyKind kind)=>"P"+((int)kind).ToString("00");
    }
}

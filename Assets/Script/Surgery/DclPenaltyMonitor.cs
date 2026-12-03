using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    [Serializable] public sealed class DclInventoryRecord
    {public string item,state;public bool plannedInPatient;}
    /// <summary>Semantic interaction edges and active simulation time, independent of task scoring.</summary>
    public sealed class DclPenaltyMonitor
    {
        sealed class RemovedPad {public int id,quadrant;public bool compression;public float seconds;public string key;public bool charged;}
        readonly DclScenarioController owner;
        readonly DclPenaltyProfile profile;
        readonly List<RemovedPad> removedPads=new List<RemovedPad>();
        readonly Dictionary<int,string> padAttempts=new Dictionary<int,string>();
        readonly Dictionary<int,float> releasedPads=new Dictionary<int,float>();
        readonly List<int> settledPads=new List<int>();
        readonly List<DclDetectorCoverage> coverage=new List<DclDetectorCoverage>();
        readonly HashSet<string> declarations=new HashSet<string>();
        static readonly string[] quadrantKeys={"quadrant:0","quadrant:1","quadrant:2","quadrant:3"};
        public DclPenaltyTracker Tracker {get;private set;}
        public DclPenaltyProfile Profile=>profile;
        public float ActiveSeconds {get;private set;}
        public float ContinuousOcclusion {get;private set;}
        public bool OcclusionWarning=>ContinuousOcclusion>=profile.occlusionWarningSeconds;
        public string LastRule {get;private set;}
        public string LastTarget {get;private set;}
        public float WarningUntil {get;private set;}
        int sequence,occlusionEpisode,stroke;
        float obstruction,clear,releaseClear,lastCut=-100;
        double occlusionTime;
        string obstructionId,occlusionId;
        bool closedBefore,obstructionCharged,pendingEarlyRelease;
        public DclPenaltyMonitor(DclScenarioController scenario,DclPenaltyProfile settings)
        {owner=scenario;profile=settings;Tracker=new DclPenaltyTracker(profile);owner.Recorder.EventLogged+=OnEvent;}
        bool Active=>owner.ClinicalActive&&profile.enabled;
        string Next(string prefix)=>prefix+":"+(++sequence);
        public DclPenaltyIncident Record(string id,DclPenaltyKind kind,string target="",string tool="",string evidence="",Vector3 worldPosition=default,int points=-1)
        {
            if(!Active)return null;
            int revision=Tracker.Revision;
            var incident=Tracker.Record(id,kind,owner.Phase,ActiveSeconds,target,tool,evidence,owner.Access.Frame.InverseTransformPoint(worldPosition),points);
            if(incident!=null&&revision!=Tracker.Revision)
            {
                LastRule=incident.rule;LastTarget=target;WarningUntil=ActiveSeconds+5;
                owner.Recorder.Log(owner.Phase,"penalty_recorded",incident.rule,id+";points="+incident.points);
            }
            return incident;
        }
        void OnEvent(DclSessionEvent e)
        {
            if(!Active)return;
            if(e.action=="early_clamp_release"){pendingEarlyRelease=true;return;}
            if(e.action=="clamp_rejected"||e.action=="clamp_misplaced")Record(Next("clamp-attempt"),DclPenaltyKind.RejectedClamp,e.target,"applier",e.value);
            if(e.action=="clamp_wrong_structure")Record(Next("wrong-clamp"),DclPenaltyKind.WrongClamp,e.target,"bulldog",e.value);
            if(e.action=="clot_wrong_release")Record(Next("clot-release"),DclPenaltyKind.ClotDisposal,e.target,"hand","Clot released outside disposal tray");
            if(owner.Trauma==null||!int.TryParse(e.target,out int id)||id<0||id>=owner.Trauma.Packing.Pads.Length)return;
            var pad=owner.Trauma.Packing.Pads[id];
            if(e.action=="pad_recycled"){padAttempts.Remove(id);releasedPads.Remove(id);return;}
            if(e.action.StartsWith("pad_release_",StringComparison.Ordinal))
            {
                string key=Next("pad-release:"+id);padAttempts[id]=key;
                if(!owner.Trauma.Anatomy.ReadyForPlacement||!owner.Trauma.Packing.InOperativeField(pad.transform.position)||owner.Trauma.Packing.InAccountingTray(pad.transform.position))return;
                releasedPads[id]=0;
                if(owner.Injuries.ForbiddenPacking(pad.transform.position))Record(key,DclPenaltyKind.ForbiddenPacking,id.ToString(),"pad","Released inside the authored laceration exclusion zone",pad.transform.position);
            }
            if(e.action.StartsWith("pad_rejected_",StringComparison.Ordinal)&&padAttempts.TryGetValue(id,out var attempt))
                Record(attempt,DclPenaltyKind.PadPlacement,id.ToString(),"pad",e.action,pad.transform.position);
            if(e.action=="pad_excess")Record("excess-pad:"+id,DclPenaltyKind.ExcessPad,id.ToString(),"pad","Additional pad released on an occupied valid quadrant contact",pad.transform.position);
            if(e.action=="pad_removed")
            {removedPads.Add(new RemovedPad{id=id,quadrant=pad.evidence.quadrant,compression=pad.evidence.compression,key=Next("lost-packing:"+id)});}
        }
        public void RecordIncision(IReadOnlyList<Vector3> trace,int firstNew)
        {
            if(!Active||firstNew>=trace.Count)return;
            if(ActiveSeconds-lastCut>profile.newIncisionStrokeGap)stroke++;
            lastCut=ActiveSeconds;
            for(int n=firstNew;n<trace.Count;n++)
            {
                float distance=float.PositiveInfinity;var p=trace[n];var curve=owner.Evaluator.Reference;
                for(int i=1;i<curve.Length;i++){var edge=curve[i]-curve[i-1];float t=Mathf.Clamp01(Vector3.Dot(p-curve[i-1],edge)/Mathf.Max(1e-12f,edge.sqrMagnitude));distance=Mathf.Min(distance,Vector3.Distance(p,curve[i-1]+edge*t));}
                if(distance>owner.profile.IncisionAcceptanceRadius+0.0001f)
                {Record("incision:"+stroke,DclPenaltyKind.OffCorridor,"abdominal skin","scalpel","New committed cut outside approved corridor",owner.Access.Frame.TransformPoint(p));break;}
            }
        }
        public void Tick(float dt)
        {
            if(!Active||dt<=0)return;
            ActiveSeconds+=dt;
            if(owner.Tools.State==SuctionState.Obstructed&&owner.Tools.Suction.IsHeld)
            {
                clear=0;if(obstruction<=0)obstructionId=Next("suction");obstruction+=dt;
                if(obstruction>profile.suctionGraceSeconds)
                {if(!obstructionCharged){Record(obstructionId,DclPenaltyKind.ObstructedSuction,"tissue contact","suction","Sustained obstructed suction",owner.Tools.Suction.tip.position);obstructionCharged=true;}Tracker.Duration(obstructionId,obstruction,ActiveSeconds);}
            }
            else if(obstruction>0)
            {clear+=dt;if(clear>=profile.suctionClearSeconds){Tracker.Duration(obstructionId,obstruction,ActiveSeconds,true);obstruction=clear=0;obstructionCharged=false;}}
            if(owner.Trauma==null)return;
            var trauma=owner.Trauma;
            bool closed=trauma.Tool.Closed;
            if(closed)
            {
                if(!closedBefore&&ContinuousOcclusion<=0){occlusionId="occlusion:"+(++occlusionEpisode);releaseClear=0;}
                releaseClear=0;occlusionTime+=dt;ContinuousOcclusion=(float)occlusionTime;
                if(ContinuousOcclusion>=profile.occlusionPenaltySeconds)
                {
                    var rule=profile.Rule(DclPenaltyKind.ProlongedOcclusion);
                    int points=Mathf.Min(profile.maximumOcclusionPoints,(1+Mathf.FloorToInt((ContinuousOcclusion-profile.occlusionPenaltySeconds)/Mathf.Max(0.1f,profile.occlusionStepSeconds)))*(rule==null?0:rule.points));
                    Record(occlusionId,DclPenaltyKind.ProlongedOcclusion,"hepatoduodenal pedicle","bulldog","Scenario occlusion time; not a clinical ischemia threshold",trauma.Anatomy.Pedicle.position,points);Tracker.Duration(occlusionId,ContinuousOcclusion,ActiveSeconds);
                }
            }
            else if(ContinuousOcclusion>0)
            {
                // A one-frame opening cannot erase the accumulated episode.
                releaseClear+=dt;if(releaseClear>=profile.suctionClearSeconds){Tracker.Duration(occlusionId,ContinuousOcclusion,ActiveSeconds,true);ContinuousOcclusion=releaseClear=0;occlusionTime=0;}
            }
            closedBefore=closed;
            if(pendingEarlyRelease)
            {
                pendingEarlyRelease=false;
                if(!closed&&!trauma.Packing.CompressionEffective&&trauma.Bleeding.LiverFraction>0.2f)
                    Record(Next("early-release"),DclPenaltyKind.EarlyRelease,"liver injury","bulldog","Unplanned release with increased inflow and no effective replacement control");
            }
            for(int i=removedPads.Count-1;i>=0;i--)
            {
                var r=removedPads[i];bool restored=r.compression?trauma.Packing.CompressionEffective:r.quadrant>=0&&trauma.Packing.Effectiveness(r.quadrant)>=1;
                if(restored){Tracker.Resolve(r.key,ActiveSeconds);removedPads.RemoveAt(i);continue;}
                r.seconds+=dt;
                bool loss=r.compression?trauma.Bleeding.LiverFraction>0.2f:r.quadrant>=0&&trauma.Packing.Effectiveness(r.quadrant)<1&&!(r.quadrant==0&&(closed||trauma.Packing.CompressionEffective));
                if(!r.charged&&loss&&r.seconds>profile.packingRepositionSeconds)
                {Record(r.key,DclPenaltyKind.LostPacking,r.id.ToString(),"pad","Effective coverage removed without replacement after reposition grace");r.charged=true;}
            }
            settledPads.Clear();
            foreach(var pair in releasedPads)settledPads.Add(pair.Key);
            foreach(int id in settledPads)
            {
                var pad=trauma.Packing.Pads[id];releasedPads[id]+=dt;
                if(pad.item.IsHeld){releasedPads.Remove(id);continue;}
                if(releasedPads[id]<owner.profile.packingStableSeconds)continue;
                releasedPads.Remove(id);
                if(pad.evidence.effective&&padAttempts.TryGetValue(id,out var key))Tracker.Resolve(key,ActiveSeconds);
            }
            for(int q=0;q<4;q++)if(trauma.Packing.Effectiveness(q)>=1)declarations.Remove(quadrantKeys[q]);
            if(trauma.Bleeding.LiverFraction<=0.2f&&trauma.Packing.Complete&&owner.Injuries.ControlAchieved)declarations.Remove("control");
            if(!trauma.Tool.Closed)declarations.Remove("clamp");
            if(!InventoryMismatch())declarations.Remove("inventory");
        }
        int PadState(DclPackingPad pad)
        {return !pad.Issued||!pad.evidence.everUsed&&!pad.gameObject.activeSelf?0:pad.item.IsHeld?1:pad.evidence.effective?2:owner.Trauma.Packing.InCleanTray(pad.transform.position)?3:owner.Trauma.Packing.InUsedTray(pad.transform.position)?4:5;}
        public void ConfirmStage()
        {
            if(!Active)return;
            owner.Recorder.Log(owner.Phase,"stage_completion_declared");
            var t=owner.Trauma;if(t==null)return;
            if(owner.Phase==DclPhase.Packing||owner.FreeAssessment)
            {
                for(int q=0;q<4;q++)if(t.Packing.Effectiveness(q)<1&&declarations.Add(quadrantKeys[q]))Record(Next("declaration:"+quadrantKeys[q]),DclPenaltyKind.MissingQuadrant,q.ToString(),"confirmation","Required quadrant not effective at explicit completion declaration");
            }
            if(owner.Phase!=DclPhase.Pringle&&!owner.FreeAssessment)return;
            if((t.Bleeding.LiverFraction>0.2f||!t.Packing.Complete||!owner.Injuries.ControlAchieved)&&declarations.Add("control"))Record(Next("declaration:control"),DclPenaltyKind.UncontrolledDeclaration,"hemorrhage control","confirmation","Uncontrolled bleeding at explicit completion declaration");
            if(t.Tool.Closed&&declarations.Add("clamp"))Record(Next("declaration:clamp"),DclPenaltyKind.ClampLeftClosed,"bulldog","confirmation","This scenario requires clamp release before completion");
            if(InventoryMismatch()&&declarations.Add("inventory"))Record(Next("declaration:inventory"),DclPenaltyKind.InventoryMismatch,"inventory","confirmation","At least one instrument or pad has no reconciled location");
        }
        bool InventoryMismatch()
        {
            foreach(var pad in owner.Trauma.Packing.Pads)if(PadState(pad)==5)return true;
            var tool=owner.Trauma.Tool;
            return tool.Clamp.gameObject.activeSelf&&!tool.JawClosed&&!tool.AnyHeld&&tool.State==DclClampState.Tray&&!tool.Returned;
        }
        public DclInventoryRecord[] AuditInventory()
        {
            if(owner.Trauma==null)return Array.Empty<DclInventoryRecord>();
            var t=owner.Trauma;var result=new List<DclInventoryRecord>();
            foreach(var pad in t.Packing.Pads)
            {
                if(t.Packing.UsesSupply&&!pad.Issued)continue;
                string[] states={"unused","held","planned_in_patient","clean_tray","removed_tray","unaccounted"};string state=states[PadState(pad)];
                result.Add(new DclInventoryRecord{item="pad:"+pad.evidence.id,state=state,plannedInPatient=state=="planned_in_patient"});
            }
            result.Add(new DclInventoryRecord{item="bulldog",state=t.Tool.JawClosed?"on_target":t.Tool.AnyHeld?"held":t.Tool.State==DclClampState.MountedOpen||t.Tool.State==DclClampState.RecapturedOpen?"mounted":t.Tool.Returned||!t.Tool.Clamp.gameObject.activeSelf?"instrument_tray":"unaccounted"});
            return result.ToArray();
        }
        public void Capture(DclSessionReport report)
        {
            report.penaltyRubric=profile.version;report.penaltyConfiguration=JsonUtility.ToJson(profile);report.penaltyTotal=Tracker.Total;report.safetyIndex=Tracker.SafetyIndex;
            report.activeSimulationSeconds=ActiveSeconds;report.penaltyIncidents=new List<DclPenaltyIncident>(Tracker.Incidents);report.penaltyAggregates=new List<DclPenaltyAggregate>(Tracker.Aggregates);report.inventory=AuditInventory();
            BuildCoverage();report.detectorCoverage=coverage.ToArray();report.safetyCoverage="prototype_geometry";
            bool any=false;foreach(var c in coverage)any|=c.status=="active";if(!any){report.safetyIndex=-1;report.safetyCoverage="not_assessed";}
        }
        public IReadOnlyList<DclDetectorCoverage> Coverage {get {BuildCoverage();return coverage;}}
        void BuildCoverage()
        {
            coverage.Clear();
            foreach(var rule in profile.rules)
            {
                if(rule==null)continue;bool available=true;string detail="Prototype event/geometry detector; no measured tissue force";
                switch(rule.kind)
                {
                    case DclPenaltyKind.MajorVessel:available=owner.Injuries.HasType(DclInjuryType.MajorVessel);break;
                    case DclPenaltyKind.BowelPerforation:available=owner.Injuries.HasType(DclInjuryType.Bowel);detail="Committed cut through configured representative wall thickness";break;
                    case DclPenaltyKind.OrganTear:available=owner.Injuries.HasType(DclInjuryType.SolidOrgan);break;
                    case DclPenaltyKind.VesselInjury:available=owner.Injuries.HasType(DclInjuryType.Vessel);break;
                    case DclPenaltyKind.PackingBeforeEvacuation:case DclPenaltyKind.ClampBeforePacking:case DclPenaltyKind.ClampBeforeEvacuation:
                        available=owner.Trauma!=null&&owner.mode==DclMode.Assessment;detail="Assessment procedure order, once per unresolved prerequisite";break;
                    case DclPenaltyKind.BileDuctInjury:available=owner.Injuries.HasType(DclInjuryType.BileDuct);break;
                    case DclPenaltyKind.OffCorridor:case DclPenaltyKind.ObstructedSuction:case DclPenaltyKind.ClotDisposal:break;
                    default:available=owner.Trauma!=null;break;
                }
                if(owner.Injuries.TruncatedCoverage)detail+="; receiver budget limits anatomical coverage";
                coverage.Add(new DclDetectorCoverage{rule=DclPenaltyTracker.Code(rule.kind),status=!profile.enabled||!rule.enabled?"disabled":available?"active":"not_available",detail=detail});
            }
        }
        public void Reset()
        {
            Tracker.Reset();ActiveSeconds=ContinuousOcclusion=obstruction=clear=releaseClear=0;occlusionTime=0;sequence=occlusionEpisode=stroke=0;lastCut=-100;LastRule=LastTarget=null;WarningUntil=0;closedBefore=obstructionCharged=pendingEarlyRelease=false;removedPads.Clear();padAttempts.Clear();releasedPads.Clear();declarations.Clear();
        }
        public void Dispose(){owner.Recorder.EventLogged-=OnEvent;}
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Assessment evidence is independent of the currently held instrument and phase order.</summary>
    public sealed class DclAssessmentProcedure : IDisposable
    {
        readonly DclScenarioController owner;
        bool packingOrderCharged,clampEvacuationCharged,clampPackingCharged,wasClosed;
        bool applied,observed,compressed,released,residualStarted,residualComplete;
        float observationSeconds,residualStart,residualRemovedAtStart,applicationQuality;
        float orderDeduction;
        float firstApplicationSeconds=-1;
        public bool Opened {get;private set;}
        public DclAssessmentProcedure(DclScenarioController scenario)
        {owner=scenario;owner.Recorder.EventLogged+=OnEvent;}
        public void Open()
        {
            Opened=true;owner.Trauma.BeginPacking();owner.Trauma.Tool.Show();owner.Trauma.Packing.ShowCompression();
            owner.Recorder.Log(owner.Phase,"assessment_actions_available");
        }
        public DclPhase ActivePhase
        {
            get
            {
                var t=owner.Trauma;
                if(t.Tool.AnyHeld)return DclPhase.Pringle;
                if(t.Packing.AnyHeld)return DclPhase.Packing;
                foreach(var item in owner.Tools.Items)if(item.IsHeld)return DclPhase.Evacuation;
                return owner.Phase;
            }
        }
        void OnEvent(DclSessionEvent entry)
        {
            if(!owner.FreeAssessment||!owner.ClinicalActive)return;
            var t=owner.Trauma;var r=owner.Recorder.Report;
            if(entry.action.StartsWith("pad_release_",StringComparison.Ordinal)&&!packingOrderCharged&&!r.evacuationComplete
                &&int.TryParse(entry.target,out int id)&&id>=0&&id<t.Packing.Pads.Length)
            {
                var pad=t.Packing.Pads[id];
                if(t.Packing.InOperativeField(pad.transform.position)&&!t.Packing.InAccountingTray(pad.transform.position))
                {
                    packingOrderCharged=true;
                    Charge(DclPenaltyKind.PackingBeforeEvacuation,owner.Penalties.Profile.packingOrderScoreDeduction,"packing", "Evacuation incomplete when a pad was released in the patient");
                }
            }
            if(entry.action=="clamp_closed"||entry.action=="clamp_wrong_structure")
            {
                if(!r.evacuationComplete&&!clampEvacuationCharged)
                {
                    clampEvacuationCharged=true;
                    Charge(DclPenaltyKind.ClampBeforeEvacuation,owner.Penalties.Profile.clampEvacuationScoreDeduction,"clamp","Evacuation incomplete at clamp closure");
                }
                else if(r.evacuationComplete&&!t.Packing.Complete&&!clampPackingCharged)
                {
                    clampPackingCharged=true;
                    Charge(DclPenaltyKind.ClampBeforePacking,owner.Penalties.Profile.clampPackingScoreDeduction,"clamp","Quadrant packing incomplete at clamp closure");
                }
            }
        }
        void Charge(DclPenaltyKind kind,float deduction,string target,string evidence)
        {
            orderDeduction+=deduction;
            owner.Penalties.Record("assessment-order:"+kind,kind,target,"procedure",evidence);
            owner.Recorder.Log(owner.Phase,"assessment_order_error",target,kind+";scoreDeduction="+deduction.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        public void Tick(float dt)
        {
            var t=owner.Trauma;
            if(dt>0)
            {
                int region=t.Packing.RequestedAccessRegion();
                t.Anatomy.Request(region>=0?region:Mathf.Max(0,t.Anatomy.ActiveRegion),t.Tool.Applier.IsHeld);
            }
            t.Anatomy.Tick(dt);
            t.Packing.Tick(dt,true,true,false,(action,target)=>owner.Recorder.Log(owner.Phase,action,target));
            t.Tool.Tick(dt,true,false);
            if(owner.Stopped)return;
            t.Bleeding.Tick(dt,true,!owner.Recorder.Report.evacuationComplete,t.Tool.Closed&&t.Tool.Quality>0);
            if(dt<=0)return;
            t.AddAssessmentTime(dt);
            bool closed=t.Tool.Closed&&t.Tool.Quality>0;
            if(closed)
            {
                if(!applied)firstApplicationSeconds=t.PringleSeconds;
                applied=true;applicationQuality=Mathf.Max(applicationQuality,t.Tool.Quality);
                observationSeconds+=dt;observed|=observationSeconds>=owner.profile.responseObservationSeconds;
                compressed|=t.Packing.CompressionEffective;
            }
            if(wasClosed&&!closed)
            {
                released=true;
                if(!compressed)owner.Recorder.Log(owner.Phase,"early_clamp_release");
                if(compressed)
                {
                    residualStarted=true;residualStart=owner.Reservoir.Remaining;
                    residualRemovedAtStart=owner.Reservoir.Removed;
                }
            }
            if(residualStarted&&!closed)
                residualComplete=owner.Reservoir.Removed-residualRemovedAtStart>=residualStart*DclHemorrhageProcedure.ResidualDrainTarget;
            if(!closed&&!observed)observationSeconds=0;
            wasClosed=closed;
        }
        public void Capture(DclSessionReport report)
        {
            if(!Opened)return;
            var t=owner.Trauma;
            var effectiveCounts=new int[4];int effective=0;
            foreach(var target in t.Anatomy.PackingTargets)if(target.occupant>=0){effectiveCounts[target.quadrant]++;effective++;}
            float packingProgress=effective/(float)t.Anatomy.PackingTargets.Length;
            float evacuationProgress=.7f*Mathf.Clamp01((1-owner.Reservoir.RemainingFraction)/Mathf.Max(.001f,owner.profile.requiredDrainFraction))+.3f*owner.Tools.DisposedCount/4f;
            report.evacuationScore=evacuationProgress*(80+.2f*owner.profile.TimeScore(owner.EvacuationSeconds));
            report.packingScore=Mathf.Clamp(50*t.Packing.Quality+30*packingProgress+.2f*owner.profile.PackingTimeScore(t.PackingSeconds)*packingProgress,0,100);
            report.packingQuality=t.Packing.Quality;report.clampPlacementSeconds=Mathf.Max(0,firstApplicationSeconds);
            report.residualBloodAtStart=residualStart;report.residualBloodRemoved=residualStarted?Mathf.Max(0,owner.Reservoir.Removed-residualRemovedAtStart):0;
            report.packingCounts=effectiveCounts;report.packingComplete=t.Packing.Complete;
            report.pringleApplied=applied;report.responseObserved=observed;report.compressionPerformed=compressed;
            report.clampReleased=released;report.residualEvacuationComplete=residualComplete;
            bool returned=applied&&released&&t.Tool.Returned;
            report.pringleScore=25*applicationQuality+(observed?15:0)+(compressed?25:0)+(returned?15:0)+(residualComplete?20:0);
            report.pringleComplete=applied&&observed&&compressed&&returned&&residualComplete&&!t.Tool.JawClosed;
            report.temporaryHemorrhageControl=t.Packing.CompressionEffective&&t.Bleeding.LiverFraction<=.2f&&owner.Injuries.ControlAchieved;
            var missing=new List<string>();
            if(!report.evacuationComplete)missing.Add("evacuation");
            if(!report.packingComplete)missing.Add("packing");
            if(!applied)missing.Add("pringle_apply");
            if(!observed)missing.Add("pringle_observe");
            if(!compressed)missing.Add("pringle_compress");
            if(!returned||t.Tool.JawClosed)missing.Add("pringle_remove");
            if(!residualComplete)missing.Add("pringle_suction");
            report.missingSteps=missing.ToArray();report.allStepsComplete=missing.Count==0;
            report.rawScore=(report.incisionScore+report.evacuationScore+report.packingScore+report.pringleScore)*.25f;
            report.orderScoreDeduction=orderDeduction;report.placementScoreDeduction=0;
            foreach(var incident in owner.Penalties.Tracker.Incidents)
                if(incident.rule=="P06"||incident.rule=="P11"||incident.rule=="P12"||incident.rule=="P14")report.placementScoreDeduction+=incident.points;
            report.combinedScore=Mathf.Clamp(report.rawScore-report.orderScoreDeduction-report.placementScoreDeduction,0,100);
        }
        public void Reset()
        {
            Opened=packingOrderCharged=clampEvacuationCharged=clampPackingCharged=wasClosed=applied=observed=compressed=released=residualStarted=residualComplete=false;
            observationSeconds=residualStart=residualRemovedAtStart=applicationQuality=orderDeduction=0;firstApplicationSeconds=-1;
        }
        public void Dispose(){owner.Recorder.EventLogged-=OnEvent;}
    }
}

using System;
using UnityEngine;

namespace Surgery
{
    public enum DclPringleStep { Exposure, LoadAndApply, Observe, Compression, Remove, Recheck, ResidualEvacuation, Complete }
    public sealed class DclHemorrhageProcedure
    {
        readonly DclScenarioController owner;
        readonly DclScenarioProfile profile;
        float stable,observed,firstApplicationTime=-1;
        float packingAccessExcluded,pringleAccessExcluded;
        float residualRemovalStart;
        bool wasClosed;
        public DclTraumaAnatomy Anatomy {get;private set;}
        public DclPackingSystem Packing {get;private set;}
        public DclPringleTool Tool {get;private set;}
        public DclHemorrhage Bleeding {get;private set;}
        public DclPringleStep Step {get;private set;}
        public float PackingSeconds {get;private set;}
        public float PringleSeconds {get;private set;}
        public const float ResidualDrainTarget=0.5f;
        public float ResidualBloodAtStart {get;private set;}
        public float ResidualBloodRemoved {get;private set;}
        public float AutoClearedBlood {get;private set;}
        public float ResidualDrainFraction=>ResidualBloodAtStart>0?Mathf.Clamp01(ResidualBloodRemoved/ResidualBloodAtStart):1;
        public float PlacementSeconds=>Mathf.Max(0,firstApplicationTime);
        public float AccessSeconds=>packingAccessExcluded+pringleAccessExcluded;
        public bool Complete=>Step==DclPringleStep.Complete;
        public bool AnyHeld=>Packing.AnyHeld||Tool.AnyHeld;
        public bool MandatoryAccessMoving=>Anatomy.Moving;
        public string StatusKey {get;private set;}="pack_ready";
        public DclHemorrhageProcedure(DclScenarioController scenario,DclArt art)
        {
            owner=scenario;profile=owner.profile;
            try
            {
            Anatomy=new DclTraumaAnatomy(owner.cuttingSystem.humanModel,owner.Access,art,profile);
            Packing=new DclPackingSystem(owner.Access,Anatomy,art,profile,owner);Tool=new DclPringleTool(owner,Anatomy,art);
            Bleeding=new DclHemorrhage(owner.Reservoir,Anatomy,Packing,art,profile,owner.Access.Frame);
            }
            catch {Packing?.Dispose();Tool?.Dispose();Anatomy?.Dispose();throw;}
        }
        public void BeginPacking()
        {
            owner.Access.SetExposureWidth(0.17f);Anatomy.BeginPacking();Packing.ShowPacking();StatusKey="pack_ready";owner.Recorder.Log(DclPhase.Packing,"packing_started");
        }
        public void BeginPringle()
        {
            Step=DclPringleStep.Exposure;Anatomy.Request(0,true);Tool.Show();StatusKey="assistant_access";owner.Recorder.Log(DclPhase.Pringle,"pringle_started");
        }
        public void Tick(float dt)
        {
            bool packing=owner.Phase==DclPhase.Packing,pringle=owner.Phase==DclPhase.Pringle;
            if(packing&&dt>0)
            {
                int region=Packing.RequestedAccessRegion();if(region>=0&&region!=Anatomy.ActiveRegion){Anatomy.Request(region);owner.Recorder.Log(owner.Phase,"assistant_access",region.ToString());}
            }
            Anatomy.Tick(dt);
            Packing.Tick(dt,packing,pringle,owner.guidance&&!owner.Stopped,(action,target)=>owner.Recorder.Log(owner.Phase,action,target));
            Tool.Tick(dt,pringle,owner.guidance&&!owner.Stopped&&Step==DclPringleStep.LoadAndApply);
            if(owner.Stopped)dt=0;
            if(dt>0&&packing)
            {
                float budget=profile.assistantOpeningSeconds*3+Mathf.Max(profile.assistantOpeningSeconds,profile.omentumFadeSeconds);
                float exclude=Anatomy.Moving?Mathf.Min(dt,Mathf.Max(0,budget-packingAccessExcluded)):0;packingAccessExcluded+=exclude;PackingSeconds+=dt-exclude;
                StatusKey=Anatomy.Moving?"assistant_access":Packing.LastFeedback;
            }
            if(dt>0&&pringle)
            {
                float exclude=Anatomy.Moving?Mathf.Min(dt,Mathf.Max(0,profile.assistantOpeningSeconds-pringleAccessExcluded)):0;pringleAccessExcluded+=exclude;PringleSeconds+=dt-exclude;
                if(Step==DclPringleStep.Exposure&&Anatomy.ReadyForPlacement)SetStep(DclPringleStep.LoadAndApply);
                if(wasClosed&&!Tool.Closed&&Step<DclPringleStep.Remove)
                {owner.Recorder.Log(owner.Phase,"early_clamp_release");observed=0;SetStep(DclPringleStep.LoadAndApply);StatusKey="clamp_early";}
                if(Step==DclPringleStep.LoadAndApply&&Tool.Detached)
                {if(firstApplicationTime<0)firstApplicationTime=PringleSeconds;observed=0;SetStep(DclPringleStep.Observe);}
                if(Step==DclPringleStep.Observe&&Tool.Detached)
                {observed+=dt;if(observed>=profile.responseObservationSeconds){Packing.ShowCompression();SetStep(DclPringleStep.Compression);}}
                if(Step==DclPringleStep.Compression&&Packing.CompressionEffective&&Tool.Closed)SetStep(DclPringleStep.Remove);
                if(Step==DclPringleStep.Remove&&!Tool.Closed){stable=0;SetStep(DclPringleStep.Recheck);}
                if(Step==DclPringleStep.Recheck)
                {
                    bool valid=Packing.CompressionEffective&&Packing.Complete&&owner.Injuries.ControlAchieved&&!Tool.Closed&&Tool.Returned&&!Tool.AnyHeld&&!Packing.AnyHeld&&!owner.Tools.AnyHeld&&!owner.scalpel.IsHeld&&!owner.cuttingSystem.HasPendingWork;
                    stable=valid?stable+dt:0;
                    if(Tool.Closed)SetStep(DclPringleStep.Compression);
                    else if(!Packing.CompressionEffective)StatusKey="bleed_rebound";
                    else if(!Packing.Complete)StatusKey="restore_packing";
                    if(stable>=profile.releaseObservationSeconds)SetStep(DclPringleStep.ResidualEvacuation);
                }
                if(Step==DclPringleStep.ResidualEvacuation)
                {
                    ResidualBloodRemoved=Mathf.Max(0,owner.Reservoir.Removed-residualRemovalStart);
                    if(Tool.Closed)SetStep(DclPringleStep.Compression);
                    else if(!Packing.CompressionEffective||!Packing.Complete||!owner.Injuries.ControlAchieved)
                    {stable=0;SetStep(DclPringleStep.Recheck);}
                    else if(ResidualBloodRemoved>=ResidualBloodAtStart*ResidualDrainTarget&&Tool.Returned&&!Tool.AnyHeld&&!Packing.AnyHeld&&!owner.scalpel.IsHeld&&!owner.cuttingSystem.HasPendingWork)
                    {
                        AutoClearedBlood=owner.Reservoir.ClearRemaining();
                        SetStep(DclPringleStep.Complete);
                    }
                }
                wasClosed=Tool.Closed;
            }
            bool visible=owner.Phase==DclPhase.Evacuation||packing||pringle;
            Bleeding.Tick(dt,visible,owner.Phase==DclPhase.Evacuation,Tool.Closed);
        }
        void SetStep(DclPringleStep step)
        {
            Step=step;StatusKey=step==DclPringleStep.Observe?"bleed_reduced":step==DclPringleStep.Recheck?"recheck_flow":step==DclPringleStep.ResidualEvacuation?"residual_suction":step==DclPringleStep.Complete?"temporary_control":"clamp_load";
            if(step==DclPringleStep.ResidualEvacuation)
            {ResidualBloodAtStart=owner.Reservoir.Remaining;residualRemovalStart=owner.Reservoir.Removed;ResidualBloodRemoved=AutoClearedBlood=0;}
            owner.Recorder.Log(DclPhase.Pringle,"pringle_step",step.ToString());
        }
        public string ObjectiveKey=>Step==DclPringleStep.Exposure?"assistant_access":Step==DclPringleStep.LoadAndApply?"pringle_apply":Step==DclPringleStep.Observe?"pringle_observe":Step==DclPringleStep.Compression?"pringle_compress":Step==DclPringleStep.Remove?"pringle_remove":Step==DclPringleStep.Recheck?Packing.Complete?"pringle_recheck":"restore_packing":Step==DclPringleStep.ResidualEvacuation?"pringle_suction":"temporary_control";
        public void Capture(DclSessionReport report)
        {
            report.fourPhase=true;report.packingSeconds=PackingSeconds;report.pringleSeconds=PringleSeconds;report.clampPlacementSeconds=PlacementSeconds;report.occlusionSeconds=Tool.OcclusionSeconds;
            report.clampErrorMm=Tool.PositionErrorMm;report.clampAngleDegrees=Tool.AngleError;report.clampRejected=Tool.RejectedApplications;report.compressionEffective=Packing.CompressionEffective;report.clampReturned=Tool.Returned;
            report.padRecords=Packing.Evidence();report.bloodAdded=owner.Reservoir.Added;report.bloodRemoved=owner.Reservoir.Removed;report.bloodSpilled=owner.Reservoir.Spilled;report.bloodRemaining=owner.Reservoir.Remaining;
            report.residualBloodAtStart=ResidualBloodAtStart;report.residualBloodRemoved=ResidualBloodRemoved;report.autoClearedBlood=AutoClearedBlood;
            report.pediclePosition=owner.Access.Frame.InverseTransformPoint(Anatomy.Pedicle.position);report.pedicleRotation=Quaternion.Inverse(owner.Access.Frame.rotation)*Anatomy.Pedicle.rotation;
        }
        public void CapturePacking(DclSessionReport report)
        {
            Capture(report);report.packingCounts=(int[])Packing.Counts.Clone();report.packingQuality=Packing.Quality;
            report.packingScore=DclPackingEvaluator.Score(Packing.Quality,Packing.Counts,profile.padsPerQuadrant,profile.PackingTimeScore(PackingSeconds));
            report.packingComplete=true;owner.Recorder.Log(DclPhase.Packing,"packing_complete");
        }
        public void CaptureCompletion(DclSessionReport report)
        {Capture(report);report.pringleScore=70*Tool.Quality+0.3f*profile.PringleTimeScore(PlacementSeconds);report.pringleComplete=true;report.temporaryHemorrhageControl=true;}
        public void Reset(){Packing.Reset();Tool.Reset();Anatomy.Reset();Bleeding.Reset();PackingSeconds=PringleSeconds=stable=observed=packingAccessExcluded=pringleAccessExcluded=residualRemovalStart=ResidualBloodAtStart=ResidualBloodRemoved=AutoClearedBlood=0;firstApplicationTime=-1;wasClosed=false;Step=DclPringleStep.Exposure;StatusKey="pack_ready";}
        public void Suspend(){Packing.Suspend();Tool.Suspend();Anatomy.Suspend();Bleeding.Reset();}
        public void Resume(){Anatomy.Resume();Packing.Resume();Tool.Resume();}
        public void Recover(){Packing.Recover();Tool.Recover();}
        public void Dispose(){Packing.Dispose();Tool.Dispose();Anatomy.Dispose();Bleeding.Reset();}
    }
}

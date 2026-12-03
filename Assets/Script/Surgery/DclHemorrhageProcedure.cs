using System;
using UnityEngine;

namespace Surgery
{
    public enum DclPringleStep { Exposure, LoadAndApply, Observe, Compression, Remove, Recheck, ResidualEvacuation, Complete, RestoreOrgan, RemovalExposure }
    public sealed class DclHemorrhageProcedure
    {
        readonly DclScenarioController owner;
        readonly DclScenarioProfile profile;
        float observed,firstApplicationTime=-1;
        float packingAccessExcluded,pringleAccessExcluded;
        float residualRemovalStart;
        bool wasClosed,residualRestorePending;
        public bool WaitingForApplier {get;private set;}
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
            Step=DclPringleStep.Exposure;Tool.Show();StatusKey="assistant_access";owner.Recorder.Log(DclPhase.Pringle,"pringle_started");
        }
        public void Tick(float dt)
        {
            if(owner.FreeAssessment){owner.Assessment.Tick(dt);return;}
            bool packing=owner.Phase==DclPhase.Packing,pringle=owner.Phase==DclPhase.Pringle;
            if(packing&&dt>0)
            {
                int region=Packing.RequestedAccessRegion();if(region>=0&&region!=Anatomy.ActiveRegion){Anatomy.Request(region);owner.Recorder.Log(owner.Phase,"assistant_access",region.ToString());}
            }
            WaitingForApplier=false;
            float anatomyTime=dt;
            bool movingPringleOrgan=pringle&&(Step==DclPringleStep.Exposure||Step==DclPringleStep.RestoreOrgan||Step==DclPringleStep.RemovalExposure||residualRestorePending);
            if(movingPringleOrgan&&dt>0)
            {
                WaitingForApplier=!Tool.ClearOfOrganMotion;
                if(WaitingForApplier)anatomyTime=0;
                else Anatomy.Request(0,Step==DclPringleStep.Exposure||Step==DclPringleStep.RemovalExposure);
            }
            Anatomy.Tick(anatomyTime);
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
                float exclude=Anatomy.Moving&&!WaitingForApplier?Mathf.Min(dt,Mathf.Max(0,profile.assistantOpeningSeconds*4-pringleAccessExcluded)):0;pringleAccessExcluded+=exclude;PringleSeconds+=dt-exclude;
                if(Step==DclPringleStep.Exposure&&Anatomy.PringleExposed&&Anatomy.ReadyForPlacement&&!WaitingForApplier)SetStep(DclPringleStep.LoadAndApply);
                if(wasClosed&&!Tool.Closed&&(Step==DclPringleStep.RestoreOrgan||Step==DclPringleStep.Observe||Step==DclPringleStep.Compression))
                {owner.Recorder.Log(owner.Phase,"early_clamp_release");observed=0;SetStep(DclPringleStep.Exposure);StatusKey="clamp_early";}
                if(Step==DclPringleStep.LoadAndApply&&Tool.Detached)
                {if(firstApplicationTime<0)firstApplicationTime=PringleSeconds;observed=0;SetStep(DclPringleStep.RestoreOrgan);}
                if(Step==DclPringleStep.RestoreOrgan&&!Anatomy.PringleExposed&&Anatomy.ReadyForPlacement&&!WaitingForApplier)SetStep(DclPringleStep.Observe);
                if(Step==DclPringleStep.Observe&&Tool.Detached)
                {observed+=dt;if(observed>=profile.responseObservationSeconds){Packing.ShowCompression();SetStep(DclPringleStep.Compression);}}
                if(Step==DclPringleStep.Compression&&Packing.CompressionEffective&&Tool.Closed)SetStep(DclPringleStep.RemovalExposure);
                if(Step==DclPringleStep.RemovalExposure&&Anatomy.PringleExposed&&Anatomy.ReadyForPlacement&&!WaitingForApplier)SetStep(DclPringleStep.Remove);
                if((Step==DclPringleStep.Remove&&!Tool.Closed)||Step==DclPringleStep.Recheck)SetStep(DclPringleStep.ResidualEvacuation);
                if(Step==DclPringleStep.ResidualEvacuation)
                {
                    ResidualBloodRemoved=Mathf.Max(0,owner.Reservoir.Removed-residualRemovalStart);
                    if(Tool.Closed){residualRestorePending=false;SetStep(DclPringleStep.Compression);}
                    else if(ResidualBloodRemoved>=ResidualBloodAtStart*ResidualDrainTarget&&Tool.Returned&&!Tool.AnyHeld&&!Packing.AnyHeld&&!owner.scalpel.IsHeld&&!owner.cuttingSystem.HasPendingWork&&!residualRestorePending&&!Anatomy.Moving)
                    {
                        AutoClearedBlood=owner.Reservoir.ClearRemaining();
                        SetStep(DclPringleStep.Complete);
                    }
                }
                if(residualRestorePending&&!Anatomy.PringleExposed&&Anatomy.ReadyForPlacement&&!WaitingForApplier)residualRestorePending=false;
                if(movingPringleOrgan&&(WaitingForApplier||Anatomy.Moving))StatusKey=WaitingForApplier?"clear_applier":"assistant_access";
                wasClosed=Tool.Closed;
            }
            bool visible=owner.Phase==DclPhase.Evacuation||packing||pringle;
            Bleeding.Tick(dt,visible,owner.Phase==DclPhase.Evacuation,Tool.Closed);
        }
        public void AddAssessmentTime(float dt)
        {
            if(owner.Phase==DclPhase.Packing)PackingSeconds+=dt;
            if(owner.Phase==DclPhase.Pringle)PringleSeconds+=dt;
        }
        void SetStep(DclPringleStep step)
        {
            Step=step;StatusKey=step==DclPringleStep.Observe?"bleed_reduced":step==DclPringleStep.Recheck?"recheck_flow":step==DclPringleStep.ResidualEvacuation?"residual_suction":step==DclPringleStep.Complete?"temporary_control":"clamp_load";
            if(step==DclPringleStep.ResidualEvacuation)
            {ResidualBloodAtStart=owner.Reservoir.Remaining;residualRemovalStart=owner.Reservoir.Removed;ResidualBloodRemoved=AutoClearedBlood=0;residualRestorePending=true;}
            owner.Recorder.Log(DclPhase.Pringle,"pringle_step",step.ToString());
        }
        public string ObjectiveKey=>Step==DclPringleStep.ResidualEvacuation?"pringle_suction":WaitingForApplier?"clear_applier":Step==DclPringleStep.RestoreOrgan?"organ_restore":Step==DclPringleStep.Exposure||Step==DclPringleStep.RemovalExposure?"assistant_access":Step==DclPringleStep.LoadAndApply?"pringle_apply":Step==DclPringleStep.Observe?"pringle_observe":Step==DclPringleStep.Compression?"pringle_compress":Step==DclPringleStep.Remove?"pringle_remove":"temporary_control";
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
        public void Reset(){Packing.Reset();Tool.Reset();Anatomy.Reset();Bleeding.Reset();PackingSeconds=PringleSeconds=observed=packingAccessExcluded=pringleAccessExcluded=residualRemovalStart=ResidualBloodAtStart=ResidualBloodRemoved=AutoClearedBlood=0;firstApplicationTime=-1;wasClosed=residualRestorePending=WaitingForApplier=false;Step=DclPringleStep.Exposure;StatusKey="pack_ready";}
        public void Suspend(){Packing.Suspend();Tool.Suspend();Anatomy.Suspend();Bleeding.Reset();}
        public void Resume(){Anatomy.Resume();Packing.Resume();Tool.Resume();}
        public void Recover(){Packing.Recover();Tool.Recover();}
        public void Dispose(){Packing.Dispose();Tool.Dispose();Anatomy.Dispose();Bleeding.Reset();}
    }
}

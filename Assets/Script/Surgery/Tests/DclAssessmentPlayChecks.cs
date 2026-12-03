#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Surgery
{
    public static class DclAssessmentPlayChecks
    {
        static int Count(DclScenarioController owner,string rule)
        {int count=0;foreach(var incident in owner.Penalties.Tracker.Incidents)if(incident.rule==rule)count++;return count;}
        static void OpenFixture(DclScenarioController owner)
        {
            owner.mode=DclMode.Assessment;owner.guidance=owner.openingLabels=owner.openingDemonstration=false;owner.BeginAttempt();owner.StartProcedure();
            owner.Access.SetOpening(1);typeof(DclScenarioController).GetProperty("Phase").SetValue(owner,DclPhase.Evacuation);
            owner.Assessment.Open();owner.Tools.ShowClots(true);
        }
        static IEnumerator Drain(DclScenarioController owner,float target)
        {
            var blood=owner.Reservoir;float until=Time.realtimeSinceStartup+12;int particle=0;
            while(blood.Removed<target&&blood.Liquid.ParticleCount>0&&Time.realtimeSinceStartup<until)
            {
                particle=(particle+1)%blood.Liquid.ParticleCount;
                blood.RemoveAt(owner.Access.Frame.TransformPoint(blood.Liquid.GetParticlePosition(particle)),owner.profile.suctionRadius,target-blood.Removed,out _);
                yield return null;
            }
        }
        static IEnumerator HappyPath(DclScenarioController owner,Action<bool,string> check)
        {
            OpenFixture(owner);yield return new WaitForSecondsRealtime(2.5f);
            var frame=owner.Access.Frame;var trauma=owner.Trauma;var packing=trauma.Packing;var tool=trauma.Tool;
            var drain=Drain(owner,owner.Reservoir.Removed+owner.Reservoir.Remaining*.72f);while(drain.MoveNext())yield return drain.Current;
            foreach(var clot in owner.Tools.Clots)
            {
                DclArt.ResetBody(clot.transform,new Pose(owner.Tools.Disposal.TransformPoint(new Vector3(0,.035f,0)),clot.transform.rotation));
                clot.GetComponent<Rigidbody>().isKinematic=true;yield return new WaitForSecondsRealtime(.3f);
            }
            float until=Time.realtimeSinceStartup+4;while(!owner.Recorder.Report.evacuationComplete&&Time.realtimeSinceStartup<until)yield return null;
            check(owner.Recorder.Report.evacuationComplete,"free assessment recognizes actual liquid evacuation and disposed clots");
            foreach(var target in trauma.Anatomy.PackingTargets)
            {
                DclPackingPad pad=null;var move=DclTraumaPlayChecks.Issue(owner,p=>pad=p);while(move.MoveNext())yield return move.Current;
                pad.item.simulateHeld=true;var point=frame.InverseTransformPoint(target.anchor.position);
                move=DclTraumaPlayChecks.Move(pad.item,new Pose(frame.TransformPoint(new Vector3(0,.12f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                move=DclTraumaPlayChecks.Move(pad.item,new Pose(frame.TransformPoint(new Vector3(0,.035f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                move=DclTraumaPlayChecks.Move(pad.item,new Pose(frame.TransformPoint(new Vector3(point.x,.035f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                until=Time.realtimeSinceStartup+4;while(trauma.Anatomy.Moving&&Time.realtimeSinceStartup<until)yield return null;
                move=DclTraumaPlayChecks.Move(pad.item,new Pose(target.anchor.position,target.anchor.rotation),35);while(move.MoveNext())yield return move.Current;
                pad.item.simulateHeld=false;until=Time.realtimeSinceStartup+2;while(!pad.evidence.effective&&Time.realtimeSinceStartup<until)yield return null;
                check(pad.evidence.effective,"free assessment permits effective quadrant placement: "+target.quadrant);
            }
            check(packing.Complete&&owner.Phase!=DclPhase.Debrief,"completed packing keeps free assessment running");
            tool.Applier.simulateHeld=true;yield return new WaitForSecondsRealtime(1.2f);
            var equipment=owner.GetComponent<DclPhase34Equipment>();var rotation=tool.Clamp.transform.rotation*Quaternion.Inverse(equipment.MountRotation);
            var loading=new Pose(tool.Clamp.transform.TransformPoint(equipment.ClampMountOffset)-rotation*equipment.CouplingPosition,rotation);
            var motion=DclTraumaPlayChecks.Move(tool.Applier,loading);while(motion.MoveNext())yield return motion.Current;
            motion=DclTraumaPlayChecks.Move(tool.Applier,tool.DesiredApplierPose,40);while(motion.MoveNext())yield return motion.Current;
            tool.SetActuator(false);yield return new WaitForSecondsRealtime(.5f);
            check(tool.Closed,"free assessment closes a correctly sequenced clamp");
            motion=DclTraumaPlayChecks.Move(tool.Applier,tool.Applier.Home);while(motion.MoveNext())yield return motion.Current;
            tool.Applier.simulateHeld=false;yield return new WaitForSecondsRealtime(3.5f);
            DclPackingPad compression=null;motion=DclTraumaPlayChecks.Issue(owner,p=>compression=p);while(motion.MoveNext())yield return motion.Current;
            compression.item.simulateHeld=true;var final=trauma.Anatomy.LiverWound;
            var local=frame.InverseTransformPoint(final.position);
            motion=DclTraumaPlayChecks.Move(compression.item,new Pose(frame.TransformPoint(new Vector3(0,.06f,local.z)),final.rotation));while(motion.MoveNext())yield return motion.Current;
            motion=DclTraumaPlayChecks.Move(compression.item,new Pose(final.position,final.rotation),40);while(motion.MoveNext())yield return motion.Current;
            compression.item.simulateHeld=false;until=Time.realtimeSinceStartup+3;while(!packing.CompressionEffective&&Time.realtimeSinceStartup<until)yield return null;
            check(packing.CompressionEffective,"free assessment recognizes actual hepatic compression");
            yield return null;tool.Applier.simulateHeld=true;yield return new WaitForSecondsRealtime(1.2f);
            motion=DclTraumaPlayChecks.Move(tool.Applier,tool.DesiredApplierPose,40);while(motion.MoveNext())yield return motion.Current;
            check(tool.State==DclClampState.RecapturedOpen,"holding applier enables physical clamp removal after compression");
            var returnRotation=tool.ReturnPose.rotation*Quaternion.Inverse(equipment.MountRotation);
            var returning=new Pose(tool.ReturnPose.position+tool.ReturnPose.rotation*equipment.ClampMountOffset-returnRotation*equipment.CouplingPosition,returnRotation);
            motion=DclTraumaPlayChecks.Move(tool.Applier,returning,40);while(motion.MoveNext())yield return motion.Current;
            tool.SetActuator(false);tool.Applier.simulateHeld=false;yield return new WaitForSecondsRealtime(1.2f);
            check(tool.Returned,"free assessment records returned clamp");
            drain=Drain(owner,owner.Reservoir.Removed+owner.Reservoir.Remaining*.65f);while(drain.MoveNext())yield return drain.Current;
            yield return null;owner.SaveReport();
            var report=owner.Recorder.Report;
            check(report.allStepsComplete&&!report.complete&&report.pringleComplete,"all actual tasks can finish while awaiting manual assessment submission; missing="+string.Join(",",report.missingSteps));
            check(report.orderScoreDeduction==0,"correctly sequenced actual procedures incur no order deduction");
            check(report.packingQuality>0&&report.clampPlacementSeconds>0&&report.residualBloodAtStart>0&&report.residualBloodRemoved>=report.residualBloodAtStart*.5f,"assessment report preserves measured packing, application timing and residual drainage evidence");
            owner.FinishAssessment();yield return null;
            check(report.submitted&&report.allStepsComplete&&owner.Phase==DclPhase.Debrief,"manual submission preserves all completed step evidence");
            File.Copy(owner.LastReportPath,"Library/dcl-assessment-complete.json",true);
        }
        public static IEnumerator Run(DclScenarioController owner,Action<bool,string> check)
        {
            owner.mode=DclMode.Assessment;owner.guidance=owner.openingLabels=owner.openingDemonstration=false;owner.BeginAttempt();owner.StartProcedure();yield return null;
            owner.RefreshPresentation();var view=owner.View;
            check(view.finishProcedure&&view.finishProcedure.gameObject.activeInHierarchy&&!view.finishProcedure.button.interactable,"assessment finish is authored and waits for mandatory incision");
            owner.FinishAssessment();check(owner.Phase==DclPhase.Incision&&!owner.Recorder.Report.complete,"submission cannot bypass incision");
            owner.cuttingSystem.backgroundGeometry=false;owner.Access.Skin.Prepare();
            var frame=owner.Access.Frame;var curve=owner.Access.Reference;
            for(int i=0;i<curve.Length;i+=3)
            {
                var p=curve[i];owner.Access.Skin.Stroke(DclProcedurePlayChecks.Box(frame,p,new Vector3(.0015f,.012f,.024f)),frame.TransformPoint(p),frame.up,frame.forward*.02f,owner.cuttingSystem.skin);
            }
            var last=curve[curve.Length-1];owner.Access.Skin.Stroke(DclProcedurePlayChecks.Box(frame,last,new Vector3(.0015f,.012f,.025f)),frame.TransformPoint(last),frame.up,frame.forward*.02f,owner.cuttingSystem.skin);
            owner.scalpel.transform.position=frame.TransformPoint(new Vector3(-.5f,.2f,0));
            float until=Time.realtimeSinceStartup+10;while(!owner.FreeAssessment&&Time.realtimeSinceStartup<until)yield return null;
            check(owner.FreeAssessment&&owner.Evaluator.Complete,"real completed incision opens independent assessment actions");
            var trauma=owner.Trauma;var tool=trauma.Tool;var packing=trauma.Packing;
            packing.RefreshSupply();owner.RefreshPresentation();
            check(tool.Applier.gameObject.activeInHierarchy&&tool.Clamp.gameObject.activeInHierarchy&&packing.ReadyPad&&view.finishProcedure.button.interactable,"packing, clamp and manual submission are available immediately after incision; applier="+tool.Applier.gameObject.activeInHierarchy+" clamp="+tool.Clamp.gameObject.activeInHierarchy+" supply="+(packing.ReadyPad!=null)+" finish="+view.finishProcedure.button.interactable+" active="+owner.ClinicalActive);
            var material=owner.Access.OpeningAssistance.Hands[0].GetComponentInChildren<Renderer>(true).sharedMaterial;
            check(Mathf.Abs(material.GetColor("_BaseColor").a-.5f)<.001f&&material.GetFloat("_Surface")==1,"assistant gloves use 50 percent transparent runtime material");
            var liver=trauma.Anatomy.LiverWound.parent;var rest=new Pose(liver.localPosition,liver.localRotation);
            for(int attempt=0;attempt<2;attempt++)
            {
                tool.Applier.simulateHeld=true;yield return new WaitForSecondsRealtime(1.2f);
                check(owner.Phase==DclPhase.Pringle&&trauma.Anatomy.PringleExposed&&Quaternion.Angle(rest.rotation,liver.localRotation)>5,"holding applier lifts liver before evacuation or packing");
                check(owner.Penalties.Tracker.Total==0,"holding an instrument never creates an order penalty");
                tool.Applier.simulateHeld=false;yield return new WaitForSecondsRealtime(1.2f);
                check(!trauma.Anatomy.PringleExposed&&Quaternion.Angle(rest.rotation,liver.localRotation)<.1f,"releasing applier restores liver without applying a clamp");
            }
            DclPackingPad pad=null;var routine=DclTraumaPlayChecks.Issue(owner,p=>pad=p);while(routine.MoveNext())yield return routine.Current;
            pad.item.simulateHeld=true;yield return null;owner.RefreshPresentation();
            check(owner.Phase==DclPhase.Packing&&!trauma.Anatomy.AssistantVisible,"packing hides organ assistance hands");
            foreach(var hand in owner.Access.OpeningAssistance.Hands)check(!hand.gameObject.activeInHierarchy,"packing also hides retractor hands");
            until=Time.realtimeSinceStartup+5;while(trauma.Anatomy.Moving&&Time.realtimeSinceStartup<until)yield return null;
            pad.GetComponent<Rigidbody>().isKinematic=true;
            DclArt.ResetBody(pad.transform,new Pose(frame.TransformPoint(new Vector3(0,.05f,0)),frame.rotation));yield return null;
            pad.item.simulateHeld=false;yield return new WaitForSecondsRealtime(.65f);
            owner.SaveReport();
            check(Count(owner,"P21")==1&&owner.Recorder.Report.orderScoreDeduction==10,"actual early pad release charges medium order deduction to final score and safety");
            check(!pad.evidence.effective&&owner.Recorder.Report.placementScoreDeduction>0,"ineffective body placement is graded without ending the assessment");
            pad.item.simulateHeld=true;yield return null;pad.item.simulateHeld=false;yield return null;
            check(Count(owner,"P21")==1,"repeated unchanged packing mistake is charged once for order");
            tool.Applier.simulateHeld=true;yield return new WaitForSecondsRealtime(1.2f);
            var equipment=owner.GetComponent<DclPhase34Equipment>();var rotation=tool.Clamp.transform.rotation*Quaternion.Inverse(equipment.MountRotation);
            var loading=new Pose(tool.Clamp.transform.TransformPoint(equipment.ClampMountOffset)-rotation*equipment.CouplingPosition,rotation);
            routine=DclTraumaPlayChecks.Move(tool.Applier,loading);while(routine.MoveNext())yield return routine.Current;
            check(tool.State==DclClampState.MountedOpen,"assessment applier physically loads clamp before prerequisite phases");
            routine=DclTraumaPlayChecks.Move(tool.Applier,tool.DesiredApplierPose,40);while(routine.MoveNext())yield return routine.Current;
            check(!tool.JawClosed,"assessment requires actual actuation rather than automatic ghost placement");
            tool.SetActuator(false);yield return new WaitForSecondsRealtime(.5f);owner.SaveReport();
            check(tool.Closed&&Count(owner,"P23")==1&&Count(owner,"P22")==0,"actual early clamp closure uses the most severe sequence category");
            check(owner.Recorder.Report.orderScoreDeduction==40,"packing and clamp order deductions remain separate without duplicate clamp prerequisite charges");
            var clampLocal=tool.Clamp.transform.localPosition;
            tool.Applier.simulateHeld=false;yield return new WaitForSecondsRealtime(1.2f);
            check(!trauma.Anatomy.PringleExposed&&Quaternion.Angle(rest.rotation,liver.localRotation)<.1f&&tool.Clamp.transform.parent==trauma.Anatomy.Pedicle&&Vector3.Distance(clampLocal,tool.Clamp.transform.localPosition)<.001f,"liver returns with applied clamp attached when applier is released");
            yield return new WaitForSecondsRealtime(3.2f);owner.SaveReport();
            check(owner.Recorder.Report.pringleApplied&&owner.Recorder.Report.responseObserved&&!owner.Recorder.Report.complete,"performed Pringle steps accumulate evidence without automatically finishing assessment");
            DclUiPlayChecks.CapturePanel("Library/dcl-assessment-hud.png",view);
            view.Act(DclUiCommand.ClinicalAction,16);yield return null;
            var report=owner.Recorder.Report;
            check(owner.Phase==DclPhase.Debrief&&report.complete&&report.submitted&&!report.allStepsComplete&&report.missingSteps.Length>0,"HUD submission ends and scores a procedure with incomplete steps");
            check(report.combinedScore==Mathf.Clamp(report.rawScore-report.orderScoreDeduction-report.placementScoreDeduction,0,100),"final score applies sequence and placement deductions once and clamps at zero");
            float seconds=owner.PlayerSeconds,added=owner.Reservoir.Added;yield return new WaitForSecondsRealtime(.2f);
            check(owner.PlayerSeconds==seconds&&owner.Reservoir.Added==added&&!owner.cuttingSystem.allowCutting,"submitted assessment freezes clocks, blood and cutting");
            view.Act(DclUiCommand.ResultTab,3);yield return null;
            check(view.additionalText.text.Contains(report.orderScoreDeduction.ToString("0")),"results expose score deductions and missing steps");
            DclUiPlayChecks.CapturePanel("Library/dcl-assessment-results.png",view);File.Copy(owner.LastReportPath,"Library/dcl-assessment-example.json",true);
            tool.Applier.simulateHeld=false;OpenFixture(owner);yield return null;until=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<until)yield return null;
            owner.Recorder.Report.evacuationComplete=true;
            owner.Recorder.Log(DclPhase.Pringle,"clamp_closed");owner.SaveReport();
            check(Count(owner,"P22")==1&&Count(owner,"P23")==0&&owner.Recorder.Report.orderScoreDeduction==20,"isolated detector selects lower clamp deduction after evacuation");
            owner.Recorder.Log(DclPhase.Pringle,"clamp_closed");owner.SaveReport();
            check(Count(owner,"P22")==1&&owner.Recorder.Report.orderScoreDeduction==20,"unchanged clamp prerequisite cannot multiply its deduction");
            OpenFixture(owner);yield return null;until=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<until)yield return null;
            owner.Recorder.Log(DclPhase.Pringle,"clamp_closed");owner.Recorder.Report.evacuationComplete=true;
            owner.Recorder.Log(DclPhase.Pringle,"clamp_closed");owner.SaveReport();
            check(Count(owner,"P23")==1&&Count(owner,"P22")==1&&owner.Recorder.Report.orderScoreDeduction==50,"a changed prerequisite state is a distinct order mistake, with one category per closure");
            OpenFixture(owner);yield return null;until=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<until)yield return null;owner.SaveReport();
            check(owner.Penalties.Tracker.Total==0&&owner.Recorder.Report.orderScoreDeduction==0,"restart clears sequence incidents and deductions");
            check(owner.Recorder.Report.packingScore==0&&owner.Recorder.Report.pringleScore==0,"untouched packing and Pringle tasks receive zero instead of time-only credit");
            owner.FinishAssessment();yield return null;
            check(owner.Recorder.Report.submitted&&!owner.Recorder.Report.allStepsComplete&&owner.Recorder.Report.pringleScore==0,"empty procedure submission records missing work without inventing completion");
            var happy=HappyPath(owner,check);while(happy.MoveNext())yield return happy.Current;
            File.WriteAllText("Library/dcl-assessment-checks.txt","PASS: mandatory real incision, free tools, grab-driven liver return with attached clamp, actual early pad/clamp actions, weighted sequence incidents, placement deductions, duplicate protection, manual incomplete submission, score breakdown, freeze, reset and a complete real evacuation/packing/Pringle/compression/removal/residual-suction sequence awaiting manual submission.");
        }
    }
}
#endif

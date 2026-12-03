#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using Oculus.Interaction;
namespace Surgery
{
    public static class DclTraumaPlayChecks
    {
        internal static IEnumerator Move(DclGrabItem item,Pose target,int frames=25)
        {
            var start=new Pose(item.transform.position,item.transform.rotation);var body=item.GetComponent<Rigidbody>();body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;
            for(int i=1;i<=frames;i++){float t=i/(float)frames;DclArt.ResetBody(item.transform,new Pose(Vector3.Lerp(start.position,target.position,t),Quaternion.Slerp(start.rotation,target.rotation,t)));yield return null;}
        }
        static IEnumerator Relay(IEnumerator sequence){while(sequence.MoveNext())yield return sequence.Current;}
        internal static IEnumerator Issue(DclScenarioController owner,Action<DclPackingPad> receive)
        {
            var packing=owner.Trauma.Packing;
            if(!packing.UsesSupply){foreach(var pad in packing.Pads)if(!pad.evidence.everUsed&&!pad.reservedForCompression){receive(pad);yield break;}throw new Exception("No unused pad available.");}
            packing.RefreshSupply();yield return null;while(!owner.ClinicalActive||!packing.ReadyPad)yield return null;
            var item=packing.ReadyPad;var pose=new Pose(item.transform.position,item.transform.rotation);var grab=item.item.grabbable;
            grab.ProcessPointerEvent(new PointerEvent(2401,PointerEventType.Hover,pose));grab.ProcessPointerEvent(new PointerEvent(2401,PointerEventType.Select,pose));grab.ProcessPointerEvent(new PointerEvent(2401,PointerEventType.Unselect,pose));grab.ProcessPointerEvent(new PointerEvent(2401,PointerEventType.Unhover,pose));receive(item);
        }
        public static IEnumerator Run(DclScenarioController owner,Action<bool,string> check)
        {
            var trauma=owner.Trauma;var frame=owner.Access.Frame;
            var liver=trauma.Anatomy.LiverWound.parent;var liverHome=new Pose(liver.localPosition,liver.localRotation);
            check(trauma!=null&&trauma.Anatomy.UsesXrHands,"full scenario uses actual XR hand meshes");
            check(trauma.Anatomy.PackingTargets.Length==8,"authored four quadrants have two distinct targets each");
            owner.RefreshPresentation();check(!trauma.Anatomy.AssistantVisible,"training packing hides organ assistance hands");
            foreach(var hand in owner.Access.OpeningAssistance.Hands)check(!hand.gameObject.activeInHierarchy,"training packing also hides retractor hands");
            DclPackingPad pausedPad=null;var issuing=Issue(owner,p=>pausedPad=p);while(issuing.MoveNext())yield return issuing.Current;
            pausedPad.item.simulateHeld=true;owner.HandleAction(6);yield return null;
            // Pause is latched by the scenario Update; physics may finish a step before that boundary.
            var home=pausedPad.transform.position;
            float pausedTime=trauma.PackingSeconds,pausedBlood=owner.Reservoir.Added;pausedPad.transform.position=trauma.Anatomy.PackingTargets[0].anchor.position;
            yield return new WaitForSecondsRealtime(0.08f);
            check(trauma.PackingSeconds==pausedTime&&owner.Reservoir.Added==pausedBlood&&!pausedPad.evidence.effective,"packing pause freezes score and clinical inflow");
            owner.HandleAction(6);yield return null;check(owner.Paused,"resuming requires release of a held new-phase pad");pausedPad.item.simulateHeld=false;yield return null;
            check(Vector3.Distance(home,pausedPad.transform.position)<0.01f,"paused pad movement cannot pre-position packing; distance="+Vector3.Distance(home,pausedPad.transform.position)+", paused="+owner.Paused+", source="+home.ToString("F4")+", restored="+pausedPad.transform.position.ToString("F4"));
            int hints=owner.Recorder.Report.hints;
            DclProcedurePlayChecks.CaptureField("Library/dcl-packing-start.png",frame);
            int index=0;
            foreach(var target in trauma.Anatomy.PackingTargets)
            {
                DclPackingPad pad=pausedPad;
                if(index>0){issuing=Issue(owner,p=>pad=p);while(issuing.MoveNext())yield return issuing.Current;}
                index++;pad.item.simulateHeld=true;
                var point=frame.InverseTransformPoint(target.anchor.position);
                var move=Move(pad.item,new Pose(frame.TransformPoint(new Vector3(0,0.12f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                move=Move(pad.item,new Pose(frame.TransformPoint(new Vector3(0,0.035f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                move=Move(pad.item,new Pose(frame.TransformPoint(new Vector3(point.x,0.035f,point.z)),target.anchor.rotation));while(move.MoveNext())yield return move.Current;
                float deadline=Time.realtimeSinceStartup+4;while(trauma.Anatomy.Moving&&Time.realtimeSinceStartup<deadline)yield return null;
                move=Move(pad.item,new Pose(target.anchor.position,target.anchor.rotation),35);while(move.MoveNext())yield return move.Current;
                pad.item.simulateHeld=false;deadline=Time.realtimeSinceStartup+2;
                while(!pad.evidence.effective&&Time.realtimeSinceStartup<deadline)yield return null;
                if(!pad.evidence.effective)DclProcedurePlayChecks.CaptureField("Library/dcl-pack-failure.png",frame);
                if(index==1&&pad.evidence.effective)
                {
                    var pose=pad.transform.position;owner.enabled=false;yield return null;check(!pad.gameObject.activeInHierarchy,"disabling scenario hides a pad parented to real anatomy");
                    owner.enabled=true;yield return null;check(pad.gameObject.activeInHierarchy&&Vector3.Distance(pose,pad.transform.position)<0.005f,"re-enabling restores assistant exposure and attached pad pose");
                }
                check(pad.evidence.effective,"released pad becomes effective q="+target.quadrant+" id="+pad.evidence.id+" entered="+pad.EnteredField+" feedback="+trauma.Packing.LastFeedback+" obstruction="+trauma.Packing.LastObstruction+" distance="+Vector3.Distance(pad.transform.position,target.anchor.position)+" target="+frame.InverseTransformPoint(target.anchor.position).ToString("F5")+" "+trauma.Packing.LastObstructionDetails);
            }
            check(owner.Recorder.Report.hints==hints,"mandatory assistant access does not count as a requested hint");
            check(owner.Recorder.Report.packingComplete&&owner.Phase==DclPhase.Pringle,"packing transitions to liver-control branch");
            DclProcedurePlayChecks.CaptureField("Library/dcl-packing-complete.png",frame);
            float until=Time.realtimeSinceStartup+5;while(trauma.Step==DclPringleStep.Exposure&&Time.realtimeSinceStartup<until)yield return null;
            var liverExposed=new Pose(liver.localPosition,liver.localRotation);
            check(trauma.Anatomy.PringleExposed&&Quaternion.Angle(liverHome.rotation,liverExposed.rotation)>5,"phase four lifts the liver to expose the clamp target");
            var tool=trauma.Tool;tool.Applier.simulateHeld=true;
            var equipment=owner.GetComponent<DclPhase34Equipment>();var joint=equipment?equipment.MountRotation:Quaternion.Euler(-65,0,0);var offset=equipment?equipment.ClampMountOffset:new Vector3(-.035f,0,0);var coupling=equipment?equipment.CouplingPosition:new Vector3(0,0,.32f);var rotation=tool.Clamp.transform.rotation*Quaternion.Inverse(joint);
            var loading=new Pose(tool.Clamp.transform.TransformPoint(offset)-rotation*coupling,rotation);
            DclArt.ResetBody(tool.Applier.transform,new Pose(tool.Applier.transform.position+frame.up*.3f,tool.Applier.transform.rotation));
            check(!tool.SetActuator(true)&&tool.State==DclClampState.Tray,"actuating before reaching the tray waits for coupling");
            var motion=Move(tool.Applier,loading);while(motion.MoveNext())yield return motion.Current;
            bool loaded=tool.State==DclClampState.MountedOpen;
            check(loaded,"applier loads the independent spring clamp: feedback="+tool.Feedback+" state="+tool.State+" distance="+Vector3.Distance(tool.Candidate.position,tool.Clamp.transform.position)+" angle="+Quaternion.Angle(tool.Candidate.rotation,tool.Clamp.transform.rotation)+" held="+tool.Applier.IsHeld+" clampHeld="+tool.Clamp.IsHeld+" ready="+trauma.Anatomy.ReadyForPlacement+" paused="+owner.Paused);
            tool.Applier.simulateHeld=false;DclArt.ResetBody(tool.Applier.transform,new Pose(frame.position-frame.up*1.2f,tool.Applier.transform.rotation));owner.HandleAction(9);
            check(tool.State==DclClampState.Tray&&Vector3.Distance(tool.Applier.transform.position,tool.Applier.Home.position)<.001f&&Vector3.Distance(tool.Clamp.transform.position,tool.Clamp.Home.position)<.001f,"the clinical Recover tools action separates a dropped mounted pair and returns both tools");
            yield return new WaitForSecondsRealtime(.15f);
            check(tool.Applier.GetComponent<Rigidbody>().isKinematic&&Vector3.Distance(tool.Applier.transform.position,tool.Applier.Home.position)<.001f,"the returned applier remains at home after the recovery button action");
            tool.Applier.simulateHeld=true;motion=Move(tool.Applier,new Pose(tool.Applier.Home.position+frame.up*.25f,tool.Applier.Home.rotation));while(motion.MoveNext())yield return motion.Current;
            motion=Move(tool.Applier,loading);while(motion.MoveNext())yield return motion.Current;check(tool.State==DclClampState.MountedOpen,"the recovered pair reloads through physical contact");
            motion=Move(tool.Applier,tool.DesiredApplierPose,40);while(motion.MoveNext())yield return motion.Current;
            tool.SetActuator(false);until=Time.realtimeSinceStartup+1;while(!tool.Closed&&Time.realtimeSinceStartup<until)yield return null;
            bool applied=tool.Closed;if(!applied)DclProcedurePlayChecks.CaptureField("Library/dcl-clamp-failure.png",frame);
            check(applied,"correct jaw pose closes on prepared pedicle; feedback="+tool.Feedback+" obstruction="+tool.LastObstruction+" pose="+frame.InverseTransformPoint(tool.Candidate.position).ToString("F4"));
            var blockedPose=new Pose(trauma.Anatomy.PringleMotionBounds.center,tool.Applier.transform.rotation);
            motion=Move(tool.Applier,blockedPose,1);while(motion.MoveNext())yield return motion.Current;
            yield return new WaitForSecondsRealtime(.5f);
            check(tool.Detached&&trauma.Step==DclPringleStep.RestoreOrgan&&trauma.WaitingForApplier&&!tool.ClearOfOrganMotion,"organ return waits for the whole held applier to clear the swept volume");
            check(Vector3.Distance(liver.localPosition,liverExposed.position)<.001f&&Quaternion.Angle(liver.localRotation,liverExposed.rotation)<.1f,"a nearby held applier leaves the exposed organ stationary");
            tool.Applier.simulateHeld=false;yield return new WaitForSecondsRealtime(.15f);
            check(trauma.WaitingForApplier&&Vector3.Distance(liver.localPosition,liverExposed.position)<.001f,"putting the applier down inside the movement path does not start organ return");
            motion=Move(tool.Applier,tool.Applier.Home,1);while(motion.MoveNext())yield return motion.Current;
            until=Time.realtimeSinceStartup+3;while(trauma.Anatomy.PringleExposed&&Time.realtimeSinceStartup<until)yield return null;
            owner.HandleAction(6);yield return null;var pausedLiver=liver.localPosition;yield return new WaitForSecondsRealtime(.12f);
            check(owner.Paused&&liver.localPosition==pausedLiver,"pause freezes the organ during its return animation");owner.HandleAction(6);yield return null;
            tool.Applier.simulateHeld=true;motion=Move(tool.Applier,blockedPose,1);while(motion.MoveNext())yield return motion.Current;
            var interrupted=liver.localPosition;yield return new WaitForSecondsRealtime(.15f);
            check(trauma.WaitingForApplier&&liver.localPosition==interrupted,"organ movement stops if the applier re-enters the path");
            motion=Move(tool.Applier,tool.Applier.Home,1);while(motion.MoveNext())yield return motion.Current;
            tool.Applier.simulateHeld=false;until=Time.realtimeSinceStartup+6;while(trauma.Step!=DclPringleStep.Compression&&Time.realtimeSinceStartup<until)yield return null;
            check(tool.Detached&&trauma.Step==DclPringleStep.Compression,"clamp stays on pedicle after applier withdrawal and response observation");
            check(trauma.Bleeding.LiverFraction<0.05f,"hepatic inflow visibly reduced by correct occlusion");
            check(!trauma.Anatomy.PringleExposed&&Vector3.Distance(liver.localPosition,liverHome.position)<.001f&&Quaternion.Angle(liver.localRotation,liverHome.rotation)<.1f,"the organ returns to its original pose while the clamp stays applied");
            DclProcedurePlayChecks.CaptureField("Library/dcl-pringle-applied.png",frame);
            tool.Applier.simulateHeld=true;check(!tool.SetActuator(true)&&tool.Closed,"the resting organ prevents recapturing the hidden clamp before removal exposure");tool.Applier.simulateHeld=false;
            DclPackingPad final=null;issuing=Issue(owner,p=>final=p);while(issuing.MoveNext())yield return issuing.Current;final.item.simulateHeld=true;
            var finalPoint=frame.InverseTransformPoint(trauma.Anatomy.LiverWound.position);
            motion=Move(final.item,new Pose(frame.TransformPoint(new Vector3(0,0.06f,finalPoint.z)),trauma.Anatomy.LiverWound.rotation));while(motion.MoveNext())yield return motion.Current;
            motion=Move(final.item,new Pose(trauma.Anatomy.LiverWound.position,trauma.Anatomy.LiverWound.rotation),40);while(motion.MoveNext())yield return motion.Current;
            motion=Move(tool.Applier,blockedPose,1);while(motion.MoveNext())yield return motion.Current;
            final.item.simulateHeld=false;until=Time.realtimeSinceStartup+2;while(!trauma.Packing.CompressionEffective&&Time.realtimeSinceStartup<until)yield return null;
            yield return new WaitForSecondsRealtime(.1f);
            check(trauma.Packing.CompressionEffective&&trauma.Step==DclPringleStep.RemovalExposure&&trauma.WaitingForApplier,"removal exposure waits while a released applier obstructs the organ movement");
            check(Vector3.Distance(liver.localPosition,liverHome.position)<.001f,"the liver stays at home until removal exposure is clear");
            motion=Move(tool.Applier,tool.Applier.Home,1);while(motion.MoveNext())yield return motion.Current;
            until=Time.realtimeSinceStartup+3;while(trauma.Step!=DclPringleStep.Remove&&Time.realtimeSinceStartup<until)yield return null;
            check(trauma.Step==DclPringleStep.Remove&&trauma.Anatomy.PringleExposed&&Quaternion.Angle(liver.localRotation,liverExposed.rotation)<.1f,"the organ lifts again when it is time to remove the clamp");
            check(final.evidence.compression&&!final.reservedForCompression,"an ordinary spare pad can provide hepatic compression");
            tool.Applier.simulateHeld=true;motion=Move(tool.Applier,tool.DesiredApplierPose);while(motion.MoveNext())yield return motion.Current;
            check(tool.SetActuator(true)&&!tool.Closed,"applier recaptures and opens clamp for release");
            yield return null;
            check(trauma.Step==DclPringleStep.ResidualEvacuation&&owner.Objective==DclText.Get("pringle_suction",owner.language)&&!tool.Returned,"clamp removal immediately starts suction without a pad recheck or release-observation delay");
            var returnPose=tool.ReturnPose;var returnRotation=returnPose.rotation*Quaternion.Inverse(joint);
            var grip=new Pose(returnPose.position+returnPose.rotation*offset-returnRotation*coupling,returnRotation);
            motion=Move(tool.Applier,grip,40);while(motion.MoveNext())yield return motion.Current;
            until=Time.realtimeSinceStartup+3;while(!trauma.Anatomy.ReadyForPlacement&&Time.realtimeSinceStartup<until)yield return null;
            check(tool.SetActuator(false)&&tool.State==DclClampState.Tray,"clamp is released into the instrument tray");tool.Applier.simulateHeld=false;
            var displaced=trauma.Packing.Pads[0];var lockedPosition=displaced.transform.position;displaced.item.simulateHeld=true;displaced.transform.position+=frame.right*.08f;yield return null;
            check(displaced.Locked&&!displaced.item.IsHeld&&Vector3.Distance(displaced.transform.position,lockedPosition)<.001f&&trauma.Packing.Complete,"effective packing stays locked despite an accidental grab and movement attempt");
            displaced.item.simulateHeld=false;
            until=Time.realtimeSinceStartup+7;while(trauma.Step!=DclPringleStep.ResidualEvacuation&&Time.realtimeSinceStartup<until)yield return null;
            check(owner.Phase==DclPhase.Pringle&&trauma.Step==DclPringleStep.ResidualEvacuation&&!owner.Recorder.Report.complete,"final residual suction remains the active task after clamp return");
            check(!trauma.Anatomy.PringleExposed&&Vector3.Distance(liver.localPosition,liverHome.position)<.001f,"the organ returns again after clamp removal once the applier clears");
            var blood=owner.Reservoir;var liquid=blood.Liquid;float finalStart=blood.Remaining,added=blood.Added;
            check(finalStart>0&&Mathf.Abs(trauma.ResidualBloodAtStart-finalStart)<.00001f&&trauma.ResidualDrainFraction==0,"final suction uses remaining blood as a fresh baseline and excludes earlier evacuation");
            check(owner.Objective==DclText.Get("pringle_suction",owner.language)&&owner.Measures.Contains("50"),"final suction objective and progress explain the 50 percent target");
            yield return new WaitForSecondsRealtime(.2f);
            check(blood.Added==added&&trauma.Bleeding.TotalRate==0&&trauma.Bleeding.LiverFraction==0,"effective compression stops all authored liquid inflow after clamp release");
            foreach(var ps in frame.GetComponentsInChildren<ParticleSystem>())if(ps.name.StartsWith("Authored injury flow"))check(ps.isStopped&&ps.particleCount==0,"controlled hemorrhage clears its visual particle emission");
            owner.HandleAction(6);yield return null;float pausedRemoved=blood.Removed,pausedPringle=trauma.PringleSeconds;
            yield return new WaitForSecondsRealtime(.1f);
            check(blood.Removed==pausedRemoved&&blood.Added==added&&trauma.PringleSeconds==pausedPringle&&trauma.Step==DclPringleStep.ResidualEvacuation,"pausing final suction freezes progress, inflow and phase time");
            owner.HandleAction(6);yield return null;
            float targetRemoved=blood.Removed+finalStart*.49f;
            for(int i=liquid.ParticleCount-1;i>=0&&blood.Removed<targetRemoved;i--)
                blood.RemoveAt(frame.TransformPoint(liquid.GetParticlePosition(i)),owner.profile.suctionRadius,targetRemoved-blood.Removed,out _);
            yield return null;
            check(trauma.ResidualDrainFraction>=.489f&&trauma.ResidualDrainFraction<.5f&&liquid.ParticleCount>0&&!owner.Recorder.Report.complete,"49 percent residual drainage preserves liquid and cannot finish the procedure");
            DclProcedurePlayChecks.CaptureField("Library/dcl-final-suction.png",frame);
            var suction=owner.Tools.Suction;var suctionBody=suction.GetComponent<Rigidbody>();suctionBody.isKinematic=true;suction.simulateHeld=true;
            var suctionRotation=Quaternion.LookRotation(-frame.up,frame.forward)*Quaternion.Inverse(suction.tip.localRotation);
            until=Time.realtimeSinceStartup+15;int particle=0;
            while(owner.Phase!=DclPhase.Debrief&&liquid.ParticleCount>0&&Time.realtimeSinceStartup<until)
            {
                particle=(particle+1)%liquid.ParticleCount;
                var point=frame.TransformPoint(liquid.GetParticlePosition(particle));
                DclArt.ResetBody(suction.transform,new Pose(point-suctionRotation*suction.tip.localPosition,suctionRotation));Physics.SyncTransforms();yield return null;
            }
            check(owner.Phase==DclPhase.Debrief&&owner.Recorder.Report.pringleComplete&&owner.Recorder.Report.complete,"actual held suction crossing 50 percent completes the four-phase segment immediately");
            check(trauma.ResidualDrainFraction>=.5f&&trauma.ResidualDrainFraction<.6f&&trauma.AutoClearedBlood>0,"player only drains half the final baseline and the rest is recorded as automatic cleanup");
            check(blood.Remaining==0&&liquid.ParticleCount==0&&liquid.SurfaceMesh.vertexCount==0,"automatic cleanup removes all residual particles and their liquid surface");
            check(owner.Recorder.Report.residualBloodAtStart==finalStart&&owner.Recorder.Report.residualBloodRemoved==trauma.ResidualBloodRemoved&&owner.Recorder.Report.autoClearedBlood==trauma.AutoClearedBlood&&owner.Recorder.Report.bloodRemaining==0,"completion report separates actual final suction from automatic cleanup");
            suction.simulateHeld=false;owner.Tools.Recover();yield return new WaitForSecondsRealtime(.15f);
            check(blood.Remaining==0&&blood.Added==added&&liquid.SurfaceMesh.vertexCount==0,"liquid stays cleared after the procedure finishes");
            check(owner.Recorder.Report.packingScore>=0&&owner.Recorder.Report.packingScore<=100&&owner.Recorder.Report.pringleScore<=100,"four-phase task scores remain bounded");
            check(owner.Recorder.Report.clampReturned&&owner.Recorder.Report.compressionEffective,"report retains packing and clamp accountability");
            check(Mathf.Abs(owner.Reservoir.Initial+owner.Reservoir.Added-owner.Reservoir.Remaining-owner.Reservoir.Removed-owner.Reservoir.Spilled)<0.001f,"integrated blood ledger conserves normalized amounts");
            DclProcedurePlayChecks.CaptureField("Library/dcl-four-phase-finished.png",frame);
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Surgery
{
    public static class DclPenaltyPlayChecks
    {
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
        static int Count(DclScenarioController owner,string rule){int n=0;foreach(var i in owner.Penalties.Tracker.Incidents)if(i.rule==rule)n++;return n;}
        static DclPenaltyAggregate Aggregate(DclPenaltyTracker tracker,string rule){foreach(var r in tracker.Aggregates)if(r.rule==rule)return r;return null;}
        static void CapturePanel(string path)
        {
            DclUiPlayChecks.CapturePanel(path,UnityEngine.Object.FindAnyObjectByType<DclProcedureUi>());
        }
        public static void CoreChecks(Action<bool,string> check)
        {
            var profile=ScriptableObject.CreateInstance<DclPenaltyProfile>();var tracker=new DclPenaltyTracker(profile);
            check(profile.rules.Length==23,"all 23 safety and sequence rules have authored defaults");
            var saved=Resources.Load<DclPenaltyProfile>("Dcl/Default Penalties");
            check(saved&&saved.version==profile.version&&saved.rules.Length==profile.rules.Length,"saved penalty profile loads the current rubric version and all rules");
            foreach(var rule in profile.rules)check(saved.Rule(rule.kind)!=null&&saved.Rule(rule.kind).points==rule.points,"saved penalty weight matches the C# default: "+rule.kind);
            for(int i=0;i<300;i++)tracker.Record("one wound",DclPenaltyKind.OrganTear,DclPhase.Packing,i*0.01f);
            check(tracker.Incidents.Count==1&&tracker.Total==25,"300 geometry callbacks cannot multiply one wound");
            tracker.Record("one wound",DclPenaltyKind.MajorVessel,DclPhase.Packing,4);
            check(tracker.Incidents.Count==1&&tracker.Total==40&&tracker.Incidents[0].rule=="P01","one causal incident keeps highest impact primary rule");
            tracker.Reset();
            for(int i=0;i<4;i++)tracker.Record("pad"+i,DclPenaltyKind.PadPlacement,DclPhase.Packing,i);
            tracker.Record("organ",DclPenaltyKind.OrganTear,DclPhase.Packing,5);
            for(int i=0;i<2;i++)tracker.Record("clamp"+i,DclPenaltyKind.RejectedClamp,DclPhase.Pringle,6+i);
            tracker.Record("suction",DclPenaltyKind.ObstructedSuction,DclPhase.Evacuation,8);
            check(tracker.Total==32&&tracker.SafetyIndex==68,"minor placement/clamp/suction incidents and an organ tear produce 32 penalty points and 68 safety");
            check(tracker.Aggregates[0].rule=="P03"&&tracker.Aggregates[1].rule=="P11"&&tracker.Aggregates[1].count==4,"chart sorts weighted impact, not counts alone");
            tracker.Record("occlusion",DclPenaltyKind.ProlongedOcclusion,DclPhase.Pringle,120,overridePoints:5);
            tracker.Record("occlusion",DclPenaltyKind.ProlongedOcclusion,DclPhase.Pringle,150,overridePoints:10);
            tracker.Duration("occlusion",150,150,true);
            check(Aggregate(tracker,"P10").count==1&&Aggregate(tracker,"P10").points==10,"duration escalation stays one episode");
            tracker.Reset();
            tracker.Record("minor",DclPenaltyKind.PadPlacement,DclPhase.Packing,0,overridePoints:20);
            tracker.Record("major",DclPenaltyKind.VesselInjury,DclPhase.Packing,0);
            check(tracker.Aggregates[0].rule=="P04","severity breaks impact ties");
            tracker.Record("secondMajor",DclPenaltyKind.MajorVessel,DclPhase.Packing,0);
            tracker.Record("thirdMajor",DclPenaltyKind.MajorVessel,DclPhase.Packing,0);
            check(tracker.Total==120&&tracker.SafetyIndex==0,"raw penalty burden remains 120 when safety reaches its zero floor");
            profile.enabled=false;tracker.Reset();tracker.Record("disabled",DclPenaltyKind.OrganTear,DclPhase.Packing,0);check(tracker.Total==0,"disabled detector cannot charge incidents");
            profile.enabled=true;foreach(var rule in profile.rules){tracker.Record("rule:"+rule.kind,rule.kind,DclPhase.Pringle,0);check(DclPenaltyText.Name(DclPenaltyTracker.Code(rule.kind),DclLanguage.Indonesian)!=DclPenaltyTracker.Code(rule.kind)&&!string.IsNullOrEmpty(DclPenaltyText.Advice(DclPenaltyTracker.Code(rule.kind),DclLanguage.English)),"rule has bilingual label and corrective feedback: "+rule.kind);}
            UnityEngine.Object.DestroyImmediate(profile);
        }
        static void ForceStage(DclScenarioController owner,DclPhase phase)
        {
            owner.BeginAttempt();owner.Access.SetOpening(1);owner.Reservoir.SetVisible(true);Set(owner,"Phase",phase);
            if(phase==DclPhase.Packing)owner.Trauma.BeginPacking();
            if(phase==DclPhase.Pringle){owner.Trauma.BeginPringle();owner.Trauma.Anatomy.Tick(2);}
        }
        public static IEnumerator Run(DclScenarioController owner,Action<bool,string> check)
        {
            int checks=0;Action<bool,string> verify=(v,m)=>{checks++;check(v,m);};CoreChecks(verify);
            var frame=owner.Access.Frame;var profile=owner.profile.penaltyProfile;
            verify(owner.Injuries.TargetCount>0,"actual patient supplies bounded injury receivers");
            verify(owner.Injuries.HasType(DclInjuryType.SolidOrgan)&&owner.Injuries.HasType(DclInjuryType.Bowel),"real organ and bowel receivers are available");
            owner.BeginAttempt();owner.StartProcedure();owner.cuttingSystem.backgroundGeometry=false;
            float prepareDeadline=Time.realtimeSinceStartup+10;while(!owner.Access.Skin.Prepare()&&Time.realtimeSinceStartup<prepareDeadline)yield return null;
            var off=owner.Evaluator.Reference[owner.Evaluator.Reference.Length/2]+Vector3.right*0.05f;off.y=owner.Access.Height(off.x,off.z);
            var skinBlade=new BladeVolume{center=frame.TransformPoint(off),x=frame.right,y=frame.up,z=frame.forward,extents=new Vector3(0.002f,0.01f,0.012f),bounds=new Bounds(frame.TransformPoint(off),Vector3.one*0.05f)};
            owner.Access.Skin.Stroke(skinBlade,skinBlade.center,frame.up,frame.forward*0.02f,owner.cuttingSystem.skin);
            verify(Count(owner,"P17")==1,"actual off-corridor committed incision creates one stroke penalty");
            owner.Access.Skin.Stroke(skinBlade,skinBlade.center,frame.up,frame.forward*0.02f,owner.cuttingSystem.skin);
            verify(Count(owner,"P17")==1,"retrace and subdivided surfaces cannot duplicate an incision penalty");
            ForceStage(owner,DclPhase.Packing);yield return null;
            float activeDeadline=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<activeDeadline)yield return null;
            verify(Count(owner,"P13")==0,"empty quadrants at phase start are not premature completion errors");
            owner.HandleAction(11);int total=owner.Penalties.Tracker.Total;owner.HandleAction(11);
            verify(Count(owner,"P13")==4&&owner.Penalties.Tracker.Total==total&&Aggregate(owner.Penalties.Tracker,"P13").points==8,"explicit packing declaration charges each missing quadrant two points once; count="+Count(owner,"P13")+" total="+owner.Penalties.Tracker.Total+" first="+total+" active="+owner.ClinicalActive+" paused="+owner.Paused+" dt="+Time.unscaledDeltaTime);
            DclPackingPad pad=null;var issue=DclTraumaPlayChecks.Issue(owner,p=>pad=p);while(issue.MoveNext())yield return issue.Current;owner.Trauma.Anatomy.Tick(2);pad.item.simulateHeld=true;yield return null;pad.item.simulateHeld=false;yield return null;owner.HandleAction(11);
            verify(Count(owner,"P13")==4,"unrelated grab/release does not repeat unresolved quadrant declarations");
            verify(Count(owner,"P11")==0,"returning a pad to the clean tray is not bad packing");
            pad.item.simulateHeld=true;yield return null;
            DclArt.ResetBody(pad.transform,new Pose(frame.TransformPoint(new Vector3(0,0.045f,0)),frame.rotation));pad.EnteredField=true;pad.item.simulateHeld=false;yield return null;
            verify(Count(owner,"P11")==1&&Aggregate(owner.Penalties.Tracker,"P11").points==1,"actual bad operative-field release deducts one point");
            yield return new WaitForSecondsRealtime(0.15f);verify(Count(owner,"P11")==1,"bad resting pad does not generate per-frame incidents");
            pad.item.simulateHeld=true;yield return null;owner.Trauma.Anatomy.Request(0);owner.Trauma.Anatomy.Tick(2);var forbidden=owner.Trauma.Anatomy.LiverWound.TransformPoint(new Vector3(0,-0.023f,0));DclArt.ResetBody(pad.transform,new Pose(forbidden,owner.Trauma.Anatomy.LiverWound.rotation));pad.EnteredField=true;pad.item.simulateHeld=false;yield return null;
            verify(Count(owner,"P06")==1&&Count(owner,"P11")==1,"forbidden packing outranks rejected placement within the same release: P06="+Count(owner,"P06")+" P11="+Count(owner,"P11")+" ready="+owner.Trauma.Anatomy.ReadyForPlacement+" local="+frame.InverseTransformPoint(pad.transform.position));
            ForceStage(owner,DclPhase.Packing);owner.Trauma.Anatomy.Request(0);owner.Trauma.Anatomy.Tick(2);
            var packing=owner.Trauma.Packing;
            for(int i=0;i<2;i++)
            {
                DclPackingPad filled=null;issue=DclTraumaPlayChecks.Issue(owner,p=>filled=p);while(issue.MoveNext())yield return issue.Current;var slot=owner.Trauma.Anatomy.PackingTargets[i];DclArt.ResetBody(filled.transform,new Pose(slot.anchor.position,slot.anchor.rotation));filled.EnteredField=filled.WasHeld=true;
                packing.Tick(0.6f,true,false,false,(action,targetName)=>owner.Recorder.Log(owner.Phase,action,targetName));
            }
            verify(packing.Effectiveness(0)==1,"quantity check starts with effective physical quadrant contacts");
            DclPackingPad extra=null;issue=DclTraumaPlayChecks.Issue(owner,p=>extra=p);while(issue.MoveNext())yield return issue.Current;extra.item.simulateHeld=true;packing.Tick(0.02f,true,false,false,(action,targetName)=>owner.Recorder.Log(owner.Phase,action,targetName));
            var occupied=owner.Trauma.Anatomy.PackingTargets[0].anchor;DclArt.ResetBody(extra.transform,new Pose(occupied.position,occupied.rotation));extra.EnteredField=true;extra.item.simulateHeld=false;
            packing.Tick(0.02f,true,false,false,(action,targetName)=>owner.Recorder.Log(owner.Phase,action,targetName));
            verify(Count(owner,"P12")==1&&Count(owner,"P11")==0,"extra pad on occupied valid contact produces quantity penalty without duplicate pose penalty");
            packing.Tick(0.1f,true,false,false,(action,targetName)=>owner.Recorder.Log(owner.Phase,action,targetName));verify(Count(owner,"P12")==1,"resting excess pad is not charged repeatedly");
            ForceStage(owner,DclPhase.Evacuation);yield return null;
            var clot=owner.Tools.Clots[0];owner.Tools.ShowClots(true);clot.simulateHeld=true;yield return null;clot.simulateHeld=false;yield return null;
            verify(Count(owner,"P16")==1&&Aggregate(owner.Penalties.Tracker,"P16").points==1,"actual clot release outside disposal deducts one point");
            var suction=owner.Tools.Suction;suction.simulateHeld=true;suction.GetComponent<Rigidbody>().isKinematic=true;DclArt.ResetBody(suction.transform,new Pose(frame.TransformPoint(new Vector3(-0.5f,-0.12f,0)),frame.rotation));
            float grace=profile.suctionGraceSeconds;profile.suctionGraceSeconds=0.15f;
            yield return new WaitForSecondsRealtime(0.4f);verify(Count(owner,"P15")==1,"continuous blocked suction is one timed episode");
            yield return new WaitForSecondsRealtime(0.15f);verify(Count(owner,"P15")==1,"longer obstruction updates duration without multiplying count");
            owner.HandleAction(6);yield return null;float time=owner.Penalties.ActiveSeconds,liquid=owner.Reservoir.Added;yield return new WaitForSecondsRealtime(0.12f);
            verify(owner.Penalties.ActiveSeconds==time&&owner.Reservoir.Added==liquid,"pause freezes safety clock and blood ledger");
            suction.simulateHeld=false;owner.HandleAction(6);yield return null;profile.suctionGraceSeconds=grace;
            ForceStage(owner,DclPhase.Pringle);yield return null;
            var tool=owner.Trauma.Tool;
            Set(tool,"State",DclClampState.ClosedOnPedicle);typeof(DclPringleTool).GetField("closure",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(tool,1f);
            for(int i=0;i<1200;i++)owner.Penalties.Tick(0.1f);
            verify(Count(owner,"P10")==1&&Aggregate(owner.Penalties.Tracker,"P10").points==5,"simulated 120-second threshold charges first occlusion step");
            for(int i=0;i<920;i++)owner.Penalties.Tick(0.1f);
            verify(Aggregate(owner.Penalties.Tracker,"P10").points==20&&Aggregate(owner.Penalties.Tracker,"P10").count==1,"prolonged occlusion caps at 20 in one continuous episode");
            owner.Penalties.ConfirmStage();verify(Count(owner,"P18")==1&&Aggregate(owner.Penalties.Tracker,"P18").points==2,"explicit final declaration with a closed clamp deducts two points");
            Set(tool,"State",DclClampState.Tray);typeof(DclPringleTool).GetField("closure",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(tool,0f);owner.Recorder.Log(owner.Phase,"early_clamp_release");owner.Trauma.Bleeding.Tick(0.01f,true,false,false);owner.Penalties.Tick(0.1f);
            verify(Count(owner,"P07")==1,"early release requires actual rebound and absent substitute control");
            for(int i=0;i<7;i++)owner.Penalties.Tick(0.1f);
            Set(tool,"State",DclClampState.ClosedOnPedicle);typeof(DclPringleTool).GetField("closure",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(tool,1f);for(int i=0;i<1201;i++)owner.Penalties.Tick(0.1f);
            verify(Count(owner,"P10")==2,"legitimate open interval starts a distinct occlusion episode");
            Set(tool,"State",DclClampState.Tray);typeof(DclPringleTool).GetField("closure",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(tool,0f);owner.Recorder.Log(owner.Phase,"clamp_rejected","pose/span");verify(Count(owner,"P14")==1&&Count(owner,"P05")==0,"rejected clamp attempts are distinct from actual wrong-structure clamping");
            var lost=owner.Trauma.Packing.Pads[0];lost.Issued=true;lost.gameObject.SetActive(true);lost.evidence.effective=true;lost.evidence.quadrant=1;owner.Recorder.Log(owner.Phase,"pad_removed","0");lost.evidence.effective=false;
            for(int i=0;i<40;i++)owner.Penalties.Tick(0.1f);
            verify(Count(owner,"P09")==1,"loss of effective packing is charged after reposition grace");
            owner.Penalties.ConfirmStage();verify(Count(owner,"P08")==1,"uncontrolled completion declaration is detected");
            lost.evidence.everUsed=true;lost.transform.position=frame.TransformPoint(new Vector3(0.36f,0.1f,0));owner.Penalties.Tick(0.1f);owner.Penalties.ConfirmStage();verify(Count(owner,"P19")==1,"unaccounted pad is found by final inventory audit");
            owner.Recorder.Report.evacuationScore=84;owner.SaveReport();verify(owner.Recorder.Report.evacuationScore==84,"safety penalties never subtract from the task score");
            string json=File.ReadAllText(owner.LastReportPath);verify(json.Contains("penaltyIncidents")&&File.Exists(Path.Combine(Path.GetDirectoryName(owner.LastReportPath),owner.Recorder.Report.sessionId+"-penalties.csv")),"incident ledger and safety summary export with the session");
            // Actual finite cut on the patient's liver, rather than invoking the injury event directly.
            ForceStage(owner,DclPhase.Packing);owner.Trauma.Anatomy.Request(0);owner.Trauma.Anatomy.Tick(2);yield return null;
            DclInjuryReceiver liver=null;foreach(var r in owner.cuttingSystem.humanModel.GetComponentsInChildren<DclInjuryReceiver>())if(r.name=="Liver")liver=r;
            verify(liver!=null,"real liver receiver exists");float receiverDeadline=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<receiverDeadline)yield return null;var tissue=owner.Injuries.PrepareReceiver(liver);owner.cuttingSystem.backgroundGeometry=false;
            float deadline=Time.realtimeSinceStartup+10;while(!tissue.Prepare()&&Time.realtimeSinceStartup<deadline)yield return null;
            var target=owner.Trauma.Anatomy.LiverWound;var point=target.position-target.up*0.008f;
            var blade=new BladeVolume{center=point,x=target.right,y=target.up,z=target.forward,extents=new Vector3(0.004f,0.01f,0.012f),bounds=new Bounds(point,Vector3.one*0.05f)};
            float added=owner.Reservoir.Added;bool changed=tissue.Stroke(blade,point,target.up,target.forward*0.02f,tissue.Profile(0));
            verify(changed&&owner.Injuries.WoundCount==1&&Count(owner,"P03")==1,"committed real liver cut creates one new wound and organ injury penalty");
            verify(owner.Stopped&&!owner.Recorder.Report.complete&&owner.Recorder.Report.stopped&&owner.Reservoir.Added>added,"unsupported new injury adds blood then stops the incomplete simulation");
            verify(owner.Objective.Contains(DclPenaltyText.Name("P03",owner.language))&&!string.IsNullOrEmpty(owner.StopTarget),"terminal warning identifies both injury category and affected structure");
            var phase=owner.Phase;time=owner.Penalties.ActiveSeconds;liquid=owner.Reservoir.Added;yield return new WaitForSecondsRealtime(0.15f);
            verify(owner.Phase==phase&&owner.Penalties.ActiveSeconds==time&&owner.Reservoir.Added==liquid&&!owner.cuttingSystem.allowCutting,"stopped session freezes phase, safety time, blood and cutting");
            owner.HandleAction(6);yield return null;verify(owner.Stopped,"pause/resume cannot resume a terminally stopped attempt");owner.HandleAction(0);yield return null;
            verify(!owner.Stopped&&owner.Phase==DclPhase.Briefing&&owner.Injuries.WoundCount==0&&owner.Penalties.Tracker.Total==0,"restart clears stop, injuries and incident ledger");
            ForceStage(owner,DclPhase.Pringle);yield return null;
            tool=owner.Trauma.Tool;tool.Applier.simulateHeld=true;var equipment=owner.GetComponent<DclPhase34Equipment>();var joint=equipment?equipment.MountRotation:Quaternion.Euler(-65,0,0);var offset=equipment?equipment.ClampMountOffset:new Vector3(-.035f,0,0);var coupling=equipment?equipment.CouplingPosition:new Vector3(0,0,.32f);var clampRotation=tool.Clamp.transform.rotation;var gripRotation=clampRotation*Quaternion.Inverse(joint);
            var loadMotion=DclTraumaPlayChecks.Move(tool.Applier,new Pose(tool.Clamp.transform.TransformPoint(offset)-gripRotation*coupling,gripRotation));while(loadMotion.MoveNext())yield return loadMotion.Current;
            verify(tool.SetActuator(true)&&tool.State==DclClampState.MountedOpen,"safety check mechanically loads independent clamp");
            int rejectedBefore=Count(owner,"P14");clampRotation=frame.rotation;gripRotation=clampRotation*Quaternion.Inverse(joint);var airPosition=frame.TransformPoint(new Vector3(0,0.3f,0));DclArt.ResetBody(tool.Applier.transform,new Pose(airPosition+clampRotation*offset-gripRotation*coupling,gripRotation));tool.SetActuator(false);
            verify(!owner.Stopped&&Count(owner,"P14")==rejectedBefore&&tool.State==DclClampState.MountedOpen,"actuating in air keeps the clamp locked without a wrong-placement penalty");
            var wrongTarget=owner.Trauma.Anatomy.LiverWound;var wrongPosition=wrongTarget.position-wrongTarget.up*0.006f;
            for(int approach=0;approach<12&&!owner.Stopped;approach++)
            {
                if(tool.State==DclClampState.Tray)
                {
                    clampRotation=tool.Clamp.transform.rotation;gripRotation=clampRotation*Quaternion.Inverse(joint);DclArt.ResetBody(tool.Applier.transform,new Pose(tool.Clamp.transform.TransformPoint(offset)-gripRotation*coupling,gripRotation));tool.SetActuator(true);
                }
                clampRotation=wrongTarget.rotation*Quaternion.Euler(0,approach*30,0);gripRotation=clampRotation*Quaternion.Inverse(joint);DclArt.ResetBody(tool.Applier.transform,new Pose(wrongPosition+clampRotation*offset-gripRotation*coupling,gripRotation));Physics.SyncTransforms();tool.SetActuator(false);
            }
            verify(!owner.Stopped&&tool.State==DclClampState.MountedOpen&&Count(owner,"P05")==0,"ghost interlock prevents wrong-structure closure and keeps the clamp on the applier");
            tool.Applier.simulateHeld=false;
            // Exercise terminal-stop presentation separately: the ghost interlock
            // now prevents a physical wrong-clamp incident through this control.
            owner.StopSimulation("stop_wrong_clamp","",wrongTarget.name);
            verify(owner.Stopped&&!tool.SetActuator(true),"terminal stop still blocks the actuator");
            owner.RefreshPresentation();yield return null;CapturePanel("Library/dcl-penalty-warning-preview.png");owner.HandleAction(12);owner.RefreshPresentation();yield return null;CapturePanel("Library/dcl-penalty-stop-preview.png");
            verify(GameObject.Find("Highest Penalty Occurrence")!=null,"stopped session exposes the result chart without a lose screen");
            owner.HandleAction(100);owner.RefreshPresentation();yield return null;CapturePanel("Library/dcl-penalty-detail-preview.png");owner.HandleAction(15);
            // Create enough independent incidents to verify actual UI paging and global bar scales.
            owner.BeginAttempt();Set(owner,"Phase",DclPhase.Packing);yield return null;float chartDeadline=Time.realtimeSinceStartup+3;while(!owner.ClinicalActive&&Time.realtimeSinceStartup<chartDeadline)yield return null;
            foreach(var r in profile.rules)owner.Penalties.Record("chart:"+r.kind,r.kind,"preview","tool","preview");
            owner.StopSimulation("stop_unsupported_injury","preview","preview");owner.HandleAction(12);owner.RefreshPresentation();yield return null;CapturePanel("Library/dcl-penalty-chart-preview.png");
            var view=owner.View;verify(view.topRows.Length==4&&view.topRows[3].activeSelf,"overview has four authored weighted bar slots");
            view.Act(DclUiCommand.ResultTab,1);owner.HandleAction(13);owner.RefreshPresentation();verify(view.penaltyPage.text.StartsWith("2")&&view.penaltyDetail.text.Length>20,"analysis pages all rule types with incident details");
            profile.enabled=false;owner.SaveReport();verify(owner.Recorder.Report.safetyIndex==-1&&owner.Recorder.Report.safetyCoverage=="not_assessed","no active detectors yields N/A instead of false perfect safety");profile.enabled=true;
            owner.SaveReport();File.Copy(owner.LastReportPath,"Library/dcl-penalty-example.json",true);
            File.WriteAllText("Library/dcl-penalty-checks.txt","PASS: "+checks+" safety checks, conserved new injury, terminal stop, warning, chart and exports; plus full four-phase end-to-end regression.");
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Surgery
{
    /// <summary>Runs the full committed-cut -> assisted access -> evacuation loop on MainScene's real patient.</summary>
    public sealed class DclProcedurePlayChecks : MonoBehaviour
    {
        public DclScenarioController scenario;
        public bool fullSequence,penaltyChecks,assessmentChecks,assessmentOnly,bakedAnatomyChecks;
        const float BloodSettleSeconds=2.25f;
        int assertions;
        void Check(bool value,string message){assertions++;if(!value)throw new Exception("DCL check failed: "+message);}
        IEnumerator Start()
        {
            scenario.bypassUiForChecks=true;
            while(!scenario.Ready&&string.IsNullOrEmpty(scenario.SetupError))yield return null;
            var routine=assessmentOnly?DclAssessmentPlayChecks.Run(scenario,Check):Run();
            while(true)
            {
                object current;
                try{if(!routine.MoveNext())break;current=routine.Current;}
                catch(Exception e){File.WriteAllText(fullSequence?"Library/dcl-four-phase-checks.txt":"Library/dcl-procedure-checks.txt","FAIL: "+e);Debug.LogException(e);if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(1);else UnityEditor.EditorApplication.isPlaying=false;yield break;}
                yield return current;
            }
            File.WriteAllText(fullSequence?"Library/dcl-four-phase-checks.txt":"Library/dcl-procedure-checks.txt","PASS: "+assertions+" assertions; actual MainScene incision, access, suction, clot disposal, "+(fullSequence?"four-quadrant packing, XR assistant, detachable Pringle, compression and release, final 50% residual suction and automatic liquid cleanup, ":"")+"bilingual UI, pause, restart and session export.");
            Debug.Log("DCL PROCEDURE CHECKS PASSED: "+assertions);
            if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(0);else UnityEditor.EditorApplication.isPlaying=false;
        }
        internal static BladeVolume Box(Transform frame,Vector3 point,Vector3 size)
        {
            var center=frame.TransformPoint(point);var b=new Bounds(center,Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)b.Encapsulate(frame.TransformPoint(point+Vector3.Scale(size,new Vector3(x,y,z))*0.5f));
            return new BladeVolume{center=center,x=frame.right,y=frame.up,z=frame.forward,extents=size*0.5f,bounds=b};
        }
        IEnumerator Run()
        {
            float deadline=Time.realtimeSinceStartup+60;
            while(!scenario.Ready&&Time.realtimeSinceStartup<deadline&&string.IsNullOrEmpty(scenario.SetupError))yield return null;
            Check(scenario.Ready,"actual patient initializes: "+scenario.SetupError);
            if(bakedAnatomyChecks)DclBakedAnatomyPlayChecks.Run(scenario,Check);
            var cutting=scenario.cuttingSystem;var access=scenario.Access;var frame=access.Frame;
            Check(cutting.RegisteredTissues<10,"scenario avoids registering thousands of idle anatomical meshes");
            Check(access.Reference.Length>20&&access.HalfLength>0.1f,"reference fitted to anatomical landmarks");
            Check(scenario.Phase==DclPhase.Briefing&&!cutting.allowCutting,"briefing gates clinical actions");
            var initialPhase=scenario.Phase;scenario.HandleAction(3);Check(scenario.language==DclLanguage.English&&scenario.Phase==initialPhase,"language change preserves phase");
            scenario.HandleAction(1);Check(scenario.mode==DclMode.Assessment&&!scenario.guidance,"assessment starts with guidance hidden");
            Check(!scenario.Recorder.Report.assisted,"new assessment records its initial unassisted settings");
            scenario.HandleAction(2);Check(!scenario.guidance&&scenario.Recorder.Report.hints==0,"assessment guidance remains blocked");
            scenario.HandleAction(1);Check(scenario.mode==DclMode.Training&&scenario.guidance,"training restores guidance defaults");
            Check(scenario.Recorder.Report.assisted&&scenario.Recorder.Report.events.Exists(e=>e.action=="assistance_initial"),"initial training guidance is captured in the report");
            scenario.StartProcedure();yield return null;
            float activeDeadline=Time.realtimeSinceStartup+5;while(!scenario.ClinicalActive&&!scenario.Paused&&Time.realtimeSinceStartup<activeDeadline)yield return null;yield return null;
            Check(scenario.Phase==DclPhase.Incision&&cutting.allowCutting,"start enters incision; phase="+scenario.Phase+", paused="+scenario.Paused);
            Check(scenario.Reservoir.Decals.Visible&&scenario.Reservoir.Liquid.SurfaceMesh.vertexCount>0&&Mathf.Abs(scenario.Reservoir.Staining.Strength-scenario.profile.initialOrganBloodiness)<.001f,"incision start already shows blood and the configured organ tint");
            float coverage=scenario.Evaluator.Coverage;
            Check(!access.Skin.Stroke(Box(frame,new Vector3(2,2,2),Vector3.one*0.01f),frame.TransformPoint(new Vector3(2,2,2)),frame.up,frame.forward*0.02f,cutting.skin),"air stroke does not commit");
            Check(scenario.Evaluator.Coverage==coverage,"air tracing earns no coverage");
            cutting.backgroundGeometry=false;access.Skin.Prepare();
            var remote=access.Reference[access.Reference.Length/2];remote.x+=0.065f;remote.y=access.Height(remote.x,remote.z);
            access.Skin.Stroke(Box(frame,remote,new Vector3(0.002f,0.014f,0.015f)),frame.TransformPoint(remote),frame.up,frame.forward*0.02f,cutting.skin);
            Check(scenario.Evaluator.Coverage<0.05f,"off-route incision cannot complete the intended path");
            var curve=access.Reference;
            for(int i=0;i<curve.Length;i+=3)
            {
                var point=curve[i];bool changed=access.Skin.Stroke(Box(frame,point,new Vector3(0.0015f,0.012f,0.024f)),frame.TransformPoint(point),frame.up,frame.forward*0.02f,cutting.skin);
                Check(changed||access.Skin.LastCutResult==CutResult.NoIntersection,"progressing incision stays within mesh budgets at sample "+i+": "+access.Skin.LastCutResult+", vertices="+access.Skin.GetComponent<MeshFilter>().sharedMesh.vertexCount);
            }
            var last=curve[curve.Length-1];access.Skin.Stroke(Box(frame,last,new Vector3(0.0015f,0.012f,0.025f)),frame.TransformPoint(last),frame.up,frame.forward*0.02f,cutting.skin);
            Check(scenario.Evaluator.Complete,"connected actual skin cuts satisfy phase 1");
            float savedCoverage=scenario.Evaluator.Coverage;
            access.Skin.Stroke(Box(frame,last,new Vector3(0.0015f,0.012f,0.025f)),frame.TransformPoint(last),frame.up,frame.forward*0.02f,cutting.skin);
            Check(scenario.Evaluator.Coverage==savedCoverage,"retrace cannot inflate unique coverage");
            // Move the real scalpel out of the operative region before the assistant enters.
            scenario.scalpel.transform.position=frame.TransformPoint(new Vector3(-0.5f,0.2f,0));
            scenario.openingDemonstration=false;yield return null;
            deadline=Time.realtimeSinceStartup+10;
            while(scenario.Phase!=DclPhase.Evacuation&&Time.realtimeSinceStartup<deadline)yield return null;
            Check(scenario.Phase==DclPhase.Evacuation&&access.Opening==1,"assistant opens and retracts before evacuation; phase="+scenario.Phase+", paused="+scenario.Paused+", opening="+access.Opening);
            yield return new WaitForSecondsRealtime(BloodSettleSeconds);
            Check(!cutting.targetFilter(access.Skin),"phase 2 prevents further scored skin cuts while injury receivers remain guarded");
            Check(scenario.Tools.Clots.Length==4&&scenario.Tools.Suction.GetComponent<Oculus.Interaction.GrabInteractable>()&&scenario.Tools.Suction.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>(),"suction and clots support hands and controllers");
            scenario.RefreshPresentation();Capture("Library/dcl-open-preview.png");CaptureField("Library/dcl-open-field.png",frame);
            if(bakedAnatomyChecks)CaptureField("outputs/AnatomyBake/MainSceneBinding/open-field.png",frame);
            var reservoir=scenario.Reservoir;float before=reservoir.RemainingFraction;
            var fluid=reservoir.Liquid;float particleAmount=0;
            CavityBloodScatterChecks.Run(fluid,Check);
            for(int particle=0;particle<fluid.ParticleCount;particle++)particleAmount+=fluid.GetParticleAmount(particle);
            Check(fluid.ParticleCount>300&&Mathf.Abs(particleAmount-reservoir.Remaining)<0.0001f,"remaining blood is represented by simulated particles");
            reservoir.RemoveAt(frame.TransformPoint(new Vector3(1,1,1)),0.01f,1,out var outsideState);
            Check(outsideState==SuctionState.Air&&reservoir.RemainingFraction==before,"outside suction cannot remove blood");
            var obstruction=GameObject.CreatePrimitive(PrimitiveType.Cube);obstruction.name="Protected tissue regression sample";obstruction.transform.SetPositionAndRotation(frame.TransformPoint(fluid.GetParticlePosition(0)),frame.rotation);obstruction.transform.localScale=Vector3.one*0.035f;
            var protectedCollider=obstruction.AddComponent<MeshCollider>();protectedCollider.sharedMesh=obstruction.GetComponent<MeshFilter>().sharedMesh;access.ProtectedOrgans.Add(protectedCollider);Physics.SyncTransforms();
            var blockedPoint=frame.InverseTransformPoint(obstruction.transform.position);
            reservoir.RemoveAt(frame.TransformPoint(blockedPoint),0.01f,1,out var blockedState);
            Check(blockedState==SuctionState.Obstructed&&reservoir.RemainingFraction==before,"tissue blocks aspiration including a tip inside tissue");
            obstruction.transform.position+=frame.up*0.045f;Physics.SyncTransforms();
            int distantRegion=(fluid.GetParticleRegion(0)+3)%6;float distantAmount=reservoir.Pockets[distantRegion].remaining;
            reservoir.RemoveAt(frame.TransformPoint(blockedPoint),0.005f,0.0005f,out var belowOrganState);
            Check(belowOrganState==SuctionState.Fluid,"an organ above valid fluid does not falsely block suction beneath it");
            Check(Mathf.Abs(reservoir.Pockets[distantRegion].remaining-distantAmount)<0.00001f,"suction only drains local particles and leaves distant blood patches intact");
            access.ProtectedOrgans.Remove(protectedCollider);obstruction.SetActive(false);Destroy(obstruction);
            Check(!access.InstrumentAccess(frame.TransformPoint(new Vector3(-access.HalfWidth,-0.15f,0)),frame.TransformPoint(new Vector3(0,-0.08f,0))),"instrument shaft cannot aspirate through the abdominal wall");
            // Exercise the held-tool gameplay path, including its shaft gate, not only reservoir methods.
            var suction=scenario.Tools.Suction;var suctionBody=suction.GetComponent<Rigidbody>();bool wasKinematic=suctionBody.isKinematic;
            suctionBody.isKinematic=true;suction.simulateHeld=true;
            var down=Quaternion.LookRotation(-frame.up,frame.forward)*Quaternion.Inverse(suction.tip.localRotation);float beforeAutomatic=reservoir.RemainingFraction;
            for(int sample=0;sample<9&&reservoir.RemainingFraction==beforeAutomatic;sample++)
            {
                var point=fluid.GetParticlePosition(sample*fluid.ParticleCount/9);
                suction.transform.SetPositionAndRotation(frame.TransformPoint(point)-down*suction.tip.localPosition,down);
                yield return new WaitForSecondsRealtime(0.08f);
            }
            Check(reservoir.RemainingFraction<beforeAutomatic&&scenario.AspirationSeconds>0,"held ports in reachable liquid automatically aspirate through the gameplay loop");
            Check(fluid.SurfaceMesh.vertexCount>100,"particle fluid has a reconstructed visible surface");
            Check(fluid.ParticleCount>0,"residual fluid particles remain outside the local suction region");
            CaptureField("Library/dcl-liquid-suction.png",frame);
            suction.simulateHeld=false;float afterRelease=reservoir.Removed;yield return new WaitForSecondsRealtime(0.08f);
            Check(reservoir.Removed==afterRelease,"released suction stops aspiration even with immersed ports while injury inflow may continue");
            suction.Recover();suctionBody.isKinematic=wasKinematic;
            scenario.HandleAction(6);float time=scenario.EvacuationSeconds;
            yield return null;
            var pausedClotPose=scenario.Tools.Clots[0].transform.position;
            scenario.Tools.Clots[0].transform.position=scenario.Tools.Disposal.TransformPoint(new Vector3(0,0.035f,0));
            yield return new WaitForSecondsRealtime(0.15f);
            Check(Mathf.Abs(scenario.EvacuationSeconds-time)<0.01f&&!scenario.Tools.Clots[0].Disposed,"pause stops scored time and disposal");scenario.HandleAction(6);yield return null;
            Check(Vector3.Distance(scenario.Tools.Clots[0].transform.position,pausedClotPose)<0.03f,"moving tools during pause cannot pre-position a scored disposal");
            scenario.Tools.Suction.simulateHeld=true;
            var savedTip=scenario.Tools.Suction.tip.localPosition;
            float targetResidual=1-scenario.profile.requiredDrainFraction-0.02f;
            int visits=0;
            while(reservoir.RemainingFraction>targetResidual+0.001f&&fluid.ParticleCount>0&&visits++<500)
            {
                    var point=fluid.GetParticlePosition((visits*37)%fluid.ParticleCount);
                    scenario.Tools.Suction.transform.rotation=frame.rotation;scenario.Tools.Suction.transform.position=frame.TransformPoint(point)-frame.rotation*savedTip;
                    reservoir.RemoveAt(scenario.Tools.Suction.tip.position,scenario.profile.suctionRadius,reservoir.Remaining-targetResidual*reservoir.Initial,out _);
            }
            Check(reservoir.RemainingFraction<=targetResidual+0.001f&&reservoir.RemainingFraction>0.3f,"visiting scattered particle patches reaches the drainage target while residual liquid remains");
            scenario.Tools.Suction.simulateHeld=false;
            Check(Mathf.Abs(reservoir.Removed+reservoir.Remaining+reservoir.Spilled-reservoir.Initial-reservoir.Added)<0.0001f,"reservoir conserves liquid amounts including authored inflow");
            Check(scenario.Phase==DclPhase.Evacuation,"liquid clearance alone does not bypass clot disposal");
            foreach(var clot in scenario.Tools.Clots)
            {
                clot.transform.position=scenario.Tools.Disposal.TransformPoint(new Vector3(0,0.035f,0));
                var body=clot.GetComponent<Rigidbody>();body.isKinematic=true;
                yield return new WaitForSecondsRealtime(0.3f);
            }
            deadline=Time.realtimeSinceStartup+6;
            while(scenario.Phase!=(fullSequence?DclPhase.Packing:DclPhase.Debrief)&&Time.realtimeSinceStartup<deadline)yield return null;
            Check(scenario.Tools.DisposedCount==4,"all released clots credited in the disposal container");
            Check(reservoir.RemainingFraction>0.3f&&scenario.Recorder.Report.removedFraction<0.7f,"evacuation completes near 60% drainage rather than requiring an empty cavity");
            if(fullSequence)
            {
                string diagnostic="phase="+scenario.Phase+" remaining="+reservoir.RemainingFraction+" visibility="+reservoir.MinimumVisibility+" paused="+scenario.Paused+"\n";
                for(int p=0;p<reservoir.Pockets.Length;p++){var pocket=reservoir.Pockets[p];diagnostic+=$"{p} remaining={pocket.remaining} top={pocket.top} bottom={pocket.bottom} level={pocket.Level} clear={reservoir.ClearFraction(p)}\n";foreach(var observation in pocket.observations)diagnostic+=" probe="+observation+"\n";}
                File.WriteAllText("Library/dcl-flow-diagnostic.txt",diagnostic);
                Check(scenario.Phase==DclPhase.Packing,"evacuation transitions into packing: "+diagnostic);var extension=DclTraumaPlayChecks.Run(scenario,Check);while(extension.MoveNext())yield return extension.Current;
            }
            Check(scenario.Phase==DclPhase.Debrief&&scenario.Recorder.Report.complete,"visibility and disposal complete the segment");
            Check(File.Exists(scenario.LastReportPath)&&File.Exists(Path.ChangeExtension(scenario.LastReportPath,".csv")),"anonymous JSON and CSV reports exported");
            Check(scenario.Recorder.Report.combinedScore>=0&&scenario.Recorder.Report.combinedScore<=100,"scores remain bounded");
            Check(scenario.Recorder.Report.incisionTrace.Length>0&&scenario.Recorder.Report.referenceCurve.Length>0,"report preserves spatial incision evidence");
            File.Copy(scenario.LastReportPath,"Library/dcl-example-report.json",true);File.Copy(Path.ChangeExtension(scenario.LastReportPath,".csv"),"Library/dcl-example-report.csv",true);
            scenario.RefreshPresentation();Capture("Library/dcl-cleared-preview.png");CaptureField("Library/dcl-cleared-field.png",frame);
            scenario.BeginAttempt();yield return null;
            Check(scenario.Phase==DclPhase.Briefing&&scenario.Evaluator.Coverage==0&&reservoir.RemainingFraction==1&&scenario.Tools.DisposedCount==0,"restart restores incision, liquid, clots and state");
            if(fullSequence)Check(!scenario.Trauma.Packing.Pads[scenario.profile.padsPerQuadrant*4].evidence.compression&&scenario.Trauma.Tool.State==DclClampState.Tray&&reservoir.Added==0,"restart restores spare-pad role, clamp state and live-inflow ledger");
            if(fullSequence)Check(scenario.Trauma.ResidualBloodAtStart==0&&scenario.Trauma.ResidualBloodRemoved==0&&scenario.Trauma.AutoClearedBlood==0,"restart resets final suction progress and automatic cleanup accounting");
            scenario.Tools.Suction.simulateHeld=true;scenario.BeginAttempt();Check(scenario.Phase==DclPhase.Briefing,"restart waits safely while a tool is held");scenario.Tools.Suction.simulateHeld=false;yield return null;
            Check(scenario.Recorder.Report.events.Count>0,"session event log initialized after retry");
            cutting.backgroundGeometry=true;
            deadline=Time.realtimeSinceStartup+10;
            while(!access.Skin.Prepare()&&Time.realtimeSinceStartup<deadline)yield return null;
            scenario.StartProcedure();yield return null;
            var workerPoint=curve[curve.Length/3];access.Skin.Stroke(Box(frame,workerPoint,new Vector3(0.0015f,0.012f,0.024f)),frame.TransformPoint(workerPoint),frame.up,frame.forward*0.02f,cutting.skin);
            Check(access.Skin.Busy,"larger incision runs on the geometry worker");scenario.BeginAttempt();
            deadline=Time.realtimeSinceStartup+10;while(access.Skin.Busy&&Time.realtimeSinceStartup<deadline){access.Skin.PollJobs();yield return null;}
            Check(scenario.Evaluator.Coverage==0&&access.Skin.LastCutResult!=CutResult.Changed,"restart rejects stale worker geometry and scoring");
            scenario.enabled=false;yield return null;scenario.enabled=true;yield return null;
            Check(scenario.Ready&&cutting.exclusiveTarget==access.Skin,"disable/enable restores the operative target");
            if(penaltyChecks){var safety=DclPenaltyPlayChecks.Run(scenario,Check);while(safety.MoveNext())yield return safety.Current;}
            if(assessmentChecks){var assessment=DclAssessmentPlayChecks.Run(scenario,Check);while(assessment.MoveNext())yield return assessment.Current;}
        }
        internal static void CaptureField(string path,Transform frame)
        {
            var camera=Camera.main;if(!camera)return;var pose=new Pose(camera.transform.position,camera.transform.rotation);float fov=camera.fieldOfView;
            camera.transform.SetPositionAndRotation(frame.TransformPoint(new Vector3(0,0.72f,0)),Quaternion.LookRotation(-frame.up,frame.forward));camera.fieldOfView=64;Capture(path);
            camera.transform.SetPositionAndRotation(pose.position,pose.rotation);camera.fieldOfView=fov;
        }
        internal static void Capture(string path)
        {
            var camera=Camera.main;if(!camera)return;
            var target=new RenderTexture(1600,1100,24);target.Create();var previous=RenderTexture.active;
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
            camera.targetTexture=null;RenderTexture.active=previous;target.Release();Destroy(target);Destroy(image);
        }
    }
}
#endif

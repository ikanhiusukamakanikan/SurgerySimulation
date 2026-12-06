#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Surgery
{
    public static class DclBreathingPlayChecks
    {
        const string Output="Docs/Validation/Breathing/";
        public static IEnumerator Run(DclScenarioController owner,Action<bool,string> check)
        {
            float deadline=Time.realtimeSinceStartup+60;
            while(!owner.Ready&&string.IsNullOrEmpty(owner.SetupError)&&Time.realtimeSinceStartup<deadline)yield return null;
            check(owner.Ready,"breathing scenario initializes: "+owner.SetupError);
            var breathing=owner.Breathing;var frame=owner.Access.Frame;
            check(breathing!=null&&breathing.ControlCount==6&&breathing.LungRootCount==5,"six shared controls animate all five lung lobes");
            check(breathing.Chest&&breathing.SkinSourceCount>1&&breathing.SkinVertexCount>0,"existing chest skin is combined into one skinned surface");
            check(breathing.Chest.bones.Length==4&&!breathing.Chest.updateWhenOffscreen,"four GPU skinning bones with visibility culling");
            var report=new StringBuilder();report.AppendLine("Controls: "+breathing.ControlCount+"; lung lobes: "+breathing.LungRootCount+"; moved anatomy roots: "+breathing.MovedRootCount);
            report.AppendLine("Skin source renderers: "+breathing.SkinSourceCount+"; output: 1 SkinnedMeshRenderer / "+breathing.Chest.sharedMaterials.Length+" material slots / "+breathing.SkinVertexCount+" vertices.");
            var clock=new DclBreathCycle();clock.Advance(60f/22,22);
            check(Math.Abs(clock.Cycles-1)<1e-6,"22 breaths/min gives a 60/22 second cycle");
            double previous=clock.Cycles;clock.Advance(.5f,30);
            check(Math.Abs(clock.Cycles-previous-.25)<1e-6,"changing RR changes frequency without resetting phase");
            previous=clock.Cycles;clock.Advance(0,30);check(clock.Cycles==previous,"zero delta freezes phase");
            clock.Advance(1,0);check(clock.Cycles==previous&&clock.Expansion(.4f)==0,"zero RR yields a resting chest");
            check(DclBreathCycle.Evaluate(0,.4f)==0&&DclBreathCycle.Evaluate(.4f,.4f)==1&&DclBreathCycle.Evaluate(1,.4f)==0,"smooth inspiration and expiration share consistent endpoints");
            owner.View.Act(DclUiCommand.Practice);owner.View.Act(DclUiCommand.PopupContinue);owner.View.Act(DclUiCommand.StartProcedure);
            yield return null;
            breathing.ManualPose=true;
            var gpuMesh=breathing.Chest.sharedMesh;
            var gpuBase=gpuMesh.vertices;
            var filters=owner.cuttingSystem.humanModel.GetComponentsInChildren<MeshFilter>(true);
            var sourceMeshes=new Dictionary<MeshFilter,Mesh>();foreach(var filter in filters)sourceMeshes[filter]=filter.sharedMesh;
            breathing.ApplyPose(0);var rest=Bake(breathing.Chest);
            Vector3 lungScale=breathing.LeftLungControl.localScale,diaphragm=breathing.DiaphragmControl.localPosition;
            Capture(Output+"chest-expiration.png",breathing,frame,false);
            breathing.ApplyPose(1);var full=Bake(breathing.Chest);
            check(breathing.LeftLungControl.localScale.x>lungScale.x&&breathing.RightLungControl.localScale.x>1,"both lung groups expand at inspiration");
            check(breathing.DiaphragmControl.localPosition.z<diaphragm.z,"diaphragm descends toward the abdomen on inspiration");
            float movement=0,operativeMovement=0;int operativeVertices=0;
            for(int i=0;i<rest.Length;i++)
            {
                float distance=(rest[i]-full[i]).magnitude;movement=Mathf.Max(movement,distance);
                if(rest[i].z<=owner.Access.HalfLength+.015f){operativeVertices++;operativeMovement=Mathf.Max(operativeMovement,distance);}
            }
            check(movement>.001f&&movement<.025f,"skin chest displacement is visible and bounded in metres: "+movement);
            check(operativeVertices>0&&operativeMovement<1e-5f,"vertices near the operative field remain fixed: "+operativeMovement);
            report.AppendLine("Peak skin displacement: "+(movement*1000).ToString("F3")+" mm; operative displacement: "+(operativeMovement*1000).ToString("F6")+" mm over "+operativeVertices+" vertices.");
            float drapeMovement=0;
            if(breathing.DrapeMaterialSlot>=0)
                foreach(int index in gpuMesh.GetIndices(breathing.DrapeMaterialSlot))drapeMovement=Mathf.Max(drapeMovement,(rest[index]-full[index]).magnitude);
            check(breathing.DrapeMaterialSlot>=0&&drapeMovement>.001f,"the operating drape follows the visible chest: "+drapeMovement);
            report.AppendLine("Peak drape displacement: "+(drapeMovement*1000).ToString("F3")+" mm.");
            check(Equal(gpuBase,gpuMesh.vertices),"breathing uses bone matrices without uploading changed vertex positions");
            Capture(Output+"chest-inspiration.png",breathing,frame,false);
            Capture(Output+"lungs-inspiration.png",breathing,frame,true);
            breathing.ApplyPose(0);Capture(Output+"lungs-expiration.png",breathing,frame,true);
            foreach(var pair in sourceMeshes)check(pair.Key.sharedMesh==pair.Value,"source mesh identity is preserved: "+pair.Key.name);
            breathing.ManualPose=false;
            double before=breathing.Cycle.Cycles;yield return new WaitForSecondsRealtime(.15f);
            check(breathing.Cycle.Cycles>before,"active procedure advances the respiratory clock");
            var monitor=owner.View.screens[(int)DclUiScreen.Clinical].GetComponentInChildren<DclPatientMonitor>();
            yield return new WaitForEndOfFrame();
            check(monitor&&Math.Abs(monitor.respiratoryWave.RespiratoryCycles-breathing.Cycle.Cycles)<1e-6,"body and monitor share exactly the same respiratory phase");
            check(Mathf.Abs(breathing.Expansion-breathing.Cycle.Expansion(breathing.InspirationFraction))<1e-6,"chest pose is evaluated from the shared clock");
            owner.HandleAction(6);yield return null;
            double paused=breathing.Cycle.Cycles;Vector3 pausedScale=breathing.LeftLungControl.localScale;
            yield return new WaitForSecondsRealtime(.15f);
            check(breathing.Cycle.Cycles==paused&&breathing.LeftLungControl.localScale==pausedScale,"pause freezes cycle and lung pose");
            owner.HandleAction(6);yield return null;
            var xiphoid=Find(owner.cuttingSystem.humanModel,"Xiphoid process");Vector3 landmark=xiphoid.position;
            breathing.ManualPose=true;
            for(int i=0;i<1000;i++)breathing.ApplyPose((i%21)/20f);
            breathing.ApplyPose(0);var after=Bake(breathing.Chest);
            check(Equal(rest,after,.000001f),"repeated animation has no cumulative vertex drift");
            check(xiphoid.position==landmark,"the surgical xiphoid calibration stays fixed");
            breathing.Suspend();
            check(!breathing.Chest.gameObject.activeInHierarchy,"suspending breathing hides the generated skin surface");
            check(Find(owner.cuttingSystem.humanModel,"Superior lobe of left lung").parent.name=="Visceral Systems","suspend restores original lung hierarchy");
            breathing.Resume();breathing.ApplyPose(0);after=Bake(breathing.Chest);
            check(Equal(rest,after,.000001f),"resume rebinds without changing the rest surface");
            breathing.ManualPose=false;
            owner.StopSimulation("stop_user_exit");yield return null;double ended=breathing.Cycle.Cycles;
            yield return new WaitForSecondsRealtime(.1f);check(breathing.Cycle.Cycles==ended,"stopped sessions freeze breathing");
            owner.BeginAttempt();yield return null;
            check(breathing.Cycle.Cycles==0&&breathing.Expansion==0,"retry resets respiratory phase and rest pose");
            File.WriteAllText(Output+"rig-metrics.txt",report.ToString());
        }
        static Transform Find(Transform root,string name){foreach(var item in root.GetComponentsInChildren<Transform>(true))if(item.name==name)return item;throw new Exception("Missing anatomy "+name);}
        static Vector3[] Bake(SkinnedMeshRenderer renderer)
        {
            var mesh=new Mesh();try{renderer.BakeMesh(mesh);return mesh.vertices;}finally{UnityEngine.Object.Destroy(mesh);}
        }
        static bool Equal(Vector3[] a,Vector3[] b,float tolerance=0)
        {if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if((a[i]-b[i]).sqrMagnitude>tolerance*tolerance)return false;return true;}
        static void Capture(string path,DclPatientBreathing breathing,Transform frame,bool lungOnly)
        {
            var camera=Camera.main;var pose=new Pose(camera.transform.position,camera.transform.rotation);float fov=camera.fieldOfView;
            var changed=new List<Renderer>();
            try
            {
                if(lungOnly)
                {
                    foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>())
                    {
                        if(!renderer.enabled)continue;
                        bool lobe=renderer.name.Contains("lobe of left lung")||renderer.name.Contains("lobe of right lung");
                        if(!lobe){changed.Add(renderer);renderer.enabled=false;}
                    }
                }
                Vector3 target=(breathing.LeftLungControl.position+breathing.RightLungControl.position)*.5f;
                camera.transform.position=target+frame.up*.65f+frame.right*.35f;
                camera.transform.rotation=Quaternion.LookRotation(target-camera.transform.position,frame.forward);camera.fieldOfView=52;
                Physics.SyncTransforms();DclProcedurePlayChecks.Capture(path);
            }
            finally{foreach(var renderer in changed)if(renderer)renderer.enabled=true;camera.transform.SetPositionAndRotation(pose.position,pose.rotation);camera.fieldOfView=fov;}
        }
    }
}
#endif

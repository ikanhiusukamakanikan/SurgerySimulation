#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;

namespace Surgery
{
    /// <summary>Real patient colliders and Meta pointer events, without requiring tracked hardware.</summary>
    public sealed class DclToolContactPlayChecks : MonoBehaviour
    {
        public Transform patient;
        int assertions;
        int physicsErrors;
        readonly System.Text.StringBuilder report=new System.Text.StringBuilder();
        sealed class ControllerInputFixture : Oculus.Interaction.Input.IController
        {
            public bool pressed;
            public Oculus.Interaction.Input.Handedness Handedness=>Oculus.Interaction.Input.Handedness.Right;
            public float Scale=>1;
            public bool IsConnected=>true;
            public bool IsPoseValid=>true;
            public Oculus.Interaction.Input.ControllerInput ControllerInput=>default;
            public bool TryGetPose(out Pose pose){pose=Pose.identity;return true;}
            public bool TryGetPointerPose(out Pose pose){pose=Pose.identity;return true;}
            public bool IsButtonUsageAnyActive(Oculus.Interaction.Input.ControllerButtonUsage usage)=>pressed;
            public bool IsButtonUsageAllActive(Oculus.Interaction.Input.ControllerButtonUsage usage)=>pressed;
            public event Action WhenUpdated{add{}remove{}}
        }
        void Check(bool value,string message){assertions++;report.AppendLine((value?"PASS: ":"FAIL: ")+message);if(!value)throw new Exception(message);}
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
        IEnumerator Start()
        {
            Application.logMessageReceived+=OnLog;
            var tests=Run();
            while(true)
            {
                bool more;
                try{more=tests.MoveNext();}
                catch(Exception e){Application.logMessageReceived-=OnLog;Debug.LogException(e);report.AppendLine(e.ToString());File.WriteAllText("Library/dcl-tool-contact-checks.txt",report.ToString());if(Application.isBatchMode)EditorApplication.Exit(1);yield break;}
                if(!more)break;yield return tests.Current;
            }
            Application.logMessageReceived-=OnLog;
            report.AppendLine("PASS: "+assertions+" anatomy, physical grab and clamp coupling checks.");File.WriteAllText("Library/dcl-tool-contact-checks.txt",report.ToString());Debug.Log(report.ToString());
            if(Application.isBatchMode)EditorApplication.Exit(0);
        }
        void OnLog(string message,string stack,LogType type){if(message.Contains("cleaning the mesh failed"))physicsErrors++;}
        IEnumerator Run()
        {
            var profile=Instantiate(Resources.Load<DclScenarioProfile>("Dcl/Default Scenario"));var art=new DclArt();
            var cutting=gameObject.AddComponent<SurgeryCuttingSystem>();cutting.enabled=false;cutting.humanModel=patient;cutting.enableBleeding=false;
            cutting.skin=cutting.defaultTissue=cutting.bone=ScriptableObject.CreateInstance<TissueProfile>();
            var access=new AbdominalAccessController(art,profile);access.Build(patient,cutting,transform);Physics.SyncTransforms();
            Check(access.SolidAnatomyCount>100,"patient skin and main organs receive solid colliders: "+access.SolidAnatomyCount);
            foreach(string name in new[]{"Liver","Spleen","Stomach","Pancreas","Gallbladder","Kidney.l","Kidney.r","Duodenum","Jejunum","Urinary bladder"})
            {
                var target=patient.GetComponentsInChildren<MeshFilter>().First(f=>f.name==name);
                Check(target.GetComponent<MeshCollider>()&&target.GetComponent<MeshCollider>().enabled,name+" has a solid mesh collider");
            }
            Check(!patient.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.IndexOf("nerve",StringComparison.OrdinalIgnoreCase)>=0).Any(f=>f.GetComponent<MeshCollider>()),"peripheral nerves receive no new colliders");
            Check(access.Skin.GetComponent<MeshCollider>().enabled,"fitted incision skin is solid before opening");
            access.SetOpening(1);Physics.SyncTransforms();
            Check(!access.Skin.GetComponent<MeshCollider>().enabled,"closed skin collider is disabled after retraction");
            var ray=new Ray(access.Frame.TransformPoint(new Vector3(0,0.2f,0)),-access.Frame.up);
            bool invisibleSkin=Physics.RaycastAll(ray,0.2f+access.Depth-0.006f).Any(h=>h.collider.GetComponent<Renderer>()&&h.collider.GetComponent<Renderer>().sharedMaterials.Any(m=>m&&m.name.StartsWith("Skin",StringComparison.OrdinalIgnoreCase))&&!h.transform.IsChildOf(access.Frame));
            Check(!invisibleSkin,"shader-hidden original skin does not block the surgical opening");
            var flaps=access.Frame.Find("Retracted abdominal wall");var flapCollider=flaps.GetComponent<MeshCollider>();
            var mesh=flaps.GetComponent<MeshFilter>().sharedMesh;var triangles=mesh.triangles;int middle=(triangles.Length/6/3)*3;
            var vertices=mesh.vertices;var sample=flaps.TransformPoint((vertices[triangles[middle]]+vertices[triangles[middle+1]]+vertices[triangles[middle+2]])/3);
            Check(flapCollider.Raycast(new Ray(sample+access.Frame.up*0.03f,-access.Frame.up),out _,0.06f),"retracted skin collider follows its visible mesh");

            var ownerGo=new GameObject("Inactive scenario fixture");ownerGo.SetActive(false);var owner=ownerGo.AddComponent<DclScenarioController>();owner.enabled=false;owner.profile=profile;owner.cuttingSystem=cutting;owner.bypassUiForChecks=true;
            Set(owner,"Access",access);Set(owner,"Phase",DclPhase.Pringle);var recorder=new DclSessionRecorder();recorder.Begin(profile,DclMode.Training,DclLanguage.Indonesian);Set(owner,"Recorder",recorder);
            var blood=new CavityBloodReservoir(access,art,profile);Set(owner,"Reservoir",blood);
            var trauma=new DclHemorrhageProcedure(owner,art);Set(owner,"Trauma",trauma);
            var liver=patient.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Liver");var gallbladder=patient.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Gallbladder");
            var gallbladderBefore=liver.transform.InverseTransformPoint(gallbladder.transform.TransformPoint(gallbladder.sharedMesh.bounds.center));
            trauma.Anatomy.Request(0,true);trauma.Anatomy.Tick(2);
            var gallbladderAfter=liver.transform.InverseTransformPoint(gallbladder.transform.TransformPoint(gallbladder.sharedMesh.bounds.center));
            Check(Vector3.Distance(gallbladderBefore,gallbladderAfter)<0.001f,"gallbladder follows the assistant's liver lift");
            var tools=new DclTools(access,blood,art,profile);var tool=trauma.Tool;tool.Show();trauma.Packing.ShowPacking();yield return null;
            var block=GameObject.CreatePrimitive(PrimitiveType.Cube);block.name="Contact test surface";block.transform.SetPositionAndRotation(access.Frame.TransformPoint(new Vector3(2,0,0)),access.Frame.rotation);block.transform.localScale=new Vector3(0.6f,0.02f,0.8f);Physics.SyncTransforms();
            block.GetComponent<BoxCollider>().enabled=false;Destroy(block.GetComponent<BoxCollider>());block.AddComponent<MeshCollider>().sharedMesh=block.GetComponent<MeshFilter>().sharedMesh;
            // Keep automatic phase-4 loading out of the independent body-collision
            // checks while each instrument is moved through the same fixture.
            Set(owner,"Phase",DclPhase.Packing);
            foreach(var item in new[]{tools.Suction,tool.Applier,tool.Clamp,trauma.Packing.Pads[0].item})
            {
                item.gameObject.SetActive(true);var body=item.GetComponent<Rigidbody>();body.interpolation=RigidbodyInterpolation.None;
                var pose=new Pose(block.transform.position+access.Frame.up*0.08f,access.Frame.rotation);DclArt.ResetBody(item.transform,pose);body.isKinematic=true;
                item.grabbable.ProcessPointerEvent(new PointerEvent(731,PointerEventType.Hover,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(731,PointerEventType.Select,pose));
                Check(!body.isKinematic&&item.GetComponent<GrabFreePhysicsTransformer>(),item.name+" wakes a frozen body and uses physical grabbing");
                Check(item.GetComponentsInChildren<Collider>(true).Where(c=>c.attachedRigidbody==body).All(c=>c.isTrigger||!c.enabled),item.name+" turns all its physical colliders into triggers immediately on grab");
                if(item==tools.Suction)
                {
                    item.grabbable.ProcessPointerEvent(new PointerEvent(732,PointerEventType.Hover,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(732,PointerEventType.Select,pose));
                    item.grabbable.ProcessPointerEvent(new PointerEvent(732,PointerEventType.Unselect,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(732,PointerEventType.Unhover,pose));
                    Check(item.GetComponent<Collider>().isTrigger,"releasing one of two grab points leaves the held tool non-solid");
                }
                for(int i=0;i<60;i++)
                {pose.position=block.transform.position+access.Frame.up*Mathf.Lerp(0.08f,-0.04f,Mathf.Clamp01(i/35f));item.grabbable.ProcessPointerEvent(new PointerEvent(731,PointerEventType.Move,pose));yield return new WaitForFixedUpdate();}
                float height=Vector3.Dot(body.position-block.transform.position,access.Frame.up);
                Check(height<0,item.name+" passes through the body surface while held: height="+height.ToString("F4"));
                item.grabbable.ProcessPointerEvent(new PointerEvent(731,PointerEventType.Unselect,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(731,PointerEventType.Unhover,pose));
                Check(!item.GetComponent<Collider>().isTrigger,item.name+" restores its solid collider on release");
                DclArt.ResetBody(item.transform,new Pose(block.transform.position+access.Frame.up*0.08f,access.Frame.rotation));body.isKinematic=false;body.useGravity=true;
                for(int step=0;step<60;step++)yield return new WaitForFixedUpdate();
                height=Vector3.Dot(body.position-block.transform.position,access.Frame.up);
                Check(height>0.009f,item.name+" collides with the body surface again after release: height="+height.ToString("F4"));
                body.isKinematic=true;item.Recover();
            }
            Set(owner,"Phase",DclPhase.Pringle);tool.Reset();tool.Show();tool.Tick(0.02f,true,false);
            Check(tool.State==DclClampState.Tray,"separated tools do not attach just because phase 4 is active");
            var contactParts=new[]{Vector3.zero,new Vector3(0,0,0.15f),new Vector3(0,0,0.32f)};
            var contactNames=new[]{"grip","shaft","tip"};
            for(int part=0;part<contactParts.Length;part++)
            {
                tool.Reset();tool.Show();var applierBody=tool.Applier.GetComponent<Rigidbody>();applierBody.interpolation=RigidbodyInterpolation.None;
                var contactRotation=access.Frame.rotation*Quaternion.Euler(0,part==1?90:180,0);
                var contactPoint=tool.Clamp.GetComponent<BoxCollider>().bounds.center;
                var pose=new Pose(contactPoint+access.Frame.up*0.12f-contactRotation*contactParts[part],contactRotation);
                DclArt.ResetBody(tool.Applier.transform,pose);yield return null;
                var clampBody=tool.Clamp.GetComponent<Rigidbody>();
                if(part==1)
                {
                    var offHand=new Pose(tool.Clamp.transform.position,tool.Clamp.transform.rotation);
                    tool.Clamp.grabbable.ProcessPointerEvent(new PointerEvent(912,PointerEventType.Hover,offHand));
                    tool.Clamp.grabbable.ProcessPointerEvent(new PointerEvent(912,PointerEventType.Select,offHand));
                    clampBody.constraints=RigidbodyConstraints.FreezeAll;
                    Check(tool.Clamp.IsHeld,"shaft contact fixture starts with the clamp held in the other hand");
                }
                tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Hover,pose));
                tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Select,pose));
                // No SetActuator or Tick call: the actual PhysX trigger callback
                // must attach the clamp, even far from the old coupling point.
                for(int step=0;step<90&&tool.State==DclClampState.Tray;step++)
                {
                    pose.position=contactPoint+access.Frame.up*Mathf.Lerp(0.12f,-0.02f,Mathf.Clamp01(step/55f))-contactRotation*contactParts[part];
                    tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Move,pose));yield return new WaitForFixedUpdate();
                }
                Check(tool.State==DclClampState.MountedOpen,"actual "+contactNames[part]+" trigger overlap loads the clamp at an arbitrary angle without actuator input");
                if(part==1)Check(tool.Clamp.grabbable.GrabPoints.Count==0&&!tool.Clamp.grabbable.enabled,"automatic attachment cancels the off-hand clamp grab");
                clampBody.constraints=RigidbodyConstraints.None;
                for(int step=0;step<15;step++)
                {pose.position+=access.Frame.up*0.006f;tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Move,pose));tool.Tick(0.02f,true,false);yield return new WaitForFixedUpdate();}
                Check(tool.State==DclClampState.MountedOpen&&Vector3.Distance(tool.Clamp.transform.position,tool.Candidate.position)<0.001f,"clamp follows the applier and stays attached with no actuator input after "+contactNames[part]+" contact");
                tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Unselect,pose));
                tool.Applier.grabbable.ProcessPointerEvent(new PointerEvent(913,PointerEventType.Unhover,pose));applierBody.isKinematic=true;
            }
            tool.Applier.simulateHeld=true;
            tool.Applier.GetComponent<HeldToolColliders>().RefreshNow();
            var input=new ControllerInputFixture{pressed=true};typeof(DclPringleTool).GetField("selectedInput",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(tool,input);
            var readTrigger=typeof(DclPringleTool).GetMethod("ControllerPressed",BindingFlags.Instance|BindingFlags.NonPublic);
            Check((bool)readTrigger.Invoke(tool,null),"actuator reads a Meta controller trigger without legacy OVRInput");input.pressed=false;
            Check(!(bool)readTrigger.Invoke(tool,null),"releasing the Meta controller trigger clears actuation");
            var updateTrigger=typeof(DclPringleTool).GetMethod("UpdateControllerActuator",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int i=0;i<10;i++)updateTrigger.Invoke(tool,null);
            Check(tool.State==DclClampState.MountedOpen,"idle controller input does not undo automatic attachment");
            Check(Vector3.Distance(tool.Clamp.transform.position,tool.Candidate.position)<0.0001f,"loaded clamp snaps to the actual articulated tip");
            Check(tool.Applier.GetComponentsInChildren<BoxCollider>().Count(c=>c.name.Contains("jaw collision")&&c.isTrigger)==2,"mounted clamp jaws also stay non-solid while the applier is held");
            var badPose=tool.DesiredApplierPose;badPose.position+=access.Frame.right*0.06f;DclArt.ResetBody(tool.Applier.transform,badPose);Physics.SyncTransforms();
            Check(!tool.SetActuator(false)&&tool.State==DclClampState.MountedOpen,"releasing the actuator away from the ghost cannot drop the mounted clamp");
            tool.Applier.simulateHeld=false;tool.Tick(0.02f,true,false);
            Check(tool.State==DclClampState.MountedOpen&&Vector3.Distance(tool.Clamp.transform.position,tool.Candidate.position)<0.001f,"releasing the applier's hand grip also keeps the clamp attached away from its ghost");
            tool.Applier.simulateHeld=true;tool.Applier.GetComponent<HeldToolColliders>().RefreshNow();
            var wrongRotation=access.Frame.rotation*Quaternion.Euler(0,90,0);var wrongGrip=wrongRotation*Quaternion.Inverse(Quaternion.Euler(-65,0,0));
            DclArt.ResetBody(tool.Applier.transform,new Pose(trauma.Anatomy.Pedicle.position+wrongRotation*new Vector3(-0.035f,0,0)-wrongGrip*new Vector3(0,0,0.32f),wrongGrip));
            Check(!tool.SetActuator(false)&&tool.State==DclClampState.MountedOpen,"matching the ghost position with the wrong rotation cannot release the clamp");
            DclArt.ResetBody(tool.Applier.transform,tool.DesiredApplierPose);
            Physics.SyncTransforms();tool.Tick(0.02f,true,false);
            Check(tool.Closed,"matching the placement ghost automatically releases the clamp onto the pedicle");
            Check(Vector3.Distance(tool.Clamp.transform.position,trauma.Anatomy.Pedicle.position)<0.0001f&&Quaternion.Angle(tool.Clamp.transform.rotation,trauma.Anatomy.Pedicle.rotation)<0.001f,"accepted placement snaps exactly to the ghost pose");
            Check(!tool.Clamp.GetComponent<BoxCollider>().isTrigger&&tool.Clamp.GetComponent<BoxCollider>().enabled,"placed and unheld clamp is solid again");
            input.pressed=true;updateTrigger.Invoke(tool,null);Check(tool.Closed,"a trigger held during ghost placement cannot immediately recapture the clamp");input.pressed=false;updateTrigger.Invoke(tool,null);
            tool.Tick(0.02f,true,false);Check(tool.Closed,"closing the jaws does not immediately auto-recapture the clamp");
            DclArt.ResetBody(tool.Applier.transform,new Pose(tool.DesiredApplierPose.position+access.Frame.up*0.2f,tool.DesiredApplierPose.rotation));tool.Tick(0.3f,true,false);
            Check(tool.Detached,"withdrawal keeps the clamp on the pedicle");
            DclArt.ResetBody(tool.Applier.transform,tool.DesiredApplierPose);Physics.SyncTransforms();tool.Tick(0.02f,true,false);
            Check(tool.State==DclClampState.RecapturedOpen,"contact recaptures the closed clamp without a trigger press");
            var badReturn=new Pose(tool.Tray.TransformPoint(new Vector3(0,0.04f,0)),access.Frame.rotation);var badReturnGrip=badReturn.rotation*Quaternion.Inverse(Quaternion.Euler(-65,0,0));
            DclArt.ResetBody(tool.Applier.transform,new Pose(badReturn.position+badReturn.rotation*new Vector3(-0.035f,0,0)-badReturnGrip*new Vector3(0,0,0.32f),badReturnGrip));
            Check(!tool.SetActuator(false)&&tool.State==DclClampState.RecapturedOpen,"being over the tray without matching its return ghost cannot detach the clamp");
            var returned=tool.ReturnPose;var rotation=returned.rotation*Quaternion.Inverse(Quaternion.Euler(-65,0,0));
            DclArt.ResetBody(tool.Applier.transform,new Pose(returned.position+returned.rotation*new Vector3(-0.035f,0,0)-rotation*new Vector3(0,0,0.32f),rotation));
            tool.Tick(0.02f,true,false);Check(tool.State==DclClampState.Tray&&tool.Returned,"matching the return ghost releases the recaptured clamp onto the tray");
            tool.Tick(0.02f,true,false);Check(tool.State==DclClampState.Tray,"tray return stays released until the tools separate");
            DclArt.ResetBody(tool.Applier.transform,new Pose(tool.Applier.transform.position+access.Frame.up*0.2f,rotation));Physics.SyncTransforms();tool.Tick(0.02f,true,false);
            DclArt.ResetBody(tool.Applier.transform,new Pose(tool.Clamp.GetComponent<BoxCollider>().bounds.center,access.Frame.rotation*Quaternion.Euler(0,180,0)));Physics.SyncTransforms();tool.Tick(0.02f,true,false);
            Check(tool.State==DclClampState.MountedOpen,"fresh whole-tool contact can load a returned clamp again");
            tool.Applier.simulateHeld=false;
            Check(physicsErrors==0,"anatomy colliders cook without PhysX mesh errors");
            tools.Dispose();trauma.Dispose();blood.Dispose();access.Restore(true);art.Dispose();
        }
    }
}
#endif

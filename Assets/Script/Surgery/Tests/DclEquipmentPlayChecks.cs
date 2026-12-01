#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Oculus.Interaction;
using UnityEngine;

namespace Surgery
{
    public sealed class DclEquipmentPlayChecks : MonoBehaviour
    {
        public DclSceneEquipment equipment;
        public Transform patient;
        public ScalpelCutter originalScalpel;
        readonly System.Text.StringBuilder report=new System.Text.StringBuilder();
        int assertions,physicsErrors;
        DclTools tools;DclScenarioProfile profile;Transform frame;
        void Check(bool value,string message){assertions++;report.AppendLine((value?"PASS: ":"FAIL: ")+message);if(!value)throw new Exception(message);}
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
        void OnLog(string message,string stack,LogType kind)
        {if((kind==LogType.Error||kind==LogType.Exception||kind==LogType.Warning)&&(message.Contains("cleaning the mesh failed")||message.Contains("convex mesh")||message.Contains("non-convex MeshCollider")||message.Contains("NaN"))){physicsErrors++;report.AppendLine("PHYSICS: "+message);}}
        IEnumerator Start()
        {
            Application.logMessageReceived+=OnLog;var routine=Run();
            while(true)
            {
                object current;
                try{if(!routine.MoveNext())break;current=routine.Current;}
                catch(Exception e){report.AppendLine(e.ToString());File.WriteAllText("Library/dcl-equipment-checks.txt",report.ToString());Debug.LogException(e);Application.logMessageReceived-=OnLog;if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(1);yield break;}
                yield return current;
            }
            report.AppendLine("PASS: "+assertions+" actual MainScene equipment assertions; imported instruments, hand/controller physics grabs, suction calibration and collection, two stable visual hose lines, visible bowl disposal, pause/reset and cleanup. Headset performance not tested.");
            File.WriteAllText("Library/dcl-equipment-checks.txt",report.ToString());Application.logMessageReceived-=OnLog;if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(0);else UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Step(float seconds,bool active=false)
        {for(float t=0;t<seconds;t+=Time.fixedDeltaTime){tools.Tick(active,Time.fixedDeltaTime,profile,null);yield return new WaitForFixedUpdate();}}
        IEnumerator Run()
        {
            profile=Instantiate(Resources.Load<DclScenarioProfile>("Dcl/Default Scenario"));var art=new DclArt();
            var cutting=gameObject.AddComponent<SurgeryCuttingSystem>();cutting.enabled=false;cutting.humanModel=patient;cutting.enableBleeding=false;cutting.skin=cutting.defaultTissue=cutting.bone=ScriptableObject.CreateInstance<TissueProfile>();
            var access=new AbdominalAccessController(art,profile);access.Build(patient,cutting,transform);frame=access.Frame;Physics.SyncTransforms();
            var blood=new CavityBloodReservoir(access,art,profile);tools=new DclTools(access,blood,art,profile,equipment);
            yield return null; // Meta initializes its injected transformers in Start.
            var owner=equipment.GetComponent<DclScenarioController>();owner.scalpel=originalScalpel;Set(owner,"Tools",tools);
            typeof(DclScenarioController).GetMethod("BuildPauseTargets",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(owner,null);
            Check(equipment.Instruments.Count==12&&tools.Items.Length==17,"all 12 SurgicalTools meshes, suction and four clots are managed independently");
            Check(tools.Suction==equipment.Suction&&tools.Disposal==equipment.Bowl.transform,"scene handpiece and metal bowl replace temporary equipment");
            Check(!frame.Find("Instrument cradle")&&!frame.Find("Clot disposal tray")&&!frame.Find("Suction collection canister")&&!frame.Find("Suction hose"),"scene mode creates no old cradle, tray, canister or hose line");
            Check(originalScalpel&&originalScalpel.bladeTip&&originalScalpel.bladeHeel,"original cutting scalpel retains its calibrated blade markers");
            var fixedContainer=equipment.container.localToWorldMatrix;var fixedConnector=equipment.connector.localToWorldMatrix;
            Check(!equipment.container.GetComponent<Rigidbody>()||equipment.container.GetComponent<Rigidbody>().isKinematic,"collection container stays fixed");
            Check(!equipment.connector.GetComponent<Rigidbody>()||equipment.connector.GetComponent<Rigidbody>().isKinematic,"machine connector stays fixed");
            foreach(var item in equipment.Instruments.Concat(new[]{tools.Suction}))
            {
                Check(item.grabbable&&item.GetComponent<GrabInteractable>()&&item.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>(),item.name+" supports hand and controller grabs");
                Check(!item.GetComponentInChildren<ScalpelCutter>(),item.name+" has no mesh-cutting component");
                Check(item.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials).All(m=>m&&m.shader&&m.shader.name.StartsWith("Universal Render Pipeline/")),item.name+" uses URP-compatible materials");
                Check(Vector3.Distance(item.transform.position,item.GetComponentInChildren<MeshRenderer>().bounds.center)<.002f,item.name+" pickup pivot is centred on its visible mesh");
                var pose=new Pose(item.transform.position,item.transform.rotation);var body=item.GetComponent<Rigidbody>();body.isKinematic=true;
                item.grabbable.ProcessPointerEvent(new PointerEvent(901,PointerEventType.Hover,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(901,PointerEventType.Select,pose));
                Check(item.IsHeld&&!body.isKinematic,item.name+" wakes its body on pickup");
                Check(item.GetComponentsInChildren<Collider>().Where(c=>c.attachedRigidbody==body).All(c=>c.isTrigger||!c.enabled),item.name+" uses the scalpel's held-collider policy");
                item.grabbable.ProcessPointerEvent(new PointerEvent(901,PointerEventType.Unselect,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(901,PointerEventType.Unhover,pose));item.Recover();
                Check(!item.IsHeld&&item.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger),item.name+" restores solid collision on release");
            }
            Check(equipment.Hoses.Count==2&&equipment.Hoses[0].start==equipment.suctionEnd&&equipment.Hoses[0].end==equipment.containerStart&&equipment.Hoses[1].start==equipment.containerEnd&&equipment.Hoses[1].end==equipment.connectorEnd,"both hoses connect the four named markers");
            Check(profile.suctionHoseMaterial&&profile.suctionHoseMaterial.name=="White matter"&&equipment.Hoses.All(h=>h.Line&&h.Line.sharedMaterial==profile.suctionHoseMaterial),"both hose LineRenderers use the supplied White matter material");
            Check(equipment.Hoses.All(h=>h.GetComponentsInChildren<Collider>(true).Length==0&&h.GetComponentsInChildren<Rigidbody>(true).Length==0&&h.GetComponentsInChildren<MeshFilter>(true).Length==0),"hose lines have no collision probes, physics bodies or simulated tube meshes");
            Check(tools.Suction.GetComponents<Joint>().Length==0,"hoses impose no joint or reach constraint on the handpiece");
            Check(Vector3.Dot((tools.Suction.tip.position-equipment.suctionEnd.position).normalized,tools.Suction.tip.forward)>.8f,"working suction end faces away from the hose connector");
            foreach(var tick in Relay(Step(1.5f)))yield return tick;
            Check(equipment.Instruments.All(i=>i.transform.position.y>1.35f),"released imported tools rest on the existing surgical table");
            Check(equipment.container.localToWorldMatrix==fixedContainer&&equipment.connector.localToWorldMatrix==fixedConnector,"neither fixed machine part moves during physics");
            Capture("Library/equipment-overview.png");
            var suction=tools.Suction;var suctionBody=SuctionBody(suction);SuctionHold(suction,true);suctionBody.isKinematic=true;
            var far=suctionBody.position+Vector3.left*2.5f+Vector3.up*.4f;DclArt.ResetBody(suction.transform,new Pose(far,suction.transform.rotation));
            foreach(var tick in Relay(Step(.35f)))yield return tick;
            Check(Vector3.Distance(suction.transform.position,far)<.001f,"moving beyond initial hose length leaves suction reach unrestricted");
            foreach(var h in equipment.Hoses)
            {
                Check(Vector3.Distance(h.GetPoint(0),h.start.position)<.001f&&Vector3.Distance(h.GetPoint(h.PointCount-1),h.end.position)<.001f,"hose endpoints remain attached after large handpiece movement");
                for(int i=0;i<h.PointCount;i++){var p=h.GetPoint(i);Check(!float.IsNaN(p.x)&&!float.IsInfinity(p.x)&&!float.IsNaN(p.y)&&!float.IsNaN(p.z),"hose positions remain finite");}
            }
            var curve=equipment.Hoses[0];var stable=Enumerable.Range(0,curve.PointCount).Select(curve.GetPoint).ToArray();
            var obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);obstacle.name="Visual hose overlap regression";obstacle.transform.position=curve.GetPoint(curve.PointCount/2);obstacle.transform.localScale=Vector3.one*.3f;Physics.SyncTransforms();
            foreach(var tick in Relay(Step(.3f)))yield return tick;
            Check(stable.Select((point,i)=>Vector3.Distance(point,curve.GetPoint(i))<.00001f).All(v=>v),"overlapping solid geometry and elapsed physics time never push or launch a hose line");Destroy(obstacle);
            SuctionHold(suction,false);tools.Recover();
            Check(equipment.Hoses.All(h=>Vector3.Distance(h.GetPoint(0),h.start.position)<.001f&&Vector3.Distance(h.GetPoint(h.PointCount-1),h.end.position)<.001f),"recovering the handpiece immediately restores both hose endpoints");
            access.SetOpening(1);blood.SetVisible(true);SuctionHold(suction,true);suctionBody.isKinematic=true;
            float before=blood.Remaining;bool collected=false;
            for(int i=0;i<blood.Liquid.ParticleCount&&!collected;i+=17)
            {
                var desired=Quaternion.LookRotation(-frame.up,frame.forward);var rotation=desired*Quaternion.Inverse(suction.tip.localRotation);var point=frame.TransformPoint(blood.Liquid.GetParticlePosition(i));
                DclArt.ResetBody(suction.transform,new Pose(point-rotation*suction.tip.localPosition,rotation));Physics.SyncTransforms();tools.Tick(true,.04f,profile,null);collected=blood.Remaining<before;
            }
            Check(collected&&tools.State==SuctionState.Fluid,"new scene handpiece actually collects particle blood");
            Check(equipment.bloodFill.gameObject.activeSelf,"the imported BloodFill mesh shows collected blood");
            Check(Mathf.Abs(blood.Initial+blood.Added-blood.Removed-blood.Remaining-blood.Spilled)<.001f,"new suction preserves the fluid ledger");
            SuctionHold(suction,false);tools.Recover();tools.ShowClots(true);
            for(int i=0;i<tools.Clots.Length;i++)
            {
                var bounds=equipment.BowlBounds;int up=equipment.BowlUpAxis,x=(up+1)%3,z=(up+2)%3;var local=bounds.center;local[up]+=equipment.BowlUpSign*(bounds.extents[up]+.008f);local[x]+=(i%2==0?-1:1)*.016f;local[z]+=(i/2==0?-1:1)*.016f;
                var clot=tools.Clots[i];DclArt.ResetBody(clot.transform,new Pose(tools.Disposal.TransformPoint(local),Quaternion.identity));clot.GetComponent<Rigidbody>().isKinematic=false;clot.GetComponent<Rigidbody>().useGravity=true;
            }
            foreach(var tick in Relay(Step(2,true)))yield return tick;
            Check(tools.DisposedCount==4,"dropping all four clots into the metal bowl completes disposal accounting");
            Check(tools.Clots.All(c=>c.gameObject.activeInHierarchy&&c.InteractionLocked&&c.transform.parent==tools.Disposal),"the original clot meshes stay visible and settle in the bowl");
            Capture("Library/equipment-bowl.png",true);
            var relative=tools.Clots.Select(c=>c.transform.localPosition).ToArray();DclArt.ResetBody(tools.Disposal,new Pose(tools.Disposal.position+Vector3.up*.1f,tools.Disposal.rotation));
            foreach(var tick in Relay(Step(.2f,true)))yield return tick;
            Check(tools.Clots.Select((c,i)=>Vector3.Distance(c.transform.localPosition,relative[i])<.001f).All(v=>v)&&tools.DisposedCount==4,"moving the bowl carries its contents and never counts a clot twice");
            owner.profile=profile;owner.cuttingSystem=cutting;owner.bypassUiForChecks=true;
            var recorder=new DclSessionRecorder();recorder.Begin(profile,DclMode.Training,DclLanguage.English);Set(owner,"Tools",tools);Set(owner,"Access",access);Set(owner,"Reservoir",blood);Set(owner,"Recorder",recorder);
            var ui=FindObjectsByType<DclProcedureUi>(FindObjectsInactive.Include).First();Set(ui,"Scenario",owner);
            var setGrabs=typeof(DclProcedureUi).GetMethod("SetGrabs",BindingFlags.Instance|BindingFlags.NonPublic);setGrabs.Invoke(ui,new object[]{false});
            Check(equipment.Instruments.All(i=>!i.GetComponent<GrabInteractable>().enabled),"main-menu/UI gating disables the new instruments even during initial binding");
            setGrabs.Invoke(ui,new object[]{true});Check(equipment.Instruments.All(i=>i.GetComponent<GrabInteractable>().enabled),"returning to clinical UI enables the imported tools");
            Check(tools.Clots.All(c=>!c.grabbable.enabled&&!c.GetComponent<GrabInteractable>().enabled),"UI transitions never unlock collected clots nested under the bowl");
            Set(owner,"Ready",true);
            var snapshots=tools.Items.Select(i=>i.transform.position).ToArray();var updatePause=typeof(DclScenarioController).GetMethod("UpdatePauseState",BindingFlags.Instance|BindingFlags.NonPublic);
            var manualPause=typeof(DclScenarioController).GetField("manualPause",BindingFlags.Instance|BindingFlags.NonPublic);
            manualPause.SetValue(owner,true);updatePause.Invoke(owner,null);tools.Tick(false,0,profile,null);
            equipment.Bowl.transform.position+=Vector3.right*.3f;equipment.Instruments[1].transform.position+=Vector3.up*.2f;
            manualPause.SetValue(owner,false);updatePause.Invoke(owner,null);
            Check(tools.Items.Select((item,i)=>Vector3.Distance(item.transform.position,snapshots[i])<.001f).All(v=>v),"pause/resume restores every tool and the bowl's child clots in parent-first order");
            Set(owner,"Ready",false);Set(ui,"Scenario",null);
            tools.Reset();Check(tools.DisposedCount==0&&tools.Clots.All(c=>!c.InteractionLocked&&!c.gameObject.activeSelf&&c.transform.parent==frame),"restart empties the bowl and restores the four reusable clots");
            Check(equipment.Instruments.All(i=>Vector3.Distance(i.transform.position,i.Home.position)<.002f),"restart restores every imported instrument and bowl to its authored place");
            Check(physicsErrors==0,"all imported and compound colliders cook without physics errors");
            tools.Dispose();blood.Dispose();access.Restore(true);yield return null;art.Dispose();
            Check(equipment.surgicalTools.Find("Bowl")&&equipment.surgicalTools.Find("Clamp"),"cleanup restores the original FBX hierarchy");
        }
        static Rigidbody SuctionBody(DclGrabItem item)=>item.GetComponent<Rigidbody>();
        static void SuctionHold(DclGrabItem item,bool held){item.simulateHeld=held;item.GetComponent<HeldToolColliders>().RefreshNow();}
        static System.Collections.Generic.IEnumerable<object> Relay(IEnumerator routine){while(routine.MoveNext())yield return routine.Current;}
        void Capture(string path,bool bowl=false)
        {
            var hidden=FindObjectsByType<Renderer>().Where(r=>r.enabled&&!r.transform.IsChildOf(equipment.surgicalTools)&&!r.transform.IsChildOf(equipment.suctionMachine)&&!r.GetComponentInParent<DclHoseLine>()).ToArray();foreach(var r in hidden)r.enabled=false;
            var camera=new GameObject("Equipment preview camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();camera.transform.position=new Vector3(-2.45f,2.55f,-.45f);camera.transform.LookAt(new Vector3(-1.42f,1.4f,.43f));camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.fieldOfView=55;
            if(bowl){camera.transform.position=equipment.Bowl.transform.position+new Vector3(-.18f,.25f,-.18f);camera.transform.LookAt(equipment.Bowl.transform.position);camera.fieldOfView=40;}
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.045f,.055f);
            var light=new GameObject("Equipment preview light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(50,-30,0);RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray*.5f;
            var environment=new Cubemap(8,TextureFormat.RGBAHalf,false);for(int face=0;face<6;face++){var pixels=new Color[64];for(int i=0;i<pixels.Length;i++)pixels[i]=face==2?Color.white*.9f:face==3?Color.gray*.2f:new Color(.4f,.45f,.5f);environment.SetPixels(pixels,(CubemapFace)face);}environment.Apply();RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=environment;
            var target=new RenderTexture(1400,1000,24);target.Create();camera.targetTexture=target;camera.Render();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(1400,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,1000),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=previous;target.Release();Destroy(image);Destroy(target);
            foreach(var r in hidden)if(r)r.enabled=true;
        }
    }
}
#endif

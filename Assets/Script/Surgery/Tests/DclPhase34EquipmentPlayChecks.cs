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
    public sealed class DclPhase34EquipmentPlayChecks : MonoBehaviour
    {
        public DclScenarioController owner;
        public Transform patient;
        public ScalpelCutter scalpel;
        readonly System.Text.StringBuilder report=new System.Text.StringBuilder();
        int assertions,physicsErrors;
        DclPackingSystem packing;DclHemorrhageProcedure trauma;DclTools tools;DclArt art;
        static void Set(object target,string name,object value)=>target.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
        void Check(bool value,string message){assertions++;report.AppendLine((value?"PASS: ":"FAIL: ")+message);if(!value)throw new Exception(message);}
        void Log(string message,string stack,LogType kind){if((kind==LogType.Error||kind==LogType.Exception||kind==LogType.Warning)&&(message.Contains("cleaning the mesh failed")||message.Contains("convex mesh")||message.Contains("non-convex MeshCollider")||message.Contains("NaN"))){physicsErrors++;report.AppendLine("PHYSICS: "+message);}}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Log;var routine=Run();
            while(true){object current;try{if(!routine.MoveNext())break;current=routine.Current;}catch(Exception e){report.AppendLine(e.ToString());File.WriteAllText("Library/dcl-phase34-equipment-checks.txt",report.ToString());Debug.LogException(e);if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(1);yield break;}yield return current;}
            report.AppendLine("PASS: "+assertions+" imported phase 3/4 equipment assertions; continuous Meta grab, capped unlimited supply, effective/held protection, thin-pad contacts, quadrant staining, animated clamp, pause/reset and cleanup. Headset performance not tested.");
            File.WriteAllText("Library/dcl-phase34-equipment-checks.txt",report.ToString());Application.logMessageReceived-=Log;if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(0);else UnityEditor.EditorApplication.isPlaying=false;
        }
        void Select(DclPackingPad pad,int pointer)
        {var pose=new Pose(pad.transform.position,pad.transform.rotation);pad.item.grabbable.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Hover,pose));pad.item.grabbable.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Select,pose));}
        void Release(DclPackingPad pad,int pointer)
        {var pose=new Pose(pad.transform.position,pad.transform.rotation);pad.item.grabbable.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Unselect,pose));pad.item.grabbable.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Unhover,pose));var body=pad.GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;}
        void Tick(float seconds){for(float t=0;t<seconds;t+=.02f)packing.Tick(.02f,true,false,false,(a,b)=>owner.Recorder.Log(owner.Phase,a,b));}
        IEnumerator Run()
        {
            var profile=Instantiate(Resources.Load<DclScenarioProfile>("Dcl/Default Scenario"));art=new DclArt(profile.assistantGloveMaterial);gameObject.AddComponent<AudioListener>();owner.profile=profile;owner.scalpel=scalpel;owner.bypassUiForChecks=true;
            var cutting=gameObject.AddComponent<SurgeryCuttingSystem>();cutting.enabled=false;cutting.humanModel=patient;cutting.enableBleeding=false;cutting.skin=cutting.defaultTissue=cutting.bone=ScriptableObject.CreateInstance<TissueProfile>();owner.cuttingSystem=cutting;
            var access=new AbdominalAccessController(art,profile);access.Build(patient,cutting,transform);access.SetOpening(1);Physics.SyncTransforms();Set(owner,"Access",access);
            var opening=access.OpeningAssistance;
            var playerMaterials=gameObject.scene.GetRootGameObjects().Where(r=>r.name=="Camera Rig").SelectMany(r=>r.GetComponentsInChildren<Renderer>(true)).ToDictionary(r=>r,r=>r.sharedMaterials);
            Check(opening!=null&&opening.Hands.All(h=>h.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length>0),"phase-1/2 opening uses two actual Oculus hand skeletons");
            Check(profile.assistantGloveMaterial&&opening.Hands.All(h=>h.GetComponentsInChildren<Renderer>(true).All(r=>r.sharedMaterial==profile.assistantGloveMaterial)),"both opening hands use the exact supplied PlasticSurgery material; profile="+profile.assistantGloveMaterial?.name+", art="+art.glove?.name+", renderers="+string.Join(",",opening.Hands.SelectMany(h=>h.GetComponentsInChildren<Renderer>(true)).Select(r=>r.name+":"+r.sharedMaterial?.name)));
            Check(opening.Roots.SelectMany(r=>r.GetComponentsInChildren<MeshFilter>(true)).Count(f=>f.sharedMesh==opening.SourceMesh)==2,"opening retractors are two copies of the authored Langenbeck mesh");
            Check(opening.Roots.All(r=>r.GetComponentsInChildren<Collider>(true).Length==0&&r.GetComponentsInChildren<DclGrabItem>(true).Length==0),"assistant retractor copies have no duplicate grab bodies or blocking colliders");
            access.SetOpening(.2f);float narrow=Vector3.Distance(opening.BladeTips[0].position,opening.BladeTips[1].position);access.SetOpening(.85f);
            Check(Vector3.Distance(opening.BladeTips[0].position,opening.BladeTips[1].position)>narrow,"the new retractor blades follow the outward abdominal-opening animation");
            for(int side=0;side<2;side++)Check(Vector3.Dot(opening.Grips[side].position-opening.BladeTips[side].position,access.Frame.right*(side==0?-1:1))>.1f,"Langenbeck handle points outward on side "+side);
            yield return null; // Let skinning and the SRP material cache observe the newly assigned glove material.
            var openingCentre=(opening.Roots[0].position+opening.Roots[1].position)*.5f;Render(openingCentre+access.Frame.up*.7f-access.Frame.forward*.16f,openingCentre,"Library/opening-oculus-langenbeck.png",55,opening.Roots[0].parent,patient);access.SetOpening(1);
            var blood=new CavityBloodReservoir(access,art,profile);Set(owner,"Reservoir",blood);tools=new DclTools(access,blood,art,profile,owner.GetComponent<DclSceneEquipment>());Set(owner,"Tools",tools);
            var recorder=new DclSessionRecorder();recorder.Begin(profile,DclMode.Training,DclLanguage.English);Set(owner,"Recorder",recorder);
            trauma=new DclHemorrhageProcedure(owner,art);Set(owner,"Trauma",trauma);packing=trauma.Packing;
            Check(tools.Equipment.Instruments.Any(i=>i.name=="RetractorLangenbeck"&&i.grabbable),"the original table Langenbeck remains independently grabbable");
            Check(!packing.UsedTray&&!access.Frame.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Removed pad tray"||t.name=="Removed pad accounting tray"),"removed-pad table and its collider/marker are no longer created");
            Check(!packing.InUsedTray(access.Frame.position),"inventory checks safely handle the removed table");
            Check(trauma.Anatomy.LeftHand.parent.GetComponentsInChildren<Renderer>(true).All(r=>r.sharedMaterial==profile.assistantGloveMaterial),"phase-3/4 helper hands also use PlasticSurgery");
            Check(playerMaterials.All(pair=>pair.Key.sharedMaterials.SequenceEqual(pair.Value)),"the player's existing hand/rig materials are untouched");
            typeof(DclScenarioController).GetMethod("BuildPauseTargets",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(owner,null);Set(owner,"Ready",true);
            var equipment=owner.GetComponent<DclPhase34Equipment>();var openPosition=equipment.clampTop.localPosition;var openRotation=equipment.clampTop.localRotation;var bottomPosition=equipment.clampBottom.localPosition;
            Check(packing.UsesSupply&&packing.Pads.Length==21&&packing.IssuedCount==0,"pool holds twenty issued pads plus one invisible grab receiver, with no pre-summoned pads");
            Set(owner,"Phase",DclPhase.Evacuation);packing.ShowPacking();packing.RefreshSupply();Check(!packing.ReadyPad,"source cannot issue pads during phase 2");
            var fat=patient.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name=="Greater omentum");var fatPose=fat.transform.localToWorldMatrix;var fatRenderer=fat.GetComponent<MeshRenderer>();var fatMaterials=fatRenderer.sharedMaterials;
            blood.SetVisible(true);blood.Tick(0);Check(fatRenderer.enabled&&trauma.Anatomy.OmentumFade.Visibility==1,"omentum is fully visible before entry to phase 3");
            Set(owner,"Phase",DclPhase.Packing);trauma.BeginPacking();
            Check(trauma.Anatomy.AssistantVisible,"both assistant hands appear as phase 3 starts, before the first pad grab");
            yield return null;while(!owner.ClinicalActive)yield return null;packing.RefreshSupply();yield return null;
            var anatomy=trauma.Anatomy;
            var cache=new CavityBloodAnatomy(access);cache.RefreshMovingAnatomy();int cacheVersion=(int)typeof(CavityBloodAnatomy).GetField("version",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(cache);
            anatomy.Tick(profile.omentumFadeSeconds*.5f);blood.Tick(0);cache.RefreshMovingAnatomy();cacheVersion=(int)typeof(CavityBloodAnatomy).GetField("version",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(cache);
            Check(anatomy.OmentumFade.Visibility>.3f&&anatomy.OmentumFade.Visibility<.7f&&fatRenderer.enabled,"omentum fades gradually while remaining visible halfway through the transition");
            Check(fat.transform.localToWorldMatrix==fatPose,"greater omentum never translates, rotates or shrinks while fading");
            Check(!anatomy.ReadyForPlacement&&anatomy.Moving,"placement waits for the initial exposure/fade to finish");
            Check(fatRenderer.sharedMaterials.All(m=>Mathf.Abs(m.GetFloat("_DclTissueVisibility")-anatomy.OmentumFade.Visibility)<.001f),"blood tint updates preserve the independent organ-fade parameter");
            var decals=access.Frame.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name=="Greater omentum blood decals");
            if(decals){var block=new MaterialPropertyBlock();decals.GetPropertyBlock(block);Check(Mathf.Abs(block.GetFloat("_DclTissueVisibility")-anatomy.OmentumFade.Visibility)<.001f,"omentum blood splatters fade with the organ instead of floating in place");}
            float fadePaused=anatomy.OmentumFade.Visibility;anatomy.Tick(0);Check(anatomy.OmentumFade.Visibility==fadePaused,"pause freezes the organ fade");
            Render(openingCentre+access.Frame.up*.7f-access.Frame.forward*.16f,openingCentre,"Library/omentum-half-faded.png",55,anatomy.LeftHand.parent,patient);
            anatomy.Tick(profile.omentumFadeSeconds*.6f);blood.Tick(0);cache.RefreshMovingAnatomy();
            Check(anatomy.OmentumFade.Visibility==0&&!fatRenderer.enabled&&fat.GetComponents<Collider>().All(c=>!c.enabled),"fully faded omentum leaves no visible surface or invisible collision");
            Check(fat.transform.localToWorldMatrix==fatPose,"omentum finishes fading at its exact original pose");
            Check((int)typeof(CavityBloodAnatomy).GetField("version",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(cache)>cacheVersion,"blood-contact heights invalidate when the hidden collider is disabled");
            Check(!decals||!decals.enabled,"blood splatters stop rendering with the hidden omentum");
            Check(!UnityEditor.ShaderUtil.ShaderHasError(Resources.Load<Material>("Dcl/Tissue Fade").shader),"the fading anatomy shader compiles for the active URP renderer");
            Render(openingCentre+access.Frame.up*.7f-access.Frame.forward*.16f,openingCentre,"Library/omentum-hidden.png",55,anatomy.LeftHand.parent,patient);
            for(int region=0;region<4;region++)
            {
                anatomy.Request(region);for(int frame=0;frame<90;frame++){anatomy.Tick(.1f);if(frame%30==0)yield return null;}
                Check(anatomy.AssistantVisible&&anatomy.LeftHand.gameObject.activeInHierarchy&&anatomy.RightHand.gameObject.activeInHierarchy,"both hands remain visible after prolonged assistance in quadrant "+region);
                Check(Vector3.Dot(anatomy.LeftPalmNormal,access.Frame.up)<-.25f&&Vector3.Dot(anatomy.RightPalmNormal,access.Frame.up)<-.25f,"left and right palms both face the patient in quadrant "+region);
            }
            var handRenderers=anatomy.LeftHand.parent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Check(handRenderers.All(r=>r.enabled&&r.updateWhenOffscreen&&!r.allowOcclusionWhenDynamic),"posed hand skinning continues outside the camera and bypasses dynamic occlusion culling");
            Check(anatomy.LeftHand.parent.GetComponentsInChildren<Animator>(true).All(a=>!a.enabled),"tracking-model Animators cannot reset the assistant's posed skeletons");
            anatomy.Request(0);anatomy.Tick(2);CaptureHands(anatomy,access.Frame,"Library/phase34-assistant-packing.png");
            anatomy.Suspend();anatomy.Tick(1);Check(!anatomy.AssistantVisible,"suspending the scenario keeps assistant visuals hidden");anatomy.Resume();anatomy.Tick(0);Check(anatomy.AssistantVisible,"resuming restores both helper hands without restarting their access animation");
            while(!owner.ClinicalActive)yield return null;
            var first=packing.ReadyPad;Check(first&&first.GetComponent<GrabInteractable>().enabled&&first.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>().enabled,"spawn area accepts controller and hand grabs in phase 3");
            var sourceScale=equipment.bandageSpawnpoint.GetComponentInChildren<MeshFilter>().transform.lossyScale;var actual=first.GetComponentInChildren<MeshFilter>().transform.lossyScale;
            Check(Vector3.Distance(sourceScale,actual)<.001f,"issued mesh size matches the placed bandage examples");
            Check(first.ContactCollider.size.y>=.012f,"thin visual has a generous 12 mm physical/contact thickness");
            Select(first,2101);Check(first.Issued&&first.item.IsHeld&&packing.IssuedCount==1,"grabbing the source issues a bandage already held by the same Meta pointer");
            packing.RefreshSupply();yield return null;Check(packing.ReadyPad!=first&&first.item.IsHeld,"supply refill never releases or transfers the player's current grab");
            Release(first,2101);trauma.Anatomy.Request(0);trauma.Anatomy.Tick(2);
            var target=trauma.Anatomy.PackingTargets[0];DclArt.ResetBody(first.transform,new Pose(target.anchor.position+target.anchor.up*.018f,target.anchor.rotation*Quaternion.Euler(0,65,0)));first.EnteredField=first.WasHeld=true;Tick(.6f);
            Check(first.evidence.effective&&first.Locked,"tilted/yawed thin bandage stabilizes 18 mm above ghost centre and locks without an exact pose");
            Check(!first.GetComponent<GrabInteractable>().enabled,"effective bandage cannot be grabbed again");
            while(!owner.ClinicalActive)yield return null;
            var second=packing.ReadyPad;Select(second,2102);Release(second,2102);packing.RefreshSupply();yield return null;
            trauma.Anatomy.Request(1);trauma.Anatomy.Tick(2);target=trauma.Anatomy.PackingTargets[profile.padsPerQuadrant];DclArt.ResetBody(second.transform,new Pose(target.anchor.position,target.anchor.rotation));second.EnteredField=second.WasHeld=true;Tick(.6f);
            Check(second.evidence.effective&&second.evidence.quadrant==1,"same bandage works on another quadrant");
            float wetBefore=first.Wetness;Tick(7);
            Check(first.Wetness>wetBefore&&second.Wetness>0&&first.Wetness>second.Wetness*2,"effective cloth reddens gradually, with much stronger liver-region saturation");
            var texture=Resources.Load<GameObject>("Dcl/Bandage").GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap");
            Check(first.visuals[0].sharedMaterial.GetTexture("_BaseMap")==texture,"staining preserves the supplied woven fabric texture");CaptureStains(first,second,"Library/phase34-bandage-half-stained.png");Tick(7);
            Check(first.Wetness>.9f&&second.Wetness<=equipment.otherQuadrantBloodiness+.001f,"liver pad reaches a deep red while other quadrants stop at a lighter blood stain");CaptureStains(first,second,"Library/phase34-bandage-staining.png");
            var held=packing.ReadyPad;Select(held,2103);packing.RefreshSupply();yield return null;
            var heldOrder=held.SpawnOrder;
            for(int number=4;number<=23;number++)
            {
                while(!owner.ClinicalActive)yield return null;var pad=packing.ReadyPad;Select(pad,2200+number);Release(pad,2200+number);
                DclArt.ResetBody(pad.transform,new Pose(access.Frame.position+Vector3.right*(1+number*.08f),Quaternion.identity));packing.RefreshSupply();yield return null;
                Check(packing.IssuedCount<=20,"spawn "+number+" stays within twenty issued objects");
            }
            Check(packing.IssuedCount==20&&first.SpawnOrder==1&&second.SpawnOrder==2&&held.SpawnOrder==heldOrder&&held.item.IsHeld,"oldest effective pads and the off-hand's held pad survive replacement");
            var records=packing.Evidence();Check(records.Any(e=>e.recycled&&e.spawnOrder==4)&&!records.Any(e=>e.recycled&&(e.spawnOrder==1||e.spawnOrder==2||e.spawnOrder==3)),"replacement selects the oldest eligible pad and preserves historical evidence");
            Release(held,2103);var next=packing.ReadyPad;Select(next,2300);Release(next,2300);packing.RefreshSupply();yield return null;
            Check(packing.Evidence().Any(e=>e.recycled&&e.spawnOrder==3),"a formerly held old pad becomes eligible after release");
            var pause=typeof(DclScenarioController).GetField("manualPause",BindingFlags.Instance|BindingFlags.NonPublic);pause.SetValue(owner,true);packing.RefreshSupply();Check(!packing.ReadyPad.GetComponent<GrabInteractable>().enabled,"pause disables the supply receiver");float pausedWet=first.Wetness;packing.Tick(0,true,false,false,null);Check(first.Wetness==pausedWet,"staining freezes with active procedure time");pause.SetValue(owner,false);
            Set(owner,"Phase",DclPhase.Pringle);packing.ShowCompression();packing.RefreshSupply();yield return null;Check(packing.ReadyPad.GetComponent<GrabInteractable>().enabled&&packing.CompressionAvailable,"the same supply remains available for phase-4 compression");
            trauma.Anatomy.Request(0,true);trauma.Anatomy.Tick(2);var tool=trauma.Tool;tool.Show();yield return null;
            for(int frame=0;frame<120;frame++){anatomy.Tick(.1f);if(frame%40==0)yield return null;}
            Check(anatomy.AssistantVisible&&Vector3.Dot(anatomy.LeftPalmNormal,access.Frame.up)<-.25f&&Vector3.Dot(anatomy.RightPalmNormal,access.Frame.up)<-.25f,"phase-4 hands stay visible on the lifted liver with both palms facing down");CaptureHands(anatomy,access.Frame,"Library/phase34-assistant-pringle.png");
            tool.Tick(.02f,true,false);Check(tool.State==DclClampState.Tray,"the placed tools never load each other before the player grabs the applier");
            Check(tool.UsesSceneEquipment&&tool.Applier==equipment.Applier&&tool.Clamp==equipment.Clamp,"phase 4 uses the placed ClampApplier and two-part Clamp");
            Check(tool.Applier.GetComponent<GrabInteractable>()&&tool.Clamp.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>(),"new clamp and applier use the established hand/controller mechanics");
            var applierBody=tool.Applier.GetComponent<Rigidbody>();applierBody.isKinematic=true;tool.Applier.simulateHeld=true;
            var collision=tool.Applier.GetComponentsInChildren<Collider>().First(c=>!c.isTrigger);DclArt.ResetBody(tool.Clamp.transform,new Pose(collision.bounds.center,tool.Clamp.transform.rotation));Physics.SyncTransforms();tool.Tick(.02f,true,false);
            Check(tool.State==DclClampState.MountedOpen,"touching the actual imported applier loads the clamp");
            CaptureClamp(tool.Clamp.transform,"Library/phase34-clamp-open.png");
            DclArt.ResetBody(tool.Applier.transform,new Pose(access.Frame.position+Vector3.up,tool.Applier.transform.rotation));tool.Tick(.1f,true,false);Check(tool.Closure==0&&!tool.SetActuator(false),"invalid vessel placement neither closes nor drops the mounted clamp");
            // Enter only the ghost's outer edge at a deliberately wrong rotation, outside the old pose tolerance.
            DclArt.ResetBody(tool.Applier.transform,tool.DesiredApplierPose);Physics.SyncTransforms();
            Check(tool.TouchesVesselGhost(),"the ghost contact query remains active while its visual guide is hidden");
            var vessel=new Pose(anatomy.Pedicle.position,anatomy.Pedicle.rotation);var edgeRotation=vessel.rotation*Quaternion.Euler(0,0,100);
            Pose Grip(Pose clampPose){var rotation=clampPose.rotation*Quaternion.Inverse(equipment.MountRotation);return new Pose(clampPose.position+clampPose.rotation*equipment.ClampMountOffset-rotation*equipment.CouplingPosition,rotation);}
            Pose edge=default;bool found=false;
            for(float distance=.1f;distance>.0125f;distance-=.00025f)
            {var candidate=new Pose(vessel.position-vessel.rotation*Vector3.right*distance,edgeRotation);DclArt.ResetBody(tool.Applier.transform,Grip(candidate));Physics.SyncTransforms();if(tool.TouchesVesselGhost()){edge=candidate;found=true;break;}}
            Check(found&&Vector3.Distance(edge.position,vessel.position)>profile.clampPositionTolerance&&Quaternion.Angle(edge.rotation,vessel.rotation)>profile.clampAngleTolerance,"a tiny edge contact is detected beyond the old distance and rotation limits");
            var separated=edge;separated.position-=vessel.rotation*Vector3.right*.004f;DclArt.ResetBody(tool.Applier.transform,Grip(separated));Physics.SyncTransforms();tool.Tick(.02f,true,false);Check(tool.State==DclClampState.MountedOpen&&!tool.TouchesVesselGhost(),"a small air gap never installs the clamp");
            DclArt.ResetBody(tool.Applier.transform,Grip(edge));Physics.SyncTransforms();pause.SetValue(owner,true);tool.Tick(.02f,true,false);Check(tool.State==DclClampState.MountedOpen,"touching the ghost during pause cannot install the clamp");pause.SetValue(owner,false);
            tool.Tick(.075f,true,false);
            Check(tool.State==DclClampState.ClosedOnPedicle&&tool.Closure>0&&tool.Closure<1&&!tool.Closed,"successful placement starts an animated closure before occlusion is credited");
            Check(Vector3.Distance(tool.Clamp.transform.position,vessel.position)<.0001f&&Quaternion.Angle(tool.Clamp.transform.rotation,vessel.rotation)<.01f&&tool.Quality==1,"the first edge contact immediately seats the clamp correctly on the vessel");
            Check(equipment.clampTop.localPosition.sqrMagnitude>0&&equipment.clampTop.localPosition.sqrMagnitude<openPosition.sqrMagnitude,"upper clamp position visibly interpolates toward zero");
            CaptureClamp(tool.Clamp.transform,"Library/phase34-clamp-closing.png");
            float halfway=tool.Closure;tool.Tick(0,true,false);Check(tool.Closure==halfway,"clamp animation freezes on pause");tool.Tick(.3f,true,false);
            Check(tool.Closed&&equipment.clampTop.localPosition.sqrMagnitude<1e-12f&&Quaternion.Angle(equipment.clampTop.localRotation,Quaternion.identity)<.01f,"closed upper clamp reaches exact local position and rotation zero");
            Check(Vector3.Distance(equipment.clampBottom.localPosition,bottomPosition)<1e-6f,"lower clamp retains its authored transform");
            CaptureClamp(tool.Clamp.transform,"Library/phase34-clamp-closed.png");
            DclArt.ResetBody(tool.Applier.transform,new Pose(access.Frame.position+Vector3.up,tool.Applier.transform.rotation));tool.Tick(.35f,true,false);Check(tool.Detached,"applier withdraws while the animated clamp stays on the vessel");
            // Translate the actual applier collider back onto the detached clamp for recapture.
            var delta=tool.Clamp.GetComponentsInChildren<Collider>().First(c=>c.enabled).bounds.center-collision.bounds.center;DclArt.ResetBody(tool.Applier.transform,new Pose(tool.Applier.transform.position+delta,tool.Applier.transform.rotation));Physics.SyncTransforms();tool.Tick(.02f,true,false);
            Check(tool.State==DclClampState.RecapturedOpen,"contact recaptures the same imported clamp");tool.Tick(.4f,true,false);
            Check(Vector3.Distance(equipment.clampTop.localPosition,openPosition)<1e-6f&&Quaternion.Angle(equipment.clampTop.localRotation,openRotation)<.01f,"removal restores the exact authored open pose");
            var home=tool.ReturnPose;found=false;
            for(float distance=.1f;distance>.0125f;distance-=.00025f)
            {var candidate=new Pose(home.position-home.rotation*Vector3.right*distance,home.rotation*Quaternion.Euler(0,0,100));DclArt.ResetBody(tool.Applier.transform,Grip(candidate));Physics.SyncTransforms();if(tool.TouchesReturnGhost()){found=true;break;}}
            Check(found,"return ghost also accepts a tiny edge contact at a free angle");tool.Tick(.02f,true,false);Check(tool.Returned,"the first return-ghost contact seats the clamp at its authored table location");
            DclArt.ResetBody(tool.Applier.transform,Grip(home));Physics.SyncTransforms();for(int frame=0;frame<20;frame++)tool.Tick(.02f,true,false);Check(tool.Returned&&tool.State==DclClampState.Tray,"continuing into the return ghost never immediately reloads the seated clamp");tool.Applier.simulateHeld=false;
            var recovery=CheckToolRecovery(tool,access.Frame,collision,openPosition,openRotation);while(recovery.MoveNext())yield return recovery.Current;
            packing.Reset();tool.Reset();Check(packing.IssuedCount==0&&!packing.ReadyPad&&packing.Evidence().Length==0,"restart clears spawned inventory, stains and reuse history");
            anatomy.Reset();blood.Reset();Check(fatRenderer.enabled&&anatomy.OmentumFade.Visibility==1&&fatRenderer.sharedMaterials.SequenceEqual(fatMaterials)&&fat.transform.localToWorldMatrix==fatPose,"restart restores the original visible omentum, pose and source materials");
            Check(packing.Pads.All(p=>!p.Locked&&p.Wetness==0&&!p.gameObject.activeSelf),"reset unlocks and hides every pooled bandage");
            Check(physicsErrors==0,"new imported/animated colliders cook without physics errors");Set(owner,"Ready",false);trauma.Dispose();tools.Dispose();blood.Dispose();access.Restore(true);yield return null;art.Dispose();
            Check(equipment.clamp.Find("ClampTop")&&equipment.clampApplier.Find("Applier"),"cleanup restores original scene model hierarchies");
        }
        IEnumerator CheckToolRecovery(DclPringleTool tool,Transform frame,Collider applierCollider,Vector3 openPosition,Quaternion openRotation)
        {
            bool AtHome(DclGrabItem item)=>Vector3.Distance(item.transform.position,item.Home.position)<.0001f&&Quaternion.Angle(item.transform.rotation,item.Home.rotation)<.01f;
            void MoveApplier(Vector3 position)
            {DclArt.ResetBody(tool.Applier.transform,new Pose(position,tool.Applier.transform.rotation));Physics.SyncTransforms();}
            void ContactClamp()
            {
                var collider=tool.Clamp.GetComponentsInChildren<Collider>().First(c=>c.enabled);
                MoveApplier(tool.Applier.transform.position+collider.bounds.center-applierCollider.bounds.center);tool.Tick(.02f,true,false);
            }
            void Load()
            {
                tool.Applier.simulateHeld=true;MoveApplier(frame.position+frame.up*.7f);tool.Tick(.02f,true,false);ContactClamp();
                Check(tool.State==DclClampState.MountedOpen,"recovered clamp can be loaded again through actual tool contact");
            }
            var floor=frame.position-frame.up*1.2f;
            tool.Applier.simulateHeld=true;MoveApplier(frame.position+frame.up*.7f);var heldPosition=tool.Applier.transform.position;
            DclArt.ResetBody(tool.Clamp.transform,new Pose(floor,tool.Clamp.transform.rotation));tool.Tick(.02f,true,false);
            Check(AtHome(tool.Clamp)&&tool.Applier.IsHeld&&tool.Applier.transform.position==heldPosition,"a dropped separate clamp returns without teleporting the held applier");tool.Applier.simulateHeld=false;trauma.Recover();
            Load();var mountedPose=tool.Applier.transform.position;trauma.Recover();
            Check(tool.State==DclClampState.MountedOpen&&tool.Applier.transform.position==mountedPose&&tool.Clamp.transform.IsChildOf(tool.Applier.transform),"Recover tools never pulls a held clamp/applier assembly out of the player's hand");
            tool.Applier.simulateHeld=false;MoveApplier(floor);tool.Tick(0,true,false);
            Check(tool.State==DclClampState.MountedOpen,"zero active time never automatically recovers a dropped assembly");
            var pause=typeof(DclScenarioController).GetField("manualPause",BindingFlags.Instance|BindingFlags.NonPublic);pause.SetValue(owner,true);tool.Tick(.02f,true,false);
            Check(tool.State==DclClampState.MountedOpen,"automatic recovery is suspended during pause");pause.SetValue(owner,false);trauma.Recover();
            Check(tool.State==DclClampState.Tray&&AtHome(tool.Clamp)&&AtHome(tool.Applier)&&!tool.Clamp.transform.IsChildOf(tool.Applier.transform),"Recover tools separates the mounted pair and restores both authored poses");
            Check(tool.Clamp.GetComponent<GrabInteractable>().enabled&&tool.Clamp.grabbable.enabled&&tool.Clamp.GetComponentsInChildren<Collider>().Any(c=>c.enabled),"manual recovery restores clamp pickup and collision after unmounting");
            var equipment=owner.GetComponent<DclPhase34Equipment>();
            Check(Vector3.Distance(equipment.clampTop.localPosition,openPosition)<.00001f&&Quaternion.Angle(equipment.clampTop.localRotation,openRotation)<.01f,"recovery restores the authored open-jaw pose");
            Load();tool.Applier.simulateHeld=false;MoveApplier(floor);tool.Tick(.02f,true,false);
            Check(tool.State==DclClampState.Tray&&AtHome(tool.Clamp)&&AtHome(tool.Applier),"a dropped mounted assembly automatically returns both tools");
            for(int i=0;i<12;i++)yield return new WaitForFixedUpdate();
            Check(AtHome(tool.Clamp)&&AtHome(tool.Applier)&&tool.Clamp.GetComponent<Rigidbody>().isKinematic&&tool.Applier.GetComponent<Rigidbody>().isKinematic,"recovered tools remain parked through subsequent physics steps");
            foreach(var item in new[]{tool.Applier,tool.Clamp})
            {
                var pose=item.Home;item.grabbable.ProcessPointerEvent(new PointerEvent(2701,PointerEventType.Hover,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(2701,PointerEventType.Select,pose));
                Check(item.IsHeld&&!item.GetComponent<Rigidbody>().isKinematic,"parked "+item.name+" wakes on a real Meta select");
                item.grabbable.ProcessPointerEvent(new PointerEvent(2701,PointerEventType.Unselect,pose));item.grabbable.ProcessPointerEvent(new PointerEvent(2701,PointerEventType.Unhover,pose));
            }
            trauma.Recover();Load();DclArt.ResetBody(tool.Applier.transform,tool.DesiredApplierPose);Physics.SyncTransforms();tool.Tick(.4f,true,false);
            MoveApplier(frame.position+frame.up*.7f);tool.Tick(.35f,true,false);Check(tool.Detached,"recovered clamp can still be applied and left on the vessel");
            tool.Applier.simulateHeld=false;MoveApplier(floor);var vesselPose=tool.Clamp.transform.localToWorldMatrix;float occlusion=tool.OcclusionSeconds;trauma.Recover();
            Check(AtHome(tool.Applier)&&tool.Closed&&tool.Clamp.transform.localToWorldMatrix==vesselPose&&tool.OcclusionSeconds==occlusion,"Recover tools restores the dropped applier while preserving vessel attachment and occlusion history");
            tool.Applier.simulateHeld=true;ContactClamp();Check(tool.State==DclClampState.RecapturedOpen,"the recovered applier can recapture the vessel clamp");
            tool.Applier.simulateHeld=false;MoveApplier(floor);tool.Tick(.02f,true,false);
            Check(tool.Returned&&AtHome(tool.Clamp)&&AtHome(tool.Applier)&&tool.Closure==0,"a dropped recaptured assembly returns separately with the clamp open");
        }
        void CaptureStains(DclPackingPad liver,DclPackingPad other,string path)
        {
            var root=new GameObject("Stain comparison").transform;root.position=new Vector3(10,10,10);var prefab=Resources.Load<GameObject>("Dcl/Bandage");
            for(int i=0;i<3;i++){var go=Instantiate(prefab,root,false);go.transform.localPosition=new Vector3((i-1)*.09f,0,0);go.transform.localRotation=Quaternion.Euler(90,0,0);if(i>0){var block=new MaterialPropertyBlock();(i==1?other:liver).visuals[0].GetPropertyBlock(block);go.GetComponent<Renderer>().SetPropertyBlock(block);}}
            Render(root.position+new Vector3(0,.28f,-.04f),root.position,path,45,root);Destroy(root.gameObject);
        }
        void CaptureClamp(Transform clamp,string path)
        {var equipment=owner.GetComponent<DclPhase34Equipment>();var root=new GameObject("Clamp preview").transform;root.position=new Vector3(12,10,10);var copy=equipment.CloneClamp(root,"Current clamp pose",equipment.clampTop.GetComponent<Renderer>().sharedMaterial);Render(root.position+new Vector3(-.025f,.035f,-.06f),root.position,path,38,root);Destroy(root.gameObject);}
        void CaptureHands(DclTraumaAnatomy anatomy,Transform frame,string path)
        {var root=anatomy.LeftHand.parent;var centre=(anatomy.LeftHand.position+anatomy.RightHand.position)*.5f;Render(centre+frame.up*.45f-frame.forward*.12f,centre,path,50,root);Render(centre+frame.up*.6f-frame.forward*.17f,centre,path.Replace(".png","-field.png"),55,root,patient);}
        void Render(Vector3 position,Vector3 lookAt,string path,int fov,Transform visible,Transform alsoVisible=null)
        {
            var hidden=FindObjectsByType<Renderer>().Where(r=>r.enabled&&!r.transform.IsChildOf(visible)&&(!alsoVisible||!r.transform.IsChildOf(alsoVisible))).ToArray();foreach(var renderer in hidden)renderer.enabled=false;
            var camera=new GameObject("Phase34 preview camera").AddComponent<Camera>();camera.transform.position=position;camera.transform.LookAt(lookAt);camera.fieldOfView=fov;camera.nearClipPlane=.001f;camera.farClipPlane=30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.05f,.06f);
            var light=new GameObject("Phase34 preview light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.4f;light.shadows=LightShadows.Soft;light.transform.rotation=Quaternion.Euler(45,-30,0);
            var target=new RenderTexture(1400,900,24);target.Create();camera.targetTexture=target;camera.Render();var old=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1400,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());RenderTexture.active=old;camera.targetTexture=null;target.Release();Destroy(camera.gameObject);Destroy(light.gameObject);Destroy(image);Destroy(target);
            foreach(var renderer in hidden)if(renderer)renderer.enabled=true;
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
using Oculus.Interaction;

namespace Surgery
{
    public sealed class DclPackingSystem
    {
        readonly AbdominalAccessController access;
        readonly DclTraumaAnatomy anatomy;
        readonly DclScenarioProfile profile;
        readonly Transform frame;
        readonly GameObject[] ghosts;
        readonly DclPackingTarget compressionTarget;
        readonly DclPackingTarget[] compressionOnly,allTargets;
        readonly bool[] previousHeld;
        readonly bool[] suspendedActive;
        readonly int[] previousPointer;
        readonly string[] previousInput;
        readonly DclScenarioController owner;
        readonly DclPhase34Equipment equipment;
        readonly List<DclPadRecord> retired=new List<DclPadRecord>();
        readonly Transform sample;
        readonly Quaternion visualRotation;
        readonly Vector3 visualScale,visualPosition,padSize;
        readonly DclBandageSupply supplyController;
        bool supplyEnabled,compressionAvailable;
        int spawnSequence;
        public bool UsesSupply=>sample;
        public DclPackingPad ReadyPad {get;private set;}
        public int IssuedCount {get {int count=0;foreach(var pad in Pads)if(pad.Issued)count++;return count;}}
        public Transform SupplyPoint=>equipment?equipment.bandageSpawnpoint:CleanTray;
        public bool CompressionAvailable=>compressionAvailable;
        float ContactAllowance=>UsesSupply?Mathf.Max(profile.padContactOffset,equipment.bandageContactAllowance):profile.padContactOffset;
        public DclPackingPad[] Pads {get;private set;}
        public int[] Counts {get;private set;}=new int[4];
        public string LastFeedback {get;private set;}="pack_ready";
        public int FailedPlacements {get;private set;}
        public string LastObstruction {get;private set;}
        public string LastObstructionDetails {get;private set;}
        public float Quality {get;private set;}
        public bool CompressionEffective {get {foreach(var p in Pads)if(p.evidence.compression&&p.evidence.effective)return true;return false;}}
        public Transform UsedTray {get;private set;}
        public Transform CleanTray {get;private set;}
        public bool InCleanTray(Vector3 point)=>InTray(CleanTray,point,0.14f,0.17f);
        public bool InUsedTray(Vector3 point)=>InTray(UsedTray,point,0.15f,0.14f);
        public bool InAccountingTray(Vector3 point)=>InCleanTray(point)||InUsedTray(point);
        static bool InTray(Transform tray,Vector3 point,float width,float length)
        {if(!tray)return false;var p=tray.InverseTransformPoint(point);return Mathf.Abs(p.x)<width&&Mathf.Abs(p.z)<length&&p.y>-0.01f&&p.y<0.15f;}
        public bool InOperativeField(Vector3 point)
        {var p=frame.InverseTransformPoint(point);return Mathf.Abs(p.x)<access.HalfWidth&&Mathf.Abs(p.z)<access.HalfLength&&p.y<access.Height(p.x,p.z)+0.13f&&p.y>-access.Depth-0.15f;}
        public int NearestQuadrant(Vector3 point)
        {int q=-1;float nearest=0.13f;for(int region=0;region<4;region++){float d=Vector3.Distance(point,anatomy.Regions[region].position);if(d<nearest){nearest=d;q=region;}}return q;}
        public bool AnyHeld {get {foreach(var p in Pads)if(p.item.IsHeld)return true;return false;}}
        public bool Complete
        {
            get {for(int q=0;q<4;q++)if(Counts[q]!=profile.padsPerQuadrant)return false;foreach(var slot in anatomy.PackingTargets)if(slot.occupant<0)return false;return true;}
        }
        public float Effectiveness(int quadrant)
        {int count=0;foreach(var target in anatomy.PackingTargets)if(target.quadrant==quadrant&&target.occupant>=0)count++;return Mathf.Clamp01(count/(float)profile.padsPerQuadrant);}
        public DclPackingSystem(AbdominalAccessController geometry,DclTraumaAnatomy structures,DclArt art,DclScenarioProfile settings,DclScenarioController scenario=null)
        {
            access=geometry;anatomy=structures;profile=settings;frame=access.Frame;owner=scenario;equipment=owner?owner.GetComponent<DclPhase34Equipment>():null;
            if(equipment){equipment.Resolve();if(!equipment.bandageSpawnpoint)throw new InvalidOperationException("Phase 3 requires BandageSpawnpoint.");sample=equipment.bandageSpawnpoint.GetComponentInChildren<MeshFilter>().transform;}
            var visual=UsesSupply?Resources.Load<GameObject>("Dcl/Bandage"):settings.laparotomyPadVisualPrefab?settings.laparotomyPadVisualPrefab:Resources.Load<GameObject>("Dcl/Laparotomy Pad");
            if(!visual)throw new InvalidOperationException("Prepare the DCL phase 3/4 pad prefab first.");
            var clean=UsesSupply?equipment.bandageSpawnpoint:new GameObject("Clean laparotomy pad tray").transform;if(!UsesSupply){clean.SetParent(frame,false);clean.localPosition=new Vector3(0.47f,-0.04f,0.28f);}
            CleanTray=clean;
            if(!UsesSupply)DclArt.Shape(clean,"Clean tray",PrimitiveType.Cube,Vector3.zero,new Vector3(0.24f,0.015f,0.28f),art.tray,true);
            padSize=new Vector3(.058f,.014f,.043f);visualRotation=Quaternion.identity;visualScale=visual.transform.localScale;visualPosition=Vector3.zero;
            if(UsesSupply)
            {
                var bounds=sample.GetComponent<MeshFilter>().sharedMesh.bounds;var scale=sample.lossyScale;
                // The new FBX is a thin X/Y sheet. Canonical pad Y is its surface normal.
                var orientation=Quaternion.LookRotation(Vector3.down,Vector3.forward);visualRotation=Quaternion.Inverse(orientation);visualScale=scale;visualPosition=-(visualRotation*Vector3.Scale(scale,bounds.center));
                padSize=new Vector3(bounds.size.x*Mathf.Abs(scale.x)+.004f,equipment.bandageColliderThickness,bounds.size.y*Mathf.Abs(scale.y)+.004f);
                foreach(var target in anatomy.PackingTargets)target.halfSize=new Vector3((padSize.x-.004f)*.5f,.012f,(padSize.z-.004f)*.5f);
            }
            int count=UsesSupply?equipment.maximumBandages+1:settings.padsPerQuadrant*4+settings.sparePads+1;Pads=new DclPackingPad[count];previousHeld=new bool[count];suspendedActive=new bool[count];previousPointer=new int[count];previousInput=new string[count];
            for(int i=0;i<count;i++)
            {
                var go=new GameObject(UsesSupply?"Pooled bandage "+(i+1):i==count-1?"Hepatic compression pad":"Laparotomy pad "+(i+1));go.SetActive(false);go.transform.SetParent(frame,false);
                go.transform.localPosition=clean.localPosition+new Vector3(i%3*0.07f-0.07f,0.022f,i/3*0.055f-0.0825f);
                var model=UnityEngine.Object.Instantiate(visual,go.transform,false).transform;model.SetLocalPositionAndRotation(visualPosition,visualRotation);model.localScale=visualScale;
                var box=go.AddComponent<BoxCollider>();box.size=padSize;
                var item=go.AddComponent<DclGrabItem>();item.grabbable=DclArt.MakeGrabbable(go,0.025f);
                var pad=go.AddComponent<DclPackingPad>();pad.item=item;pad.evidence.id=i;pad.reservedForCompression=!UsesSupply&&i==count-1;pad.evidence.compression=pad.reservedForCompression;pad.visuals=go.GetComponentsInChildren<Renderer>(true);pad.Issued=!UsesSupply;Pads[i]=pad;
                if(UsesSupply){item.grabbable.WhenPointerEventRaised+=value=>SupplyGrab(pad,value);pad.CleanTint=pad.visuals[0].sharedMaterial.GetColor("_BaseColor");}
                go.SetActive(true);item.SetHome();pad.PreviousPosition=go.transform.position;go.SetActive(false);
            }
            compressionTarget=new DclPackingTarget{quadrant=0,anchor=anatomy.LiverWound};
            if(UsesSupply)compressionTarget.halfSize=anatomy.PackingTargets[0].halfSize;
            compressionOnly=new[]{compressionTarget};allTargets=new DclPackingTarget[anatomy.PackingTargets.Length+1];Array.Copy(anatomy.PackingTargets,allTargets,anatomy.PackingTargets.Length);allTargets[allTargets.Length-1]=compressionTarget;
            ghosts=new GameObject[anatomy.PackingTargets.Length+1];
            for(int i=0;i<ghosts.Length;i++)
            {
                var target=i==ghosts.Length-1?compressionTarget:anatomy.PackingTargets[i];var go=new GameObject("Ghost "+target.anchor.name);go.transform.SetParent(target.anchor,false);var ghostVisual=UnityEngine.Object.Instantiate(visual,go.transform,false).transform;ghostVisual.SetLocalPositionAndRotation(visualPosition,visualRotation);ghostVisual.localScale=visualScale;
                foreach(var c in go.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.sharedMaterial=Resources.Load<Material>("Dcl/Ghost");
                ghosts[i]=go;go.SetActive(false);
            }
            if(UsesSupply){var coordinator=new GameObject("Bandage supply controller");coordinator.transform.SetParent(frame,false);supplyController=coordinator.AddComponent<DclBandageSupply>();supplyController.packing=this;}
        }
        public void ShowPacking(){if(UsesSupply){supplyEnabled=true;RefreshSupply();return;}for(int i=0;i<Pads.Length-1;i++)Pads[i].gameObject.SetActive(true);}
        public void ShowCompression(){compressionAvailable=true;if(!UsesSupply)Pads[Pads.Length-1].gameObject.SetActive(true);}
        DclPackingPad OldestReplaceable()
        {DclPackingPad oldest=null;foreach(var pad in Pads)if(pad.Issued&&!pad.evidence.effective&&!pad.item.IsHeld&&(!oldest||pad.SpawnOrder<oldest.SpawnOrder))oldest=pad;return oldest;}
        public void RefreshSupply()
        {
            if(!UsesSupply)return;
            bool active=supplyEnabled&&owner.ClinicalActive&&(owner.FreeAssessment||owner.Phase==DclPhase.Packing||owner.Phase==DclPhase.Pringle);
            if(!ReadyPad&&active)foreach(var pad in Pads)if(!pad.Issued&&!pad.IsSupply)
            {
                ReadyPad=pad;pad.IsSupply=true;pad.gameObject.name="Bandage supply (grab here)";pad.gameObject.SetActive(true);
                var rotation=sample.rotation*Quaternion.LookRotation(Vector3.down,Vector3.forward);var centre=sample.TransformPoint(sample.GetComponent<MeshFilter>().sharedMesh.bounds.center);
                DclArt.ResetBody(pad.transform,new Pose(centre,rotation));pad.item.SetHome();
                var bounds=new Bounds();bool first=true;
                foreach(var renderer in equipment.bandageSpawnpoint.GetComponentsInChildren<Renderer>())
                    for(int corner=0;corner<8;corner++){var point=pad.transform.InverseTransformPoint(renderer.bounds.center+Vector3.Scale(renderer.bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1)));if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);}
                pad.ContactCollider.center=bounds.center;pad.ContactCollider.size=bounds.size+Vector3.one*.018f;
                foreach(var renderer in pad.visuals)renderer.enabled=false;var body=pad.GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
                break;
            }
            if(!ReadyPad)return;
            bool selectable=active&&(IssuedCount<equipment.maximumBandages||OldestReplaceable());
            ReadyPad.GetComponent<GrabInteractable>().enabled=selectable;ReadyPad.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>().enabled=selectable;
            if(!ReadyPad.item.IsHeld){var body=ReadyPad.GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;DclArt.ResetBody(ReadyPad.transform,ReadyPad.item.Home);}
        }
        void SupplyGrab(DclPackingPad pad,PointerEvent value)
        {
            if(value.Type!=PointerEventType.Select||!pad.IsSupply)return;
            if(!supplyEnabled||!owner.ClinicalActive)return;
            if(IssuedCount>=equipment.maximumBandages)
            {
                var oldest=OldestReplaceable();if(!oldest)return;
                var record=JsonUtility.FromJson<DclPadRecord>(JsonUtility.ToJson(oldest.evidence));record.recycled=true;retired.Add(record);owner.Recorder.Log(owner.Phase,"pad_recycled",oldest.evidence.id.ToString());
                oldest.transform.SetParent(frame,true);oldest.ResetPad();oldest.Issued=false;oldest.IsSupply=false;oldest.gameObject.SetActive(false);
                previousHeld[oldest.evidence.id]=false;previousPointer[oldest.evidence.id]=0;previousInput[oldest.evidence.id]=null;
            }
            pad.IsSupply=false;pad.Issued=true;pad.SpawnOrder=++spawnSequence;pad.evidence.spawnOrder=spawnSequence;pad.gameObject.name="Bandage "+spawnSequence;
            pad.ContactCollider.center=Vector3.zero;pad.ContactCollider.size=padSize;foreach(var renderer in pad.visuals)renderer.enabled=true;
            pad.GetComponent<Rigidbody>().useGravity=true;pad.PreviousPosition=pad.transform.position;ReadyPad=null;
            owner.Recorder.Log(owner.Phase,"pad_spawned",pad.evidence.id.ToString(),spawnSequence.ToString());
        }
        public int RequestedAccessRegion()
        {
            int selected=-1;float nearest=0.23f;
            foreach(var pad in Pads)if(pad.item.IsHeld&&!pad.evidence.compression)
                for(int q=0;q<4;q++){float distance=Vector3.Distance(pad.transform.position,anatomy.Regions[q].position);if(distance<nearest){nearest=distance;selected=q;}}
            return selected;
        }
        bool PathClear(Vector3 from,Vector3 to,DclPackingPad pad)
        {
            var delta=to-from;float length=delta.magnitude;if(length<0.0002f)return true;
            foreach(var c in access.ProtectedOrgans)if(c&&c.enabled&&c.Raycast(new Ray(from,delta/length),out var hit,length+0.0002f)&&hit.distance<=length+0.0002f)
            {
                bool contact=false;
                foreach(var target in anatomy.PackingTargets)
                    if(target.anchor.parent==c.transform&&DclPackingEvaluator.ContactOverlap(pad.ContactCollider,target.anchor,target.halfSize,ContactAllowance)>0&&Vector3.Distance(hit.point,to)<pad.ContactCollider.bounds.extents.magnitude+ContactAllowance)contact=true;
                if(c.transform==anatomy.LiverWound.parent&&DclPackingEvaluator.ContactOverlap(pad.ContactCollider,compressionTarget.anchor,compressionTarget.halfSize,ContactAllowance)>0&&Vector3.Distance(hit.point,to)<pad.ContactCollider.bounds.extents.magnitude+ContactAllowance)contact=true;
                if(contact)continue;
                LastObstruction=c.name;LastObstructionDetails="from="+frame.InverseTransformPoint(from).ToString("F5")+" to="+frame.InverseTransformPoint(to).ToString("F5")+" hit="+frame.InverseTransformPoint(hit.point).ToString("F5");return false;
            }
            return true;
        }
        public void Tick(float dt,bool packing,bool compression,bool showGuidance,Action<string,string> log)
        {
            if(dt<=0||(!packing&&!compression)){Guidance(packing,compression,showGuidance);return;}
            foreach(var slot in anatomy.PackingTargets)slot.occupant=-1;compressionTarget.occupant=-1;
            // Reserve completed pads before evaluating new releases, regardless of pad order.
            for(int i=0;i<Pads.Length;i++)
            {
                var pad=Pads[i];var e=pad.evidence;if(!pad.Locked||!e.effective||!pad.gameObject.activeSelf)continue;
                var target=e.compression?compressionTarget:e.slot>=0&&e.slot<anatomy.PackingTargets.Length?anatomy.PackingTargets[e.slot]:null;
                if(target!=null)target.occupant=i;
            }
            Array.Clear(Counts,0,Counts.Length);Quality=0;int effective=0;
            for(int i=0;i<Pads.Length;i++)
            {
                var pad=Pads[i];if(!pad.Issued)continue;var item=pad.item;var e=pad.evidence;
                bool held=item.IsHeld;
                if(held!=previousHeld[i])log?.Invoke((held?"pad_grab_":"pad_release_")+(held?item.InputKind:previousInput[i]),i.ToString());
                else if(held&&previousPointer[i]!=item.LastPointerId)log?.Invoke("pad_input_handover",i.ToString());
                previousHeld[i]=held;if(held){previousInput[i]=item.InputKind;previousPointer[i]=item.LastPointerId;}
                if(!pad.gameObject.activeSelf)continue;
                bool phaseAllowed=e.compression?compression:packing||compression;
                if(dt<=0||!phaseAllowed)continue;
                if(pad.Locked&&e.effective)
                {
                    pad.MaintainLock();Stain(pad,dt);
                    if(!e.compression){Counts[e.quadrant]++;Quality+=e.quality;effective++;}
                    continue;
                }
                if(held)
                {
                    if(e.effective)log?.Invoke("pad_removed",i.ToString());
                    if(pad.transform.parent!=frame)pad.transform.SetParent(frame,true);
                    var point=frame.InverseTransformPoint(pad.transform.position);float mouth=access.OpenHalfWidth*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow(point.z/access.HalfLength,2)));
                    if(Mathf.Abs(point.x-access.GuideX(point.z))<mouth-0.012f&&Mathf.Abs(point.z)<access.HalfLength&&point.y<access.Height(point.x,point.z)+0.08f&&point.y>access.Height(point.x,point.z)-0.09f)pad.EnteredField=true;
                    if(pad.WasHeld&&Vector3.Distance(pad.PreviousPosition,pad.transform.position)>0.16f){pad.EnteredField=false;LastFeedback="pack_path";}
                    else if(pad.WasHeld&&pad.EnteredField&&!PathClear(pad.PreviousPosition,pad.transform.position,pad)){pad.EnteredField=false;LastFeedback="pack_blocked";}
                    e.effective=false;e.stable=0;pad.WasHeld=true;pad.PreviousPosition=pad.transform.position;continue;
                }
                bool released=pad.WasHeld;pad.WasHeld=false;
                DclPackingTarget best=null;float bestQuality=-1,distance=0,angle=0;bool occupiedContact=false;
                var pose=new Pose(pad.transform.position,pad.transform.rotation);
                if(pad.EnteredField&&anatomy.ReadyForPlacement)
                {
                    var targets=e.compression?compressionOnly:compression&&compressionAvailable?allTargets:anatomy.PackingTargets;
                    foreach(var target in targets)
                    {
                        float quality=DclPackingEvaluator.ContactOverlap(pad.ContactCollider,target.anchor,target.halfSize,ContactAllowance);
                        float d=Vector3.Distance(pose.position,target.anchor.position),a=Quaternion.Angle(pose.rotation,target.anchor.rotation);
                        if(quality<profile.minimumPackingOverlap)quality=0;
                        if(quality>0&&target.occupant>=0)occupiedContact=true;
                        if(quality>bestQuality&&quality>0&&target.occupant<0){best=target;bestQuality=quality;distance=d;angle=a;}
                    }
                }
                if(released)
                {
                    e.placements++;if(e.everUsed)e.repositions++;e.everUsed=true;
                    e.position=frame.InverseTransformPoint(pose.position);e.rotation=Quaternion.Inverse(frame.rotation)*pose.rotation;
                    if(best==null&&anatomy.ReadyForPlacement&&InOperativeField(pose.position)&&!InAccountingTray(pose.position)){FailedPlacements++;LastFeedback=pad.EnteredField?"pack_position":"pack_path";log?.Invoke(occupiedContact&&!e.compression?"pad_excess":"pad_rejected_"+LastFeedback,i.ToString());}
                }
                if(best!=null)
                {
                    // Contact stabilization holds the measured release pose; it does not snap to the answer.
                    var restingBody=pad.GetComponent<Rigidbody>();restingBody.isKinematic=true;restingBody.useGravity=false;
                    e.stable+=dt;
                    if(e.stable>=profile.packingStableSeconds)
                    {
                        bool wasEffective=e.effective;if(best==compressionTarget)e.compression=true;e.effective=true;e.slot=e.compression?-1:Array.IndexOf(anatomy.PackingTargets,best);e.quadrant=best.quadrant;
                        if(released||!wasEffective){e.positionErrorMm=distance*1000;e.angleError=angle;e.quality=e.overlap=bestQuality;}
                        best.occupant=i;if(!e.compression){Quality+=e.quality;effective++;}
                        var body=pad.GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
                        pad.LockTo(best.anchor);
                        if(!wasEffective){LastFeedback="pack_effective";log?.Invoke(e.compression?"compression_effective":"pad_effective",i+":"+best.quadrant);}
                        Stain(pad,dt);
                    }
                }
                else
                {
                    e.stable=0;e.effective=false;e.slot=e.quadrant=-1;
                    var body=pad.GetComponent<Rigidbody>();if(pad.transform.parent==frame){body.isKinematic=false;body.useGravity=true;}
                }
                if(!e.compression)
                {
                    int q=-1;float nearest=0.13f;for(int region=0;region<4;region++){float d=Vector3.Distance(pad.transform.position,anatomy.Regions[region].position);if(d<nearest){nearest=d;q=region;}}
                    if(q>=0)Counts[q]++;
                }
                var local=frame.InverseTransformPoint(pad.transform.position);
                if(local.y<-0.8f||local.sqrMagnitude>6){item.Recover();pad.EnteredField=false;log?.Invoke("pad_recovered",i.ToString());}
            }
            Quality=effective>0?Quality/(profile.padsPerQuadrant*4):0;
            Guidance(packing,compression,showGuidance);
        }
        void Stain(DclPackingPad pad,float dt)
        {
            if(UsesSupply){pad.TargetWetness=pad.evidence.compression||pad.evidence.quadrant==0?equipment.liverBloodiness:equipment.otherQuadrantBloodiness;pad.TickStaining(dt,equipment.bandageStainingSeconds);}
            else pad.Wet(dt*.05f);
        }
        void Guidance(bool packing,bool compression,bool showGuidance)
        {
            for(int i=0;i<ghosts.Length;i++)
            {bool final=i==ghosts.Length-1;ghosts[i].SetActive(showGuidance&&(final?compression&&compressionAvailable&&!CompressionEffective:(packing||compression)&&anatomy.PackingTargets[i].occupant<0));}
        }
        public void HideGuidance(){foreach(var ghost in ghosts)if(ghost)ghost.SetActive(false);}
        public void ResetInteractionEdges(){for(int i=0;i<Pads.Length;i++){previousHeld[i]=Pads[i].item.IsHeld;Pads[i].WasHeld=previousHeld[i];Pads[i].PreviousPosition=Pads[i].transform.position;}}
        public void Suspend(){HideGuidance();for(int i=0;i<Pads.Length;i++)if(Pads[i]){suspendedActive[i]=Pads[i].gameObject.activeSelf;Pads[i].gameObject.SetActive(false);}}
        public void Resume(){for(int i=0;i<Pads.Length;i++)if(Pads[i])Pads[i].gameObject.SetActive(suspendedActive[i]);}
        public void Reset()
        {
            supplyEnabled=compressionAvailable=false;ReadyPad=null;spawnSequence=0;retired.Clear();
            foreach(var p in Pads){p.transform.SetParent(frame,true);p.ResetPad();p.IsSupply=false;p.Issued=!UsesSupply;p.SpawnOrder=0;p.gameObject.SetActive(false);foreach(var renderer in p.visuals)renderer.enabled=true;}foreach(var ghost in ghosts)ghost.SetActive(false);
            Array.Clear(previousHeld,0,previousHeld.Length);Array.Clear(Counts,0,Counts.Length);FailedPlacements=0;Quality=0;LastFeedback="pack_ready";
        }
        public void Recover(){foreach(var p in Pads)if(p.Issued&&!p.evidence.effective&&!p.item.IsHeld){p.transform.SetParent(frame,true);p.item.Recover();p.EnteredField=false;}}
        public void Dispose(){if(supplyController)UnityEngine.Object.Destroy(supplyController.gameObject);foreach(var g in ghosts)if(g)UnityEngine.Object.Destroy(g);}
        public DclPadRecord[] Evidence(){var records=new List<DclPadRecord>(retired);foreach(var pad in Pads)if(pad.Issued)records.Add(JsonUtility.FromJson<DclPadRecord>(JsonUtility.ToJson(pad.evidence)));return records.ToArray();}
    }
}

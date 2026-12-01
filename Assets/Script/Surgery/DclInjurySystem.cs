using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Bounded anatomical receivers, committed finite cuts, conserved secondary blood and pooled wound art.</summary>
    public sealed class DclInjurySystem
    {
        sealed class Binding
        {
            public MeshFilter mesh;public Renderer renderer;public DclInjuryReceiver receiver;public MeshCollider collider;
            public CuttableTissue tissue;public Action<CuttableTissue,IReadOnlyList<CutSurface>> callback;
            public bool ownedCollider,ownedReceiver,ownedTissue,oldRetain,oldSuppress;public TissueProfile oldProfile;
        }
        sealed class Wound
        {public Binding binding;public string id;public Vector3 point,normal;public float rate;public int visual;}
        readonly DclScenarioController owner;
        readonly DclPenaltyProfile profile;
        readonly DclArt art;
        readonly TissueProfile injuryTissue;
        readonly List<Binding> bindings=new List<Binding>();
        readonly List<Wound> wounds=new List<Wound>();
        readonly HashSet<CuttableTissue> registered=new HashSet<CuttableTissue>();
        readonly List<DclForbiddenPackingZone> zones=new List<DclForbiddenPackingZone>();
        readonly Transform root;
        readonly GameObject[] marks;
        readonly ParticleSystem[] particles;
        public int TargetCount=>bindings.Count;
        public int WoundCount=>wounds.Count;
        public float TotalRate {get;private set;}
        public bool ControlAchieved {get;private set;}=true;
        public bool TruncatedCoverage {get;private set;}
        public bool HasType(DclInjuryType type){foreach(var b in bindings)if(b.receiver.injuryType==type)return true;return false;}
        public DclInjurySystem(DclScenarioController scenario,DclArt materials,DclPenaltyProfile settings)
        {
            owner=scenario;art=materials;profile=settings;
            injuryTissue=UnityEngine.Object.Instantiate(owner.cuttingSystem.defaultTissue);injuryTissue.name="DCL injury cutting (conserved blood)";injuryTissue.bloodFlow=BloodFlow.None;
            root=new GameObject("DCL secondary injury effects").transform;root.SetParent(owner.Access.Frame,false);
            int cap=Mathf.Clamp(profile.maximumInjuryVisuals,4,32);marks=new GameObject[cap];particles=new ParticleSystem[cap];
            var drop=art.Own(new Mesh{name="Secondary blood drop"});drop.vertices=new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back};drop.triangles=new[]{0,4,3,0,3,5,0,5,2,0,2,4,1,3,4,1,5,3,1,2,5,1,4,2};drop.RecalculateNormals();
            for(int i=0;i<cap;i++)
            {
                marks[i]=DclArt.Shape(root,"New injury "+i,PrimitiveType.Sphere,Vector3.zero,new Vector3(0.018f,0.0015f,0.007f),art.clot);marks[i].SetActive(false);
                var go=new GameObject("Secondary hemorrhage "+i);go.transform.SetParent(root,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.playOnAwake=false;main.loop=true;main.maxParticles=32;main.startLifetime=0.3f;main.startSpeed=0.08f;main.startSize=0.0018f;main.gravityModifier=0.2f;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=10;shape.radius=0.002f;var emission=ps.emission;emission.rateOverTime=0;
                var r=ps.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Mesh;r.mesh=drop;r.sharedMaterial=art.blood;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;particles[i]=ps;
            }
            var candidates=new List<Binding>();
            var field=new Bounds(owner.Access.Frame.position,Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)field.Encapsulate(owner.Access.Frame.TransformPoint(new Vector3(x*(owner.Access.HalfWidth+0.06f),y*0.32f,z*(owner.Access.HalfLength+0.06f))));
            foreach(var f in owner.cuttingSystem.humanModel.GetComponentsInChildren<MeshFilter>(false))
            {
                var r=f.GetComponent<Renderer>();if(!r||!r.enabled||!f.sharedMesh||!f.sharedMesh.isReadable||!r.bounds.Intersects(field)||f.transform.IsChildOf(owner.Access.Frame))continue;
                var receiver=f.GetComponent<DclInjuryReceiver>();
                if(!receiver&&!Classify(f.name,r.sharedMaterials,out _,out _))continue;
                if(!receiver)
                {Classify(f.name,r.sharedMaterials,out var type,out var flow);receiver=f.gameObject.AddComponent<DclInjuryReceiver>();receiver.injuryType=type;receiver.flow=flow;candidates.Add(new Binding{mesh=f,renderer=r,receiver=receiver,ownedReceiver=true});}
                else candidates.Add(new Binding{mesh=f,renderer=r,receiver=receiver});
            }
            candidates.Sort((a,b)=>Priority(a.receiver.injuryType)!=Priority(b.receiver.injuryType)?Priority(a.receiver.injuryType).CompareTo(Priority(b.receiver.injuryType)):a.renderer.bounds.SqrDistance(owner.Access.Frame.position).CompareTo(b.renderer.bounds.SqrDistance(owner.Access.Frame.position)));
            foreach(var b in candidates)
            {if(bindings.Count>=Mathf.Clamp(profile.maximumInjuryTargets,8,128)){TruncatedCoverage=true;if(b.ownedReceiver)UnityEngine.Object.Destroy(b.receiver);continue;}bindings.Add(b);b.collider=b.mesh.GetComponent<MeshCollider>();}
            if(owner.Trauma!=null)zones.Add(new DclForbiddenPackingZone{frame=owner.Trauma.Anatomy.LiverWound,center=new Vector3(0,-0.023f,0),size=new Vector3(0.04f,0.018f,0.028f)});
        }
        static int Priority(DclInjuryType type)=>type==DclInjuryType.MajorVessel?0:type==DclInjuryType.BileDuct?1:type==DclInjuryType.SolidOrgan?2:type==DclInjuryType.Bowel?3:4;
        public static bool Classify(string name,Material[] materials,out DclInjuryType type,out BloodFlow flow)
        {
            string n=name.ToLowerInvariant();type=DclInjuryType.SolidOrgan;flow=BloodFlow.Oozing;
            if(n.EndsWith(".j")||n.EndsWith(".t"))return false;
            if(n.Contains("bile duct")||n=="common hepatic duct"){type=DclInjuryType.BileDuct;return true;}
            if(n=="liver"||n=="spleen")return true;
            // Explicit named high-risk structures; a generic artery material never upgrades every vessel to P01.
            if(n=="aorta"||n=="abdominal aorta"||n=="inferior vena cava"||n=="portal vein"||n=="hepatic portal vein"||n=="proper hepatic artery"||n=="hepatic artery proper"||n=="common hepatic artery"||n=="superior mesenteric artery"||n=="superior mesenteric vein")
            {type=DclInjuryType.MajorVessel;flow=SurgeryBloodSystem.ResolveFlow(BloodFlow.AutomaticVessel,"Vessel",name);return true;}
            bool vessel=n.Contains("artery")||n.Contains("vein");
            foreach(var m in materials)if(m){string mn=m.name.ToLowerInvariant();vessel|=mn.StartsWith("arter")||mn.StartsWith("vein")||mn.StartsWith("vessel")||mn.StartsWith("vena");}
            if(vessel){type=DclInjuryType.Vessel;flow=SurgeryBloodSystem.ResolveFlow(BloodFlow.AutomaticVessel,materials.Length>0&&materials[0]?materials[0].name:"Vessel",name);return true;}
            if(n.Contains("intestine")||n.Contains("jejunum")||n.Contains("ileum")||n.Contains("colon")||n=="duodenum"||n=="stomach"){type=DclInjuryType.Bowel;return true;}
            return false;
        }
        public bool IsRegistered(CuttableTissue tissue)=>registered.Contains(tissue);
        public CuttableTissue PrepareReceiver(DclInjuryReceiver receiver)
        {
            if(!owner.ClinicalActive||!receiver)return null;
            foreach(var b in bindings)if(b.receiver==receiver){Register(b);return b.tissue;}
            return null;
        }
        public bool ForbiddenPacking(Vector3 point)
        {foreach(var zone in zones)if(zone.frame&&zone.Contains(point))return true;return false;}
        public void AddForbiddenZone(DclForbiddenPackingZone zone){if(zone!=null&&zone.frame)zones.Add(zone);}
        MeshCollider Collider(Binding b)
        {
            if(!b.collider){b.collider=b.mesh.gameObject.AddComponent<MeshCollider>();b.collider.sharedMesh=b.mesh.sharedMesh;b.ownedCollider=true;}
            return b.collider;
        }
        void Register(Binding b)
        {
            if(b.tissue)return;
            b.tissue=b.mesh.GetComponent<CuttableTissue>();b.ownedTissue=!b.tissue;b.tissue=owner.cuttingSystem.RegisterTissue(b.mesh.gameObject);
            b.oldRetain=b.tissue.retainComponents;b.oldProfile=b.tissue.profileOverride;b.oldSuppress=b.tissue.suppressAutomaticBleeding;
            b.tissue.retainComponents=true;b.tissue.suppressAutomaticBleeding=true;if(!b.oldProfile)b.tissue.profileOverride=injuryTissue;
            b.callback=(t,s)=>Committed(b,t,s);b.tissue.CutCommitted+=b.callback;registered.Add(b.tissue);
        }
        public void PrepareBladeTargets()
        {
            if(!owner.ClinicalActive||owner.Access.Opening<0.99f||!owner.scalpel.IsHeld||!owner.scalpel.bladeTip||!owner.scalpel.bladeHeel||owner.Trauma!=null&&owner.Trauma.Anatomy.Moving)return;
            var tip=owner.scalpel.bladeTip.position;var p=owner.Access.Frame.InverseTransformPoint(tip);
            if(Mathf.Abs(p.x)>owner.Access.OpenHalfWidth+0.015f||Mathf.Abs(p.z)>owner.Access.HalfLength||p.y>owner.Access.Height(p.x,p.z)+0.01f)return;
            var query=new Bounds(tip,Vector3.one*0.025f);query.Encapsulate(owner.scalpel.bladeHeel.position);
            int added=0;foreach(var b in bindings)if(!b.tissue&&b.renderer.bounds.Intersects(query)){Register(b);if(++added>=2)break;}
        }
        void Committed(Binding b,CuttableTissue tissue,IReadOnlyList<CutSurface> surfaces)
        {
            if(!owner.ClinicalActive||owner.Access.Opening<0.99f||owner.Trauma!=null&&owner.Trauma.Anatomy.Moving)return;
            CutSurface best=default;float area=0,largest=0;
            foreach(var s in surfaces)if(s.material<b.renderer.sharedMaterials.Length-1||s.material==0)
            {area+=s.worldArea;if(s.worldArea>largest){largest=s.worldArea;best=s;}}
            if(area<profile.minimumInjuryArea||largest<=0)return;
            var point=tissue.transform.TransformPoint(best.point);var normal=tissue.transform.localToWorldMatrix.inverse.transpose.MultiplyVector(best.normal).normalized;
            if(b.receiver.injuryType==DclInjuryType.Bowel)
            {
                var blade=tissue.LastCommittedBlade;
                float half=Mathf.Abs(Vector3.Dot(blade.x,normal))*blade.extents.x+Mathf.Abs(Vector3.Dot(blade.y,normal))*blade.extents.y+Mathf.Abs(Vector3.Dot(blade.z,normal))*blade.extents.z;
                float depth=Vector3.Dot(point-blade.center,normal)+half;
                if(depth<b.receiver.wallThickness)return;
            }
            CreateWound(b,point,normal);
        }
        void CreateWound(Binding b,Vector3 point,Vector3 normal)
        {
            foreach(var w in wounds)if(w.binding==b&&Vector3.Distance(b.mesh.transform.TransformPoint(w.point),point)<profile.woundMergeMetres)return;
            var type=b.receiver.injuryType;
            var kind=type==DclInjuryType.MajorVessel?DclPenaltyKind.MajorVessel:type==DclInjuryType.Vessel?DclPenaltyKind.VesselInjury:type==DclInjuryType.Bowel?DclPenaltyKind.BowelPerforation:type==DclInjuryType.BileDuct?DclPenaltyKind.BileDuctInjury:DclPenaltyKind.OrganTear;
            string id="wound:"+bindings.IndexOf(b)+":"+wounds.Count;
            float multiplier=type==DclInjuryType.Bowel?0.15f:type==DclInjuryType.BileDuct?0.05f:type==DclInjuryType.MajorVessel?2:1;
            var wound=new Wound{binding=b,id=id,point=b.mesh.transform.InverseTransformPoint(point),normal=b.mesh.transform.InverseTransformDirection(normal),rate=profile.secondaryBleedRate*multiplier*b.receiver.bleedMultiplier,visual=wounds.Count<marks.Length?wounds.Count:-1};wounds.Add(wound);
            ControlAchieved=false;
            owner.Penalties.Record(id,kind,b.mesh.name,"scalpel","Committed finite cut; new anatomical defect",point);
            if(wound.visual>=0)
            {
                int slot=wound.visual;var mark=marks[slot];mark.transform.SetParent(b.mesh.transform,true);mark.transform.SetPositionAndRotation(point+normal*0.0005f,Quaternion.FromToRotation(Vector3.up,normal));mark.transform.localScale=Vector3.Scale(new Vector3(0.018f,0.0015f,0.007f),new Vector3(1/Mathf.Abs(b.mesh.transform.lossyScale.x),1/Mathf.Abs(b.mesh.transform.lossyScale.y),1/Mathf.Abs(b.mesh.transform.lossyScale.z)));mark.SetActive(true);
                if(type==DclInjuryType.Bowel||type==DclInjuryType.BileDuct)
                {var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",type==DclInjuryType.Bowel?new Color(0.22f,0.14f,0.04f):new Color(0.23f,0.3f,0.025f));mark.GetComponent<Renderer>().SetPropertyBlock(block);}
                var ps=particles[slot];ps.transform.SetPositionAndRotation(point,Quaternion.LookRotation(normal));var main=ps.main;main.startSpeed=b.receiver.flow==BloodFlow.Arterial?0.3f:0.07f;ps.Emit(type==DclInjuryType.Bowel||type==DclInjuryType.BileDuct?2:10);
            }
            // Commit a small initial blood amount before a possible stop; later emissions use the same conserved ledger.
            owner.Reservoir.AddBlood(owner.Access.Frame.InverseTransformPoint(point),wound.rate*0.25f);
            owner.Recorder.Log(owner.Phase,"new_injury",b.mesh.name,id);
            if(!b.receiver.treatmentAvailable)owner.StopSimulation("stop_unsupported_injury",id,b.mesh.name);
        }
        public bool TryWrongClamp(Pose pose,out DclInjuryReceiver receiver)
        {
            receiver=null;if(!owner.ClinicalActive)return false;
            float closest=float.PositiveInfinity;
            var bounds=new Bounds(pose.position,Vector3.one*owner.profile.clampJawLength);
            foreach(var b in bindings)
            {
                if(!b.renderer.enabled||!b.renderer.bounds.Intersects(bounds))continue;
                var c=Collider(b);if(!c.enabled)continue;
                for(int sample=-1;sample<=1;sample++)
                {
                    var origin=pose.position+pose.rotation*new Vector3(sample*owner.profile.clampJawLength*0.3f,owner.profile.clampJawOpening*0.5f,0);
                    if(c.Raycast(new Ray(origin,pose.rotation*Vector3.down),out var hit,owner.profile.clampJawOpening)&&Mathf.Abs(hit.distance-owner.profile.clampJawOpening*0.5f)<=profile.wrongClampContactTolerance&&hit.distance<closest)
                    {receiver=b.receiver;closest=hit.distance;}
                }
            }
            return receiver;
        }
        public void Tick(float dt)
        {
            TotalRate=0;ControlAchieved=true;
            foreach(var w in wounds)
            {
                if(!w.binding.mesh||!w.binding.receiver)continue;
                float fraction=1;
                if(w.binding.receiver.treatmentAvailable&&owner.Trauma!=null)
                {
                    // Authored opt-in only. The default case cannot treat an additional wound.
                    float nearest=float.PositiveInfinity;
                    foreach(var pad in owner.Trauma.Packing.Pads)if(pad.evidence.effective)nearest=Mathf.Min(nearest,Vector3.Distance(pad.transform.position,w.binding.mesh.transform.TransformPoint(w.point)));
                    if(nearest<owner.profile.padPositionTolerance)fraction=0;
                }
                var position=w.binding.mesh.transform.TransformPoint(w.point);
                if(fraction>0.05f)ControlAchieved=false;
                if(dt>0){float rate=w.rate*fraction;owner.Reservoir.AddBlood(owner.Access.Frame.InverseTransformPoint(position),rate*dt);TotalRate+=rate;}
                if(w.visual<0||!particles[w.visual])continue;
                if(fraction==0){particles[w.visual].Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);continue;}
                var ps=particles[w.visual];ps.transform.SetPositionAndRotation(position,Quaternion.LookRotation(w.binding.mesh.transform.TransformDirection(w.normal)));var emission=ps.emission;emission.rateOverTime=fraction*12;
                if(dt>0){if(!ps.isPlaying)ps.Play();}else if(!ps.isPaused)ps.Pause();
            }
        }
        public void Reset()
        {
            wounds.Clear();TotalRate=0;ControlAchieved=true;
            for(int i=0;i<marks.Length;i++){if(marks[i]){marks[i].transform.SetParent(root?root:null,true);marks[i].SetActive(false);marks[i].GetComponent<Renderer>().SetPropertyBlock(null);}if(particles[i])particles[i].Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
        }
        public void Suspend(){Tick(0);foreach(var m in marks)if(m)m.SetActive(false);}
        public void Resume(){foreach(var w in wounds)if(w.visual>=0&&marks[w.visual])marks[w.visual].SetActive(true);}
        public void Dispose()
        {
            Reset();foreach(var b in bindings)
            {
                if(b.tissue){b.tissue.CutCommitted-=b.callback;b.tissue.profileOverride=b.oldProfile;b.tissue.retainComponents=b.oldRetain;b.tissue.suppressAutomaticBleeding=b.oldSuppress;if(b.ownedTissue){if(owner.cuttingSystem)owner.cuttingSystem.UnregisterTissue(b.tissue);UnityEngine.Object.Destroy(b.tissue);}}
                if(b.ownedCollider&&b.collider)UnityEngine.Object.Destroy(b.collider);if(b.ownedReceiver&&b.receiver)UnityEngine.Object.Destroy(b.receiver);
            }
            foreach(var mark in marks)if(mark)UnityEngine.Object.Destroy(mark);foreach(var ps in particles)if(ps)UnityEngine.Object.Destroy(ps.gameObject);
            if(root)UnityEngine.Object.Destroy(root.gameObject);if(injuryTissue)UnityEngine.Object.Destroy(injuryTissue);
        }
    }
}

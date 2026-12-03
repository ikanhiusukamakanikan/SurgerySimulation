using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Surgery
{
    [DisallowMultipleComponent]
    public sealed class SurgeryCuttingSystem : MonoBehaviour
    {
        [Header("Anatomy and tissue defaults")]
        public Transform humanModel;
        public TissueProfile defaultTissue, skin, muscle, bone, cartilage, vessel, nerve, lymph, fascia;
        [Header("Vessel bleeding")]
        public bool enableBleeding=true;
        public SurgeryBloodSystem bloodEffects;
        [Header("Quest processing limits")]
        [Range(10,40)] public int cuttingUpdatesPerSecond=20;
        [Range(1,4)] public int maximumTargetsPerUpdate=2;
        [Range(1,4)] public int maximumNewCachesPerUpdate=1;
        [Range(2,32)] public int maximumCachedMeshes=8;
        [Tooltip("Run topology analysis and larger cuts on one worker, with all Unity object changes on the main thread.")]
        public bool backgroundGeometry=true;
        [Range(1,16)] public int maximumQueuedBladeSamples=8;
        [Min(1024)] public int maximumVerticesPerMesh=65000;
        [Min(1024)] public int maximumTrianglesPerMesh=120000;
        [Range(2,6)] public int maximumGrowthFactor=3;
        [Min(1024)] public int maximumRuntimeVertices=160000;
        [Header("Detached pieces (never cut again)")]
        [Min(0)] public int maximumActivePieces=8;
        [Min(0)] public int maximumPiecesPerSession=24;
        [Min(0)] public int maximumPiecesPerTissue=3;
        [Min(1)] public int maximumFragmentTriangles=12000;
        [Min(0)] public float minimumFragmentArea=0.00001f;
        [Min(1)] public float fragmentLifetime=45;
        public bool fragmentBodyCollisions=true;
        [Header("Held scalpel collision")]
        public bool scalpelBodyCollisions=true;
        [Min(0.02f)] public float collisionPrewarmRadius=0.08f;
        [Range(1,16)] public int maximumNearbyBodyColliders=8;
        [Header("World-space distances (metres)")]
        [Range(0.0002f,0.005f)] public float kerfWidth=0.0012f;
        [Range(0.0005f,0.01f)] public float contactRadius=0.002f;
        [Range(0.001f,0.02f)] public float maximumDeformation=0.006f;
        [Range(0.000001f,0.0001f)] public float weldTolerance=0.000004f;
        [Header("Optional feedback")]
        public UnityEvent onCut=new UnityEvent();
        public UnityEvent onUncuttableContact=new UnityEvent();
        public UnityEvent onBudgetLimit=new UnityEvent();
        public int ActivePieces { get; private set; }
        public int TotalPiecesCreated { get; private set; }
        public int RuntimeVertices { get; private set; }
        public int RegisteredTissues => tissues.Count;
        public bool HasPendingWork {get {foreach(var t in tissues)if(t&&t.Busy)return true;return false;}}
        [NonSerialized] public bool allowCutting=true;
        [NonSerialized] public CuttableTissue exclusiveTarget;
        [NonSerialized] public Func<CuttableTissue,bool> targetFilter;
        public CuttableTissue RegisterTissue(GameObject target)
        {
            var tissue=target.GetComponent<CuttableTissue>();if(!tissue)tissue=target.AddComponent<CuttableTissue>();
            if(!tissues.Contains(tissue)){tissue.Configure(this);tissues.Add(tissue);}return tissue;
        }
        internal void UnregisterTissue(CuttableTissue tissue){if(!tissue)return;tissue.ResetForAttempt();tissues.Remove(tissue);}
        public void RegisterAnatomy()
        {
            if(!humanModel)return;
            foreach(var filter in humanModel.GetComponentsInChildren<MeshFilter>(true))
            {var renderer=filter.GetComponent<MeshRenderer>();if(filter.sharedMesh&&renderer&&!Excluded(filter.transform,renderer))RegisterTissue(filter.gameObject);}
        }
        public void ResetSession()
        {
            EndStroke();foreach(var tissue in tissues)if(tissue)tissue.ResetForAttempt();
            if(fragmentsRoot)foreach(var piece in fragmentsRoot.GetComponentsInChildren<DetachedTissuePiece>()){piece.ReleaseOwner();piece.gameObject.SetActive(false);Destroy(piece.gameObject);}
            ActivePieces=TotalPiecesCreated=0;nextStep=nextBlocked=nextCollisionWarmup=0;
            if(bloodEffects)bloodEffects.ClearBlood();
        }
        readonly List<CuttableTissue> tissues=new List<CuttableTissue>();
        readonly List<(CuttableTissue tissue,float distance)> nearby=new List<(CuttableTissue,float)>();
        readonly List<(CuttableTissue tissue,float distance)> collisionNearby=new List<(CuttableTissue,float)>();
        float nextStep,nextWarning,nextBlocked;
        float nextCollisionWarmup;
        int runningJobs;
        internal bool TryBeginJob(){if(runningJobs>0)return false;runningJobs++;return true;}
        internal void EndJob(){runningJobs=Mathf.Max(0,runningJobs-1);}
        public void EndStroke(){foreach(var tissue in tissues)if(tissue)tissue.ClearQueuedStrokes();}
        public void SuspendPendingCuts(){foreach(var tissue in tissues)if(tissue)tissue.SuspendPendingCuts();}
        Transform fragmentsRoot;
        public void WarmScalpelCollisions(Vector3 heel,Vector3 tip)
        {
            if(!enabled||!scalpelBodyCollisions||Time.time<nextCollisionWarmup)return;
            nextCollisionWarmup=Time.time+0.03f;
            var bounds=new Bounds(heel,Vector3.zero);bounds.Encapsulate(tip);bounds.Expand(collisionPrewarmRadius*2);
            var midpoint=(heel+tip)*0.5f;collisionNearby.Clear();
            foreach(var tissue in tissues)
                if(tissue&&(!exclusiveTarget||tissue==exclusiveTarget)&&(targetFilter==null||targetFilter(tissue))&&tissue.enabled&&tissue.gameObject.activeInHierarchy&&tissue.meshRenderer.enabled&&tissue.WorldBounds.Intersects(bounds))
                    collisionNearby.Add((tissue,tissue.WorldBounds.SqrDistance(midpoint)));
            collisionNearby.Sort((a,b)=>a.distance.CompareTo(b.distance));
            int added=0;
            for(int i=0;i<collisionNearby.Count&&i<maximumNearbyBodyColliders;i++)
            {
                var tissue=collisionNearby[i].tissue;
                if(!tissue.HasBodyCollider&&added>=maximumNewCachesPerUpdate)continue;
                if(!tissue.HasBodyCollider)added++;
                tissue.WarmCollider();
                if(i<2&&!tissue.HasCache&&CacheSlotAvailable())tissue.Prepare();
            }
            foreach(var tissue in tissues)
                if(tissue&&tissue.HasBodyCollider&&Time.time-tissue.lastCollisionUse>0.5f)tissue.SleepCollider();
        }

        void Start()
        {
            if(!humanModel||!defaultTissue||!bone){Debug.LogError("Surgery requires HumanModel and tissue profiles. Run Tools/Surgery/Prepare MainScene.",this);enabled=false;return;}
            if(enableBleeding&&!bloodEffects)
            {
                bloodEffects=GetComponent<SurgeryBloodSystem>();
                if(!bloodEffects)bloodEffects=gameObject.AddComponent<SurgeryBloodSystem>();
            }
            if(bloodEffects)bloodEffects.enabled=enableBleeding;
            // The scenario supplies one fitted operative patch; avoid thousands of idle tissue components on Quest.
            var scenario=GetComponent<DclScenarioController>();if(!scenario||!scenario.enabled)RegisterAnatomy();
            fragmentsRoot=new GameObject("Detached Tissue Pieces").transform;
        }
        bool Excluded(Transform target,MeshRenderer renderer)
        {
            for(var p=target;p&&p!=humanModel;p=p.parent)if(p.name=="Muscular Insertions")return true;
            string n=target.name;
            if(n.EndsWith(".t",StringComparison.Ordinal)||n.EndsWith(".j",StringComparison.Ordinal)||n.IndexOf("axis of eyeball",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("Meridians of",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("Equator of",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("-curve",StringComparison.OrdinalIgnoreCase)>=0)return true;
            foreach(var m in renderer.sharedMaterials)if(m&&(m.name=="Text"||m.name.StartsWith("Origin",StringComparison.Ordinal)||m.name.StartsWith("End-",StringComparison.Ordinal)||m.name=="Muscular origin"))return true;
            return false;
        }
        internal TissueProfile Resolve(Material material,string objectName)
        {
            string n=material?material.name.ToLowerInvariant():"";
            TissueProfile p=defaultTissue;
            if(n.StartsWith("bone")||n.StartsWith("teeth")||n.StartsWith("dentine")||n.StartsWith("suture"))p=bone;
            else if(DclArt.IsSkin(material)||n=="nail"||n=="black")p=skin;
            else if(n.StartsWith("cartilage"))p=cartilage;
            else if(n.StartsWith("arter")||n.StartsWith("aorta")||n.StartsWith("vein")||n.StartsWith("vena")||n.StartsWith("venous")||n.StartsWith("pulmonary")||n.StartsWith("vessel")||n.StartsWith("blood vessel"))p=vessel;
            else if(n.StartsWith("nerve")||n.StartsWith("brain")||n.StartsWith("nucleus")||n.StartsWith("white matter")||n.Contains("lobe")||n=="cerebellum")p=nerve;
            else if(n.StartsWith("lymph"))p=lymph;
            else if(n=="fascia"||n=="tendon"||n=="ligament"||n=="articular capsule"||n=="bursa")p=fascia;
            else if(n=="abductor"||n=="adductor"||n=="biarticular"||n=="depressor"||n=="diaphragm"||n.StartsWith("extension")||n.StartsWith("extensor")||n.StartsWith("flexion")||n.Contains("rotat")||n=="levator"||n=="masticator"||n=="orbicularis_constrictor"||n=="phonation"||n=="ingestion"||n=="superficial"||n=="trapezius")p=muscle;
            return p?p:defaultTissue;
        }
        internal void ProcessStroke(Vector3 oldHeel,Vector3 oldTip,Vector3 heel,Vector3 tip,Vector3 bladeNormal)
        {
            if(!enabled||!allowCutting||Time.time<nextStep)return;nextStep=Time.time+1f/cuttingUpdatesPerSecond;
            var blade=BladeVolume.Sweep(oldHeel,oldTip,heel,tip,bladeNormal,kerfWidth);
            float contactPadding=exclusiveTarget?exclusiveTarget.contactPadding:0;
            var query=blade.bounds;query.Expand((contactRadius+maximumDeformation+contactPadding)*2);
            var midpoint=(heel+tip)*0.5f;nearby.Clear();
            foreach(var t in tissues)
            {
                if(!t||exclusiveTarget&&t!=exclusiveTarget||targetFilter!=null&&!targetFilter(t)||!t.enabled||!t.gameObject.activeInHierarchy||!t.meshRenderer.enabled||!t.WorldBounds.Intersects(query))continue;
                nearby.Add((t,t.WorldBounds.SqrDistance(midpoint)));
            }
            nearby.Sort((a,b)=>a.distance.CompareTo(b.distance));
            int prepared=0,processed=0;var motion=(heel+tip-oldHeel-oldTip)*0.5f;
            // Query closest surfaces first. A hard surface blocks the remaining deeper targets.
            var contacts=new List<(CuttableTissue tissue,Vector3 point,Vector3 normal,TissueProfile profile,float distance)>();
            for(int i=0;i<nearby.Count&&i<24;i++)
            {
                var t=nearby[i].tissue;
                if(!t.HasCache){if(prepared>=maximumNewCachesPerUpdate||!CacheSlotAvailable())continue;prepared++;}
                if(t.Contact(heel,tip,oldHeel,oldTip,query,out var point,out var normal,out var profile,out float distance))contacts.Add((t,point,normal,profile,Vector3.Distance((oldHeel+oldTip)*0.5f,point)));
            }
            contacts.Sort((a,b)=>a.distance.CompareTo(b.distance));
            foreach(var c in contacts)
            {
                if(processed++>=maximumTargetsPerUpdate)break;
                if(!c.profile.CanCut){if(Time.time>=nextBlocked){onUncuttableContact.Invoke();nextBlocked=Time.time+0.25f;}c.tissue.UpdateCollider();break;}
                c.tissue.Pressure(c.point,c.normal,motion,heel,tip,c.profile);
                // Physical contact holds the capsule just outside the surface. Extend only to
                // the confirmed contact so a tangent stroke can cut without ghosting through it.
                var contactBlade=blade.ReachContact(c.point,contactRadius+c.profile.maximumIndentation+c.tissue.contactPadding,kerfWidth*0.5f);
                if(motion.magnitude>=0.0002f&&c.tissue.Stroke(contactBlade,c.point,c.normal,motion,c.profile))onCut.Invoke();
                if(c.tissue.LastCutResult==CutResult.Uncuttable)break;
            }
            TrimCaches();
        }
        void LateUpdate()
        {
            foreach(var t in tissues)if(t){t.PollJobs();if(t.geometry!=null&&t.gameObject.activeInHierarchy)t.TickDeformation(Time.deltaTime);}
        }
        void TrimCaches()
        {
            int count=0;foreach(var t in tissues)if(t&&t.HasCache)count++;
            while(count>maximumCachedMeshes)
            {
                CuttableTissue oldest=null;
                foreach(var t in tissues)if(t&&t.HasCache&&!t.Busy&&!t.HasDeformation&&Time.time-t.lastUse>0.2f&&(!oldest||t.lastUse<oldest.lastUse))oldest=t;
                if(!oldest)break;oldest.ReleaseCache();count--;
            }
        }
        bool CacheSlotAvailable()
        {
            int count=0;CuttableTissue oldest=null;
            foreach(var t in tissues)
            {
                if(!t||!t.HasCache)continue;
                count++;
                if(!t.Busy&&!t.HasDeformation&&(!oldest||t.lastUse<oldest.lastUse))oldest=t;
            }
            if(count<maximumCachedMeshes)return true;
            if(!oldest)return false;
            oldest.ReleaseCache();return true;
        }
        internal bool CanReserveVertices(int count)=>count<=0||RuntimeVertices+count<=maximumRuntimeVertices;
        internal bool ReserveVertices(int count){if(!CanReserveVertices(count))return false;RuntimeVertices=Mathf.Max(0,RuntimeVertices+count);return true;}
        public bool CanDetach(int count,int tissueCount)=>count==0||(ActivePieces+count<=maximumActivePieces&&TotalPiecesCreated+count<=maximumPiecesPerSession&&tissueCount+count<=maximumPiecesPerTissue);
        internal void ReportLimit(string reason){if(Time.time<nextWarning)return;nextWarning=Time.time+3;Debug.LogWarning("Surgery: "+reason,this);onBudgetLimit.Invoke();}
        internal void SpawnFragment(CuttableTissue source,TissueGeometry geometry,Material[] materials,TissueProfile profile,Vector3 motion)
        {
            var center=source.WorldBounds.center;
            var matrix=source.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
            float handedness=matrix.determinant<0?-1:1;
            for(int i=0;i<geometry.vertices.Count;i++){var v=geometry.vertices[i];v.position=matrix.MultiplyPoint3x4(v.position)-center;v.rest=v.position;v.normal=normalMatrix.MultiplyVector(v.normal).normalized;var tangent=matrix.MultiplyVector(new Vector3(v.tangent.x,v.tangent.y,v.tangent.z)).normalized;v.tangent=new Vector4(tangent.x,tangent.y,tangent.z,v.tangent.w*handedness);geometry.vertices[i]=v;}
            if(handedness<0)for(int i=0;i<geometry.triangles.Count;i++){var t=geometry.triangles[i];geometry.triangles[i]=new TissueTriangle(t.c,t.b,t.a,t.material,t.island);}
            var mesh=new Mesh{name=source.name+" detached mesh"};geometry.Upload(mesh);
            var go=new GameObject(source.name+" (Detached)");go.layer=source.gameObject.layer;go.transform.SetParent(fragmentsRoot,false);go.transform.position=center;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=materials;
            var box=go.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=Vector3.Max(mesh.bounds.size,Vector3.one*0.001f);
            var rb=go.AddComponent<Rigidbody>();rb.useGravity=true;rb.isKinematic=false;rb.mass=Mathf.Clamp(box.size.x*box.size.y*box.size.z*profile.massDensity,0.005f,2f);rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity=Vector3.ClampMagnitude(motion*2,0.15f);
            var piece=go.AddComponent<DetachedTissuePiece>();piece.Initialize(this,mesh,fragmentLifetime);ActivePieces++;TotalPiecesCreated++;
        }
        internal void PieceDestroyed(){ActivePieces=Mathf.Max(0,ActivePieces-1);}
        void OnDestroy(){if(fragmentsRoot)Destroy(fragmentsRoot.gameObject);}
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Surgery
{
    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CuttableTissue : MonoBehaviour
    {
        [Tooltip("Optional per-part override. Otherwise profiles are resolved per material/submesh.")]
        public TissueProfile profileOverride;
        [Tooltip("Optional per-submesh overrides. Null entries use automatic defaults.")]
        public TissueProfile[] submeshOverrides;
        [Tooltip("Incision-only surface: retain all connected components in this mesh instead of spawning excised pieces.")]
        public bool retainComponents;
        [Tooltip("Optional minimum cutting allowance for a dedicated procedural surface. Global mesh/runtime caps still apply.")]
        [Min(0)] public int minimumCutVertexBudget;
        [Tooltip("Additional blade contact reach in metres, for an authored training surface only.")]
        [Min(0)] public float contactPadding;
        internal SurgeryCuttingSystem system;
        internal MeshFilter filter;
        internal MeshRenderer meshRenderer;
        internal TissueGeometry geometry;
        internal TissueSpatialIndex spatial;
        internal float lastUse;
        internal int detachedCount;
        internal bool edited;
        internal bool HasDeformation => moving.Count > 0;
        public CutResult LastCutResult { get; private set; }
        public BladeVolume LastCommittedBlade {get;private set;}
        [NonSerialized] public bool suppressAutomaticBleeding;
        public event Action<CuttableTissue,IReadOnlyList<CutSurface>> CutCommitted;
        public Bounds WorldBounds => meshRenderer ? meshRenderer.bounds : new Bounds(transform.position, Vector3.zero);
        Mesh original, runtimeMesh;
        Vector3[] positionBuffer;
        Material[] originalMaterials;
        TissueProfile[] profiles;
        int interiorIndex;
        bool closed, initialized, failed;
        Task<(TissueGeometry geometry,TissueSpatialIndex spatial)> prepareTask;
        Task<CutWork> cutTask;
        bool jobReserved;
        int generation, prepareGeneration;
        TissueProfile pendingProfile;
        Vector3 pendingMotion;
        readonly Queue<StrokeSample> queuedStrokes=new Queue<StrokeSample>();
        struct StrokeSample { public BladeVolume blade;public Vector3 point,normal,motion;public TissueProfile profile;public float time; }
        internal bool Busy => prepareTask!=null||cutTask!=null;
        sealed class CutWork
        {
            public CutResult status;
            public int generation;
            public BladeVolume blade;
            public TissueGeometry retained;
            public TissueSpatialIndex spatial;
            public readonly List<TissueGeometry> fragments=new List<TissueGeometry>();
            public readonly List<float> areas=new List<float>();
            public readonly List<CutSurface> cutSurfaces=new List<CutSurface>();
        }
        readonly List<int> candidates = new List<int>();
        readonly HashSet<int> vertexSet = new HashSet<int>();
        readonly Dictionary<int, Spring> moving = new Dictionary<int, Spring>();
        readonly List<int> springKeys = new List<int>();
        struct Spring
        {
            public Vector3 velocity, target, contactSum;
            public float until, maximum, contactWeight;
            public int contactFrame;
            public TissueProfile profile;
        }
        internal bool FreezeContactDeformation;
        float contactMaximum;
        internal TissueGeometry ContactGeometry => !Busy && Prepare() ? geometry : null;
        internal bool ApplyRetraction(DclRetractionPatch patch, Vector3 worldOffset, float maximum, TissueProfile elasticity)
        {
            if (FreezeContactDeformation || Busy || patch == null || patch.geometry != geometry || !EnsureRuntimeMesh()) return false;
            if (maximum > contactMaximum) { contactMaximum = maximum; RebuildIndex(); }
            lastCollisionUse = Time.time;
            Vector3 offset = transform.InverseTransformVector(Vector3.ClampMagnitude(worldOffset, maximum));
            for (int i = 0; i < patch.indices.Length; i++)
            {
                int id = patch.indices[i]; float weight = patch.weights[i];
                if (weight <= 0) continue;
                moving.TryGetValue(id, out var spring);
                if (spring.contactFrame != Time.frameCount) { spring.contactSum = Vector3.zero; spring.contactWeight = 0; }
                spring.contactFrame = Time.frameCount;
                spring.contactSum += offset * weight; spring.contactWeight += weight;
                spring.target = spring.contactSum / Mathf.Max(1, spring.contactWeight);
                spring.until = Time.time + .08f; spring.maximum = maximum; spring.profile = elasticity;
                moving[id] = spring;
            }
            return true;
        }
        float travel, lastContact, nextNormals, nextCollider;
        Vector3 lastContactPoint;
        MeshCollider bodyCollider;
        bool ownsCollider,colliderDirty;
        internal float lastCollisionUse;
        internal bool HasCache => geometry!=null||warmingGeometry!=null||Busy;
        internal bool HasBodyCollider => bodyCollider&&bodyCollider.enabled;
        TissueGeometry warmingGeometry;
        TissueTriangle[] warmingTriangles;
        Vector3[] contactPolygonA,contactPolygonB;

        internal void Configure(SurgeryCuttingSystem owner)
        {
            system = owner; filter = GetComponent<MeshFilter>(); meshRenderer = GetComponent<MeshRenderer>();
            original = filter.sharedMesh; originalMaterials = meshRenderer.sharedMaterials;
            interiorIndex = originalMaterials.Length;
            profiles = new TissueProfile[interiorIndex + 1];
            for (int i = 0; i < interiorIndex; i++) profiles[i] = profileOverride ? profileOverride : submeshOverrides != null && i < submeshOverrides.Length && submeshOverrides[i] ? submeshOverrides[i] : system.Resolve(originalMaterials[i], name);
            profiles[interiorIndex] = profileOverride ? profileOverride : system.defaultTissue;
        }
        public TissueProfile Profile(int material) => profileOverride ? profileOverride : profiles[Mathf.Clamp(material, 0, profiles.Length - 1)];
        internal bool Prepare()
        {
            PollJobs();
            if (geometry != null) return true;
            if(prepareTask!=null)return false;
            if (failed || !original) return false;
            var mesh = runtimeMesh ? runtimeMesh : original;
            lastUse=Time.time;
            if (!mesh.isReadable) { failed = true; Debug.LogWarning("Surgery: " + name + " is not readable. Run Tools/Surgery/Prepare MainScene.", this); return false; }
            try
            {
                if(system.backgroundGeometry&&mesh.vertexCount>512)
                {
                    if(warmingGeometry==null){warmingGeometry=TissueGeometry.Read(mesh,false);warmingTriangles=warmingGeometry.triangles.ToArray();}
                    if(!system.TryBeginJob())return false;
                    jobReserved=true;
                    prepareGeneration=generation;
                    var g=warmingGeometry;
                    float tolerance=Mathf.Max(1e-9f,mesh.bounds.size.magnitude*1e-6f),padding=LocalPadding();
                    bool restore=initialized,savedClosed=closed;
                    prepareTask=Task.Run(()=>{g.AnalyzeTopology(tolerance);if(restore)g.closed=savedClosed;return(g,new TissueSpatialIndex(g,padding));});
                    return false;
                }
                geometry = TissueGeometry.Read(mesh);
                if (initialized) geometry.closed = closed; else { closed = geometry.closed; initialized = true; }
                RebuildIndex(); return true;
            }
            catch (Exception e) { ReleaseJob();failed = true; Debug.LogWarning("Surgery cannot prepare " + name + ": " + e.Message, this); return false; }
        }
        float LocalPadding()
        {
            float minScale = Mathf.Max(0.00001f, Mathf.Min(Mathf.Abs(transform.lossyScale.x), Mathf.Min(Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z))));
            return Mathf.Max(system.maximumDeformation,contactMaximum*2)/minScale;
        }
        void RebuildIndex(){spatial=new TissueSpatialIndex(geometry,LocalPadding());}
        void ReleaseJob(){if(jobReserved){if(system)system.EndJob();jobReserved=false;}}
        internal void PollJobs()
        {
            if(prepareTask!=null&&prepareTask.IsCompleted)
            {
                var task=prepareTask;prepareTask=null;ReleaseJob();
                if(task.IsFaulted){failed=true;Debug.LogWarning("Surgery mesh preparation failed: "+task.Exception?.GetBaseException().Message,this);return;}
                if(prepareGeneration!=generation)return;
                geometry=task.Result.geometry;spatial=task.Result.spatial;closed=geometry.closed;initialized=true;warmingGeometry=null;warmingTriangles=null;
            }
            if(cutTask!=null&&cutTask.IsCompleted)
            {
                var task=cutTask;cutTask=null;ReleaseJob();
                if(task.IsFaulted){Debug.LogWarning("Surgery cut rejected: "+task.Exception?.GetBaseException().Message,this);return;}
                if(ApplyCut(task.Result,pendingProfile,pendingMotion))system.onCut.Invoke();
            }
            while(geometry!=null&&!Busy&&queuedStrokes.Count>0)
            {
                var sample=queuedStrokes.Dequeue();
                if(!sample.profile||Time.time-sample.time>0.5f)continue;
                if(Stroke(sample.blade,sample.point,sample.normal,sample.motion,sample.profile))system.onCut.Invoke();
            }
        }
        internal void ClearQueuedStrokes(){queuedStrokes.Clear();travel=0;}
        internal void SuspendPendingCuts(){generation++;ClearQueuedStrokes();}
        internal bool Contact(Vector3 heel, Vector3 tip, Vector3 oldHeel, Vector3 oldTip, Bounds query, out Vector3 point, out Vector3 normal, out TissueProfile profile, out float distance)
        {
            point = normal = Vector3.zero; profile = null; distance = float.PositiveInfinity;
            bool ready=Prepare();var data=ready?geometry:warmingGeometry;if(data==null)return false;
            if(ready)spatial.Query(TissueSpatialIndex.LocalBounds(query, transform.worldToLocalMatrix), candidates);
            else{candidates.Clear();for(int i=0;i<warmingTriangles.Length;i++)candidates.Add(i);}
            var sweptVolume=BladeVolume.Sweep(oldHeel,oldTip,heel,tip,Vector3.Cross(tip-heel,heel-oldHeel),system.kerfWidth);
            if(contactPolygonA==null){contactPolygonA=new Vector3[12];contactPolygonB=new Vector3[12];}
            foreach (int i in candidates)
            {
                var t = ready?data.triangles[i]:warmingTriangles[i];
                var a = transform.TransformPoint(data.vertices[t.a].position);var b = transform.TransformPoint(data.vertices[t.b].position);var c = transform.TransformPoint(data.vertices[t.c].position);
                var triBounds=new Bounds(a,Vector3.zero);triBounds.Encapsulate(b);triBounds.Encapsulate(c);if(!triBounds.Intersects(query))continue;
                Vector3 surface, blade;
                float d = TissueSpatialIndex.SegmentDistance(heel, tip, a,b,c,out surface,out blade);
                var sp=surface;
                float swept = TissueSpatialIndex.SegmentDistance(oldHeel,heel,a,b,c,out surface,out blade);if(swept<d){d=swept;sp=surface;}
                swept = TissueSpatialIndex.SegmentDistance(oldTip,tip,a,b,c,out surface,out blade);if(swept<d){d=swept;sp=surface;}
                if(sweptVolume.TriangleContact(a,b,c,contactPolygonA,contactPolygonB,out surface)){d=0;sp=surface;}
                if(d>=distance)continue;
                distance=d;point=sp;normal=transform.worldToLocalMatrix.transpose.MultiplyVector(data.vertices[t.a].normal+data.vertices[t.b].normal+data.vertices[t.c].normal).normalized;profile=Profile(t.material);
            }
            bool hit=profile && distance <= system.contactRadius+profile.maximumIndentation+contactPadding;
            if(hit)lastUse=Time.time;
            return hit;
        }
        bool EnsureRuntimeMesh()
        {
            if (runtimeMesh) return true;
            if (!system.ReserveVertices(geometry.vertices.Count)) return false;
            runtimeMesh = new Mesh { name = original.name + " (Surgical runtime copy)" }; runtimeMesh.MarkDynamic(); geometry.Upload(runtimeMesh); filter.sharedMesh = runtimeMesh;
            return true;
        }
        internal void Pressure(Vector3 point, Vector3 normal, Vector3 motion, Vector3 heel, Vector3 tip, TissueProfile profile)
        {
            if (Busy || geometry==null || profile.maximumIndentation <= 0 || !EnsureRuntimeMesh()) return;
            float radius = profile.deformationRadius;
            RefineContact(point,radius);
            spatial.Query(TissueSpatialIndex.LocalBounds(new Bounds(point, Vector3.one * radius * 2), transform.worldToLocalMatrix), candidates);vertexSet.Clear();
            foreach(int tri in candidates){var t=geometry.triangles[tri];if(Profile(t.material).maximumIndentation>0){vertexSet.Add(t.a);vertexSet.Add(t.b);vertexSet.Add(t.c);}}
            foreach(int tri in candidates){var t=geometry.triangles[tri];if(Profile(t.material).maximumIndentation<=0){vertexSet.Remove(t.a);vertexSet.Remove(t.b);vertexSet.Remove(t.c);}}
            var edge=tip-heel;float along=edge.sqrMagnitude>1e-12f?Mathf.Clamp01(Vector3.Dot(point-heel,edge)/edge.sqrMagnitude):0;
            var blade=heel+edge*along;
            float penetration=Mathf.Max(0,-Vector3.Dot(blade-point,normal));
            float pushing=Mathf.Max(0,-Vector3.Dot(motion,normal));
            float depth=Mathf.Min(profile.maximumIndentation,penetration+pushing+system.contactRadius*0.2f);
            var drag=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(motion,normal)*profile.tangentialDrag,profile.maximumIndentation*0.5f);
            foreach(int v in vertexSet)
            {
                var pos=transform.TransformPoint(geometry.vertices[v].rest);float d=Vector3.Distance(pos,point);if(d>=radius)continue;
                float weight=1-d/radius;weight*=weight*(3-2*weight);
                // Bone/cartilage in a multi-material mesh can have its own immovable surface.
                moving.TryGetValue(v,out var s);s.target=transform.InverseTransformVector((-normal*depth+drag)*weight);s.until=Time.time+0.07f;s.profile=profile;moving[v]=s;
            }
        }
        void RefineContact(Vector3 point,float radius)
        {
            spatial.Query(TissueSpatialIndex.LocalBounds(new Bounds(point,Vector3.one*radius*2),transform.worldToLocalMatrix),candidates);
            float nearest=float.PositiveInfinity,best=float.PositiveInfinity;int triangle=-1;
            var lp=transform.InverseTransformPoint(point);
            foreach(int index in candidates)
            {
                var t=geometry.triangles[index];if(Profile(t.material).maximumIndentation<=0)continue;
                var a=geometry.vertices[t.a].position;var b=geometry.vertices[t.b].position;var c=geometry.vertices[t.c].position;
                nearest=Mathf.Min(nearest,Vector3.Distance(point,transform.TransformPoint(a)),Vector3.Distance(point,transform.TransformPoint(b)),Vector3.Distance(point,transform.TransformPoint(c)));
                float distance=(TissueSpatialIndex.ClosestTriangle(lp,a,b,c)-lp).sqrMagnitude;if(distance<best){best=distance;triangle=index;}
            }
            if(triangle<0||nearest<radius*0.5f||geometry.vertices.Count>=Mathf.Min(system.maximumVerticesPerMesh,original.vertexCount*system.maximumGrowthFactor)||geometry.triangles.Count+2>system.maximumTrianglesPerMesh||!system.ReserveVertices(1))return;
            var source=geometry.triangles[triangle];var va=geometry.vertices[source.a];var vb=geometry.vertices[source.b];var vc=geometry.vertices[source.c];
            var p=TissueSpatialIndex.ClosestTriangle(lp,va.position,vb.position,vc.position);
            // An interior fan adds a pressure sample without splitting shared triangle edges.
            p=Vector3.Lerp(p,(va.position+vb.position+vc.position)/3,0.03f);
            var ab=vb.position-va.position;var ac=vc.position-va.position;var ap=p-va.position;
            float aa=Vector3.Dot(ab,ab),bb=Vector3.Dot(ab,ac),cc=Vector3.Dot(ac,ac),d=aa*cc-bb*bb;
            if(Mathf.Abs(d)<1e-30f){system.ReserveVertices(-1);return;}
            float bWeight=(cc*Vector3.Dot(ap,ab)-bb*Vector3.Dot(ap,ac))/d,cWeight=(aa*Vector3.Dot(ap,ac)-bb*Vector3.Dot(ap,ab))/d;
            var vertex=TissueVertex.Lerp(TissueVertex.Lerp(va,vb,bWeight/Mathf.Max(0.000001f,1-cWeight)),vc,cWeight);
            int id=geometry.vertices.Count;geometry.vertices.Add(vertex);
            geometry.triangles[triangle]=new TissueTriangle(source.a,source.b,id,source.material,source.island);
            geometry.triangles.Add(new TissueTriangle(source.b,source.c,id,source.material,source.island));geometry.triangles.Add(new TissueTriangle(source.c,source.a,id,source.material,source.island));
            geometry.Upload(runtimeMesh);RebuildIndex();
        }
        internal bool Stroke(BladeVolume blade, Vector3 point, Vector3 normal, Vector3 motion, TissueProfile profile)
        {
            if(Busy||geometry==null)
            {
                if(HasCache&&queuedStrokes.Count<system.maximumQueuedBladeSamples)queuedStrokes.Enqueue(new StrokeSample{blade=blade,point=point,normal=normal,motion=motion,profile=profile,time=Time.time});
                return false;
            }
            if (!profile.CanCut) { LastCutResult=CutResult.Uncuttable;travel=0;return false; }
            if(Time.time-lastContact>0.12f||Vector3.Distance(point,lastContactPoint)>0.04f)travel=0;
            lastContact=Time.time;lastContactPoint=point;
            travel+=Vector3.ProjectOnPlane(motion,normal).magnitude;
            if(travel<profile.TravelThreshold)return false;
            int vertexLimit=Mathf.Min(system.maximumVerticesPerMesh,Mathf.Max(minimumCutVertexBudget,Mathf.Max(original.vertexCount*system.maximumGrowthFactor,original.vertexCount+256)));
            int triangleLimit=system.maximumTrianglesPerMesh;
            var allowed=new bool[geometry.materialCount];for(int i=0;i<allowed.Length;i++)allowed[i]=Profile(i).CanCut;
            var input=geometry;var index=spatial;var matrix=transform.localToWorldMatrix;float thickness=profile.surfaceThickness;
            bool collectBlood=false;
            if(system.bloodEffects&&system.bloodEffects.isActiveAndEnabled)
                for(int i=0;i<originalMaterials.Length;i++)if(Profile(i).bloodFlow!=BloodFlow.None){collectBlood=true;break;}
            collectBlood|=CutCommitted!=null;
            int cutGeneration=generation;
            bool keepComponents=retainComponents;
            float tolerance=system.weldTolerance/Mathf.Max(0.00001f,transform.lossyScale.magnitude/1.732f),padding=LocalPadding();int interior=interiorIndex;
            CutWork Calculate()
            {
                var work=new CutWork{generation=cutGeneration,blade=blade};
                work.status=FiniteMeshCutter.Subtract(input,index,matrix,blade,m=>allowed[Mathf.Clamp(m,0,allowed.Length-1)],interior,thickness,vertexLimit,triangleLimit,out var next,collectBlood?work.cutSurfaces:null);
                if(work.status!=CutResult.Changed)return work;
                if(keepComponents){work.retained=next;work.spatial=new TissueSpatialIndex(next,padding);return work;}
                var components=next.Components(tolerance);
                var largest=new Dictionary<int,List<int>>();var fragments=new List<List<int>>();
                foreach(var component in components)
                {
                    int island=next.triangles[component[0]].island;
                    if(!largest.TryGetValue(island,out var existing))largest.Add(island,component);
                    else if(next.Area(component)>next.Area(existing)){fragments.Add(existing);largest[island]=component;}else fragments.Add(component);
                }
                var keep=new List<int>();foreach(var component in largest.Values)keep.AddRange(component);
                work.retained=fragments.Count>0?next.Extract(keep):next;
                foreach(var fragment in fragments){work.areas.Add(next.Area(fragment));work.fragments.Add(next.Extract(fragment));}
                work.spatial=new TissueSpatialIndex(work.retained,padding);
                return work;
            }
            if(system.backgroundGeometry&&geometry.triangles.Count>512)
            {
                if(!system.TryBeginJob())return false;
                jobReserved=true;pendingProfile=profile;pendingMotion=motion;cutTask=Task.Run(Calculate);return false;
            }
            return ApplyCut(Calculate(),profile,motion);
        }
        bool ApplyCut(CutWork work,TissueProfile profile,Vector3 motion)
        {
            if(work.generation!=generation)return false;
            LastCutResult=work.status;
            if(work.status!=CutResult.Changed)
            {
                if(work.status==CutResult.GeometryLimit)system.ReportLimit("Cut mesh budget reached on "+name+"; vertices="+geometry.vertices.Count+", triangles="+geometry.triangles.Count+". The rejected stroke did not change the mesh.");
                return false;
            }
            var retained=work.retained;
            if(!system.CanDetach(work.fragments.Count,detachedCount)){LastCutResult=CutResult.GeometryLimit;system.ReportLimit("Detached-piece limit reached; this separating cut was blocked.");return false;}
            for(int i=0;i<work.fragments.Count;i++)
                if(work.areas[i]*transform.lossyScale.sqrMagnitude/3<system.minimumFragmentArea||work.fragments[i].triangles.Count>system.maximumFragmentTriangles){LastCutResult=CutResult.GeometryLimit;system.ReportLimit("This cut would create a fragment outside the configured size budget.");return false;}
            int oldCount=runtimeMesh?runtimeMesh.vertexCount:0;
            if(!system.CanReserveVertices(retained.vertices.Count-oldCount)){LastCutResult=CutResult.GeometryLimit;system.ReportLimit("Runtime mesh vertex budget reached.");return false;}
            if(!EnsureRuntimeMesh())return false;
            oldCount=runtimeMesh.vertexCount;
            system.ReserveVertices(retained.vertices.Count-oldCount);
            var mats=new Material[interiorIndex+1];Array.Copy(originalMaterials,mats,interiorIndex);mats[interiorIndex]=profile.interiorMaterial?profile.interiorMaterial:originalMaterials[0];meshRenderer.sharedMaterials=mats;
            profiles[interiorIndex]=profile;
            foreach(var fragment in work.fragments){system.SpawnFragment(this,fragment,mats,profile,motion);detachedCount++;}
            geometry=retained;spatial=work.spatial;moving.Clear();
            for(int i=0;i<geometry.vertices.Count;i++)if((geometry.vertices[i].position-geometry.vertices[i].rest).sqrMagnitude>1e-16f)moving[i]=new Spring{profile=profile,until=Time.time,target=Vector3.zero,maximum=contactMaximum};
            geometry.Upload(runtimeMesh);edited=true;travel=0;UpdateCollider(true);
            LastCommittedBlade=work.blade;CutCommitted?.Invoke(this,work.cutSurfaces);
            if(!suppressAutomaticBleeding&&system.bloodEffects&&system.bloodEffects.isActiveAndEnabled)
            {
                work.cutSurfaces.Sort((a,b)=>b.worldArea.CompareTo(a.worldArea));
                foreach(var surface in work.cutSurfaces)
                {
                    // Generated wound walls reuse a generic interior slot, not a vessel identity.
                    if(surface.material>=originalMaterials.Length)continue;
                    system.bloodEffects.RegisterCut(this,surface,Profile(surface.material),originalMaterials[surface.material]);
                }
            }
            return true;
        }
        internal void TickDeformation(float dt)
        {
            if(FreezeContactDeformation||Busy||geometry==null||moving.Count==0||!runtimeMesh)return;
            dt=Mathf.Min(dt,0.033f);springKeys.Clear();springKeys.AddRange(moving.Keys);
            foreach(int id in springKeys)
            {
                var s=moving[id];var v=geometry.vertices[id];var offset=v.position-v.rest;var target=Time.time<=s.until?s.target:Vector3.zero;
                // Semi-implicit spring integration, with bounded displacement for tracking noise.
                int steps=3;float h=dt/steps;
                for(int i=0;i<steps;i++){s.velocity+=((target-offset)*s.profile.springStiffness-s.velocity*s.profile.damping)*h;offset+=s.velocity*h;}
                var worldOffset=Vector3.ClampMagnitude(transform.TransformVector(offset),s.maximum>0?s.maximum:system.maximumDeformation);offset=transform.InverseTransformVector(worldOffset);
                if(Time.time>s.until&&offset.sqrMagnitude<1e-12f&&s.velocity.sqrMagnitude<1e-10f){v.position=v.rest;moving.Remove(id);}else{v.position=v.rest+offset;moving[id]=s;}
                geometry.vertices[id]=v;
            }
            if(positionBuffer==null||positionBuffer.Length!=geometry.vertices.Count)positionBuffer=new Vector3[geometry.vertices.Count];
            for(int i=0;i<positionBuffer.Length;i++)positionBuffer[i]=geometry.vertices[i].position;runtimeMesh.vertices=positionBuffer;runtimeMesh.RecalculateBounds();
            colliderDirty=true;UpdateCollider();
            if(Time.time>=nextNormals){runtimeMesh.RecalculateNormals();nextNormals=Time.time+0.12f;}
            if(moving.Count==0)UpdateCollider(true);
        }
        internal void UpdateCollider(bool force=false)
        {
            if((!system.fragmentBodyCollisions&&!system.scalpelBodyCollisions&&contactMaximum<=0)||(!force&&bodyCollider&&(!colliderDirty||Time.time<nextCollider)))return;
            if(!bodyCollider)bodyCollider=GetComponent<MeshCollider>();
            if(!bodyCollider){bodyCollider=gameObject.AddComponent<MeshCollider>();ownsCollider=true;}
            bodyCollider.isTrigger=false;bodyCollider.contactOffset=0.0001f;bodyCollider.enabled=true;
            // Static concave body collider; detached fragments use cheap dynamic boxes.
            bodyCollider.sharedMesh=null;bodyCollider.sharedMesh=runtimeMesh?runtimeMesh:original;nextCollider=Time.time+0.1f;colliderDirty=false;
        }
        internal void WarmCollider(){lastCollisionUse=Time.time;if(bodyCollider){bodyCollider.enabled=true;return;}UpdateCollider(true);}
        internal void SleepCollider(){if(ownsCollider&&bodyCollider)bodyCollider.enabled=false;}
        internal void ReleaseCache()
        {
            if(HasDeformation||Busy)return;
            geometry=null;spatial=null;positionBuffer=null;warmingGeometry=null;warmingTriangles=null;
            if(runtimeMesh&&!edited){system.ReserveVertices(-runtimeMesh.vertexCount);filter.sharedMesh=original;if(bodyCollider)bodyCollider.sharedMesh=original;Destroy(runtimeMesh);runtimeMesh=null;}
        }
        public void ResetForAttempt()
        {
            generation++;ClearQueuedStrokes();moving.Clear();geometry=null;spatial=null;warmingGeometry=null;warmingTriangles=null;contactMaximum=0;
            positionBuffer=null;edited=false;initialized=false;failed=false;detachedCount=0;LastCutResult=CutResult.NoIntersection;
            if(runtimeMesh){if(system)system.ReserveVertices(-runtimeMesh.vertexCount);if(filter)filter.sharedMesh=original;Destroy(runtimeMesh);runtimeMesh=null;}
            if(meshRenderer&&originalMaterials!=null)meshRenderer.sharedMaterials=originalMaterials;
            if(bodyCollider){bodyCollider.sharedMesh=original;bodyCollider.enabled=!ownsCollider;}
            colliderDirty=false;lastContact=travel=0;
            // Worker inputs are managed snapshots. Keep reservations until completion, but reject their old generation.
        }
        void OnDestroy()
        {
            ReleaseJob();
            if(ownsCollider&&bodyCollider)Destroy(bodyCollider);
            if(runtimeMesh){if(system)system.ReserveVertices(-runtimeMesh.vertexCount);Destroy(runtimeMesh);}
        }
    }
}

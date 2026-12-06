using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Six shared anatomical controls and one GPU-skinned chest surface. No per-frame vertex uploads.</summary>
    public sealed class DclPatientBreathing : IDisposable
    {
        sealed class Attachment
        {
            public Transform item,parent;
            public Vector3 position,scale;
            public Quaternion rotation;
            public int sibling;
        }
        sealed class Group
        {
            public Transform control;
            public Vector3 pivot;
            public readonly List<Attachment> attachments=new List<Attachment>();
        }
        sealed class SkinSource { public MeshRenderer renderer; public bool enabled; }
        sealed class MaterialSlot { public MeshRenderer renderer; public int submesh; }

        readonly DclScenarioController owner;
        readonly DclBreathingSettings settings;
        readonly Transform frame,root;
        readonly Group leftLung,rightLung,leftRibs,rightRibs,sternum,diaphragm;
        readonly List<Group> groups=new List<Group>(6);
        readonly List<SkinSource> skinSources=new List<SkinSource>();
        readonly List<MaterialSlot> slots=new List<MaterialSlot>();
        readonly List<GameObject> proxies=new List<GameObject>(2);
        readonly Dictionary<Transform,int> originalOrder=new Dictionary<Transform,int>();
        readonly DclBreathCycle cycle=new DclBreathCycle();
        SkinnedMeshRenderer chest;
        Mesh chestMesh;
        DclPatient patient;
        bool active=true,disposed;
        float lower,upper,halfWidth,back,front;
        float appliedExpansion=float.NaN;
        Vector4 appliedSettings;
        public DclBreathCycle Cycle=>cycle;
        public float InspirationFraction=>Mathf.Clamp(settings.inspirationFraction,.2f,.7f);
        public float Expansion {get;private set;}
        public int LungRootCount {get;private set;}
        public int MovedRootCount {get;private set;}
        public int SkinVertexCount=>chestMesh?chestMesh.vertexCount:0;
        public int SkinSourceCount=>skinSources.Count;
        public int ControlCount=>groups.Count;
        public int DrapeMaterialSlot {get;private set;}=-1;
        public SkinnedMeshRenderer Chest=>chest;
        public Transform LeftLungControl=>leftLung.control;
        public Transform RightLungControl=>rightLung.control;
        public Transform DiaphragmControl=>diaphragm.control;
#if UNITY_EDITOR
        internal bool ManualPose;
#endif

        public DclPatientBreathing(DclScenarioController scenario)
        {
            owner=scenario;frame=owner.Access.Frame;
            settings=owner.profile.breathing??new DclBreathingSettings();
            root=new GameObject("Patient breathing rig").transform;root.SetParent(frame,false);
            try
            {
                var filters=owner.cuttingSystem.humanModel.GetComponentsInChildren<MeshFilter>(true);
                foreach(var filter in filters)originalOrder[filter.transform]=filter.transform.GetSiblingIndex();
                var left=new List<MeshFilter>();var right=new List<MeshFilter>();MeshFilter dome=null;
                foreach(var filter in filters)
                {
                    if(!filter.sharedMesh||filter.transform.IsChildOf(frame))continue;
                    string n=filter.name;
                    if(n.Contains("lobe of left lung")&&!n.EndsWith(".t",StringComparison.Ordinal)&&!n.EndsWith(".j",StringComparison.Ordinal))left.Add(filter);
                    if(n.Contains("lobe of right lung")&&!n.EndsWith(".t",StringComparison.Ordinal)&&!n.EndsWith(".j",StringComparison.Ordinal))right.Add(filter);
                    if(n=="Diaphragm"&&filter.transform.parent&&filter.transform.parent.name=="Muscular System")dome=filter;
                }
                if(left.Count==0||right.Count==0)throw new InvalidOperationException("Breathing needs the named left and right lung lobes.");
                Bounds lungs=BoundsOf(left);lungs.Encapsulate(BoundsOf(right));
                lower=Mathf.Max(owner.Access.HalfLength+.035f,lungs.min.z-.01f);
                upper=Mathf.Max(lower+.15f,lungs.max.z+.06f);
                halfWidth=Mathf.Clamp(Mathf.Max(Mathf.Abs(lungs.min.x),Mathf.Abs(lungs.max.x))+.055f,.12f,.35f);
                back=lungs.min.y-.01f;front=lungs.max.y+.025f;
                leftLung=CreateGroup("Left lung",LungPivot(left));rightLung=CreateGroup("Right lung",LungPivot(right));
                float centerZ=(lower+upper)*.5f;
                leftRibs=CreateGroup("Left thorax",new Vector3(0,back,centerZ));
                rightRibs=CreateGroup("Right thorax",new Vector3(0,back,centerZ));
                sternum=CreateGroup("Sternum",new Vector3(0,front,centerZ));
                diaphragm=CreateGroup("Diaphragm",dome?LocalBounds(dome).center:new Vector3(0,back,lower));
                foreach(var lobe in left){Attach(leftLung,lobe.transform);LungRootCount++;}
                foreach(var lobe in right){Attach(rightLung,lobe.transform);LungRootCount++;}
                if(dome)Attach(diaphragm,dome.transform);
                foreach(var filter in filters)
                {
                    if(!filter.sharedMesh||!filter.transform.parent||filter.transform.parent.name!="Skeletal System")continue;
                    string n=filter.name;
                    if((n.EndsWith(" rib.l",StringComparison.Ordinal)||n.StartsWith("Costal cartilage of",StringComparison.Ordinal)&&n.EndsWith(".l",StringComparison.Ordinal)))Attach(leftRibs,filter.transform);
                    else if((n.EndsWith(" rib.r",StringComparison.Ordinal)||n.StartsWith("Costal cartilage of",StringComparison.Ordinal)&&n.EndsWith(".r",StringComparison.Ordinal)))Attach(rightRibs,filter.transform);
                    else if(n=="Body of sternum"||n=="Manubrium of sternum")Attach(sternum,filter.transform);
                }
                var surfaces=new List<MeshFilter>(filters);
                // The scene's baked operating drape must rise with the covered chest as well.
                foreach(var sceneRoot in owner.gameObject.scene.GetRootGameObjects())
                    if(sceneRoot.name=="Cloth")surfaces.AddRange(sceneRoot.GetComponentsInChildren<MeshFilter>(true));
                BuildChest(surfaces.ToArray());
                if(chest) { AddProxy(leftRibs,-1);AddProxy(rightRibs,1); }
                ApplyPose(0);
            }
            catch { Dispose();throw; }
        }

        Bounds LocalBounds(MeshFilter filter)
        {
            var source=filter.sharedMesh.bounds;var matrix=frame.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var bounds=new Bounds(matrix.MultiplyPoint3x4(source.center),Vector3.zero);
            for(int i=0;i<8;i++)bounds.Encapsulate(matrix.MultiplyPoint3x4(source.center+Vector3.Scale(source.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            return bounds;
        }
        Bounds BoundsOf(List<MeshFilter> filters){var bounds=LocalBounds(filters[0]);for(int i=1;i<filters.Count;i++)bounds.Encapsulate(LocalBounds(filters[i]));return bounds;}
        Vector3 LungPivot(List<MeshFilter> filters)
        {
            foreach(var filter in filters)
                foreach(var landmark in filter.GetComponentsInChildren<MeshFilter>(true))
                    if(landmark.sharedMesh&&(landmark.name=="Root of lung.t"||landmark.name=="Hilum of lung.t"))return LocalBounds(landmark).center;
            var bounds=BoundsOf(filters);
            return new Vector3(bounds.center.x*.35f,bounds.min.y+.02f,bounds.center.z+.03f);
        }
        Group CreateGroup(string name,Vector3 pivot)
        {
            var group=new Group{control=new GameObject(name+" breathing control").transform,pivot=pivot};
            group.control.SetParent(root,false);group.control.localPosition=pivot;groups.Add(group);return group;
        }
        void Attach(Group group,Transform item)
        {
            group.attachments.Add(new Attachment{item=item,parent=item.parent,position=item.localPosition,rotation=item.localRotation,scale=item.localScale,sibling=originalOrder.TryGetValue(item,out int order)?order:item.GetSiblingIndex()});
            item.SetParent(group.control,true);MovedRootCount++;
        }

        internal float ChestWeight(Vector3 local)
        {
            // The abdominal opening, xiphoid and pelvis have exactly zero respiratory skin displacement.
            float axial=Mathf.SmoothStep(0,1,(local.z-lower)/.09f)*(1-Mathf.SmoothStep(0,1,(local.z-upper+.035f)/.10f));
            float lateral=1-Mathf.SmoothStep(0,1,(Mathf.Abs(local.x)-halfWidth*.8f)/(halfWidth*.45f));
            float anterior=Mathf.SmoothStep(0,1,(local.y-back)/Mathf.Max(.04f,front-back));
            return Mathf.Clamp01(axial*lateral*anterior);
        }
        BoneWeight Weight(Vector3 point)
        {
            float weight=ChestWeight(point);
            float side=Mathf.Clamp01(.5f+point.x/(halfWidth*2));
            float center=weight*(1-Mathf.Clamp01(Mathf.Abs(point.x)/halfWidth))*.35f;
            return new BoneWeight{boneIndex0=0,weight0=1-weight,boneIndex1=1,weight1=(weight-center)*(1-side),boneIndex2=2,weight2=(weight-center)*side,boneIndex3=3,weight3=center};
        }
        void BuildChest(MeshFilter[] filters)
        {
            var materials=new List<Material>();var pieces=new List<List<CombineInstance>>();
            var temporaries=new List<Mesh>();
            foreach(var filter in filters)
            {
                var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();
                if(!mesh||!mesh.isReadable||!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy||filter.transform.IsChildOf(frame))continue;
                bool skin=filter.name=="Cloth"&&filter.transform.root.gameObject.scene==owner.gameObject.scene;
                foreach(var material in renderer.sharedMaterials)skin|=DclArt.IsSkin(material);
                if(!skin)continue;
                var bounds=LocalBounds(filter);
                if(bounds.max.z<=lower||bounds.min.z>=upper+.07f||bounds.min.x>halfWidth*1.25f||bounds.max.x< -halfWidth*1.25f)continue;
                var vertices=mesh.vertices;var matrix=frame.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                bool affected=false;foreach(var vertex in vertices)if(ChestWeight(matrix.MultiplyPoint3x4(vertex))>.0001f){affected=true;break;}
                if(!affected)continue;
                // Source meshes and colliders remain available to the operative geometry system.
                skinSources.Add(new SkinSource{renderer=renderer,enabled=renderer.enabled});
                var sourceMaterials=renderer.sharedMaterials;
                for(int submesh=0;submesh<mesh.subMeshCount;submesh++)
                {
                    var material=sourceMaterials[Mathf.Min(submesh,sourceMaterials.Length-1)];int slot=materials.IndexOf(material);
                    if(slot<0){slot=materials.Count;materials.Add(material);pieces.Add(new List<CombineInstance>());slots.Add(new MaterialSlot{renderer=renderer,submesh=Mathf.Min(submesh,sourceMaterials.Length-1)});}
                    if(filter.name=="Cloth")DrapeMaterialSlot=slot;
                    pieces[slot].Add(new CombineInstance{mesh=mesh,subMeshIndex=submesh,transform=matrix});
                }
            }
            if(skinSources.Count==0)return;
            try
            {
                var combines=new CombineInstance[pieces.Count];
                for(int i=0;i<pieces.Count;i++)
                {
                    var part=new Mesh{name="Breathing skin material batch",indexFormat=IndexFormat.UInt32};temporaries.Add(part);
                    part.CombineMeshes(pieces[i].ToArray(),true,true,false);combines[i]=new CombineInstance{mesh=part,transform=Matrix4x4.identity};
                }
                chestMesh=new Mesh{name="Patient chest breathing (runtime)",indexFormat=IndexFormat.UInt32};
                chestMesh.CombineMeshes(combines,false,true,false);
                var points=chestMesh.vertices;var weights=new BoneWeight[points.Length];for(int i=0;i<points.Length;i++)weights[i]=Weight(points[i]);chestMesh.boneWeights=weights;
                var bones=new[]{root,leftRibs.control,rightRibs.control,sternum.control};var poses=new Matrix4x4[bones.Length];
                for(int i=0;i<bones.Length;i++)poses[i]=bones[i].worldToLocalMatrix*frame.localToWorldMatrix;chestMesh.bindposes=poses;
                var go=new GameObject("Chest skin (four-bone GPU surface)");go.transform.SetParent(root,false);go.layer=skinSources[0].renderer.gameObject.layer;
                chest=go.AddComponent<SkinnedMeshRenderer>();chest.sharedMesh=chestMesh;chest.sharedMaterials=materials.ToArray();chest.bones=bones;chest.rootBone=root;
                var expanded=chestMesh.bounds;expanded.Expand(.05f);chest.localBounds=expanded;
                chest.quality=SkinQuality.Bone4;chest.updateWhenOffscreen=false;
                chest.shadowCastingMode=skinSources[0].renderer.shadowCastingMode;chest.receiveShadows=skinSources[0].renderer.receiveShadows;
                foreach(var source in skinSources)source.renderer.enabled=false;
            }
            finally{foreach(var mesh in temporaries)UnityEngine.Object.Destroy(mesh);}
        }

        void AddProxy(Group group,float side)
        {
            var go=new GameObject("Breathing chest contact proxy");go.transform.SetParent(group.control,false);
            float radius=Mathf.Clamp(halfWidth*.32f,.035f,.085f);
            Vector3 center=new Vector3(side*halfWidth*.44f,front-radius,(lower+upper)*.5f);
            go.transform.localPosition=center-group.pivot;
            var collider=go.AddComponent<CapsuleCollider>();collider.direction=2;collider.radius=radius;collider.height=Mathf.Max(radius*2,upper-lower-.04f);collider.contactOffset=.0005f;
            var body=go.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            proxies.Add(go);
        }
        public void Tick(float dt)
        {
            if(disposed)return;
            var current=owner.Recorder?.Report?.patient;
            if(patient!=current){Reset();patient=current;}
            if(current!=null)cycle.Advance(dt,current.respiratoryRate);
            if(!settings.enabled){if(active)Suspend();return;}
            if(!active)Resume();
#if UNITY_EDITOR
            if(ManualPose)return;
#endif
            ApplyPose(cycle.Expansion(InspirationFraction));
        }
        internal void ApplyPose(float expansion)
        {
            Expansion=Mathf.Clamp01(expansion);
            if(disposed||!active||!root)return;
            var configuration=new Vector4(settings.chestRise,settings.lateralExpansion,settings.lungExpansion,settings.diaphragmTravel);
            if(appliedExpansion==Expansion&&configuration.Equals(appliedSettings))return;
            appliedExpansion=Expansion;appliedSettings=configuration;
            float e=Expansion,rise=Mathf.Clamp(settings.chestRise,0,.015f)*e,lateral=Mathf.Clamp(settings.lateralExpansion,0,.01f)*e;
            foreach(var group in groups)if(group.control){group.control.localPosition=group.pivot;group.control.localRotation=Quaternion.identity;group.control.localScale=Vector3.one;}
            if(leftLung==null||rightLung==null||leftRibs==null||rightRibs==null||sternum==null||diaphragm==null)return;
            float lungScale=1+Mathf.Clamp(settings.lungExpansion,0,.12f)*e;
            leftLung.control.localScale=rightLung.control.localScale=Vector3.one*lungScale;
            leftLung.control.localPosition-=Vector3.forward*(.002f*e);rightLung.control.localPosition-=Vector3.forward*(.002f*e);
            leftRibs.control.localPosition+=new Vector3(-lateral,rise*.8f,0);rightRibs.control.localPosition+=new Vector3(lateral,rise*.8f,0);
            leftRibs.control.localRotation=Quaternion.AngleAxis(.7f*e,Vector3.forward);rightRibs.control.localRotation=Quaternion.AngleAxis(-.7f*e,Vector3.forward);
            sternum.control.localPosition+=Vector3.up*rise;
            diaphragm.control.localPosition-=Vector3.forward*(Mathf.Clamp(settings.diaphragmTravel,0,.025f)*e);
            diaphragm.control.localScale=new Vector3(1,1,1-.035f*e);
        }
        public void Reset(){cycle.Reset();patient=owner.Recorder?.Report?.patient;ApplyPose(0);}
        public void Suspend()
        {
            if(disposed||!active)return;
            ApplyPose(0);
            var restored=new List<Attachment>();
            foreach(var group in groups)foreach(var item in group.attachments)
                if(item.item&&item.parent){item.item.SetParent(item.parent,false);item.item.localPosition=item.position;item.item.localRotation=item.rotation;item.item.localScale=item.scale;restored.Add(item);}
            restored.Sort((a,b)=>a.sibling.CompareTo(b.sibling));foreach(var item in restored)item.item.SetSiblingIndex(item.sibling);
            foreach(var source in skinSources)if(source.renderer)source.renderer.enabled=source.enabled;
            active=false;if(root)root.gameObject.SetActive(false);
        }
        public void Resume()
        {
            if(disposed||active||!settings.enabled)return;
            root.gameObject.SetActive(true);
            foreach(var group in groups)foreach(var item in group.attachments)if(item.item)item.item.SetParent(group.control,true);
            foreach(var source in skinSources)if(source.renderer)source.renderer.enabled=false;
            if(chest)
            {
                var materials=new Material[slots.Count];for(int i=0;i<materials.Length;i++){var values=slots[i].renderer.sharedMaterials;materials[i]=values[Mathf.Min(slots[i].submesh,values.Length-1)];}chest.sharedMaterials=materials;
            }
            active=true;appliedExpansion=float.NaN;ApplyPose(cycle.Expansion(InspirationFraction));
        }
        public void Dispose()
        {
            if(disposed)return;Suspend();disposed=true;
            if(chestMesh)UnityEngine.Object.Destroy(chestMesh);
            if(root)UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}

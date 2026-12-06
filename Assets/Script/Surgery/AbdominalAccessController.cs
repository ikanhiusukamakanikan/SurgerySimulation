using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Fits a surgical skin patch to the existing patient and presents assisted access locally.</summary>
    public sealed class AbdominalAccessController
    {
        public Transform Frame {get;private set;}
        public CuttableTissue Skin {get;private set;}
        public CuttableTissue RetractedSkin {get;private set;}
        public MeshCollider RetractionRim => rimCollider;
        public Vector3[] Reference {get;private set;}
        public float HalfLength {get;private set;}
        public float HalfWidth {get;private set;}
        public float Depth {get;private set;}
        public float CavityFloor {get;private set;}
        public float CavityHalfWidth=>HalfWidth*0.95f;
        public float Opening {get;private set;}
        public float OpenHalfWidth=>exposureWidth>0?exposureWidth:profile.openingHalfWidth;
        float exposureWidth;
        public void SetExposureWidth(float width){exposureWidth=Mathf.Clamp(width,profile.openingHalfWidth,HalfWidth*0.87f);SetOpening(Opening);}
        public readonly List<MeshCollider> ProtectedOrgans=new List<MeshCollider>();
        public readonly List<MeshCollider> BloodSurfaces=new List<MeshCollider>();
        readonly List<MeshCollider> ownedOrganColliders=new List<MeshCollider>();
        readonly DclArt art;
        readonly DclScenarioProfile profile;
        readonly List<MeshCollider> projectors=new List<MeshCollider>();
        readonly List<MeshCollider> temporaryColliders=new List<MeshCollider>();
        readonly Dictionary<MeshRenderer,Material[]> originalMaterials=new Dictionary<MeshRenderer,Material[]>();
        readonly Dictionary<Material,Material> masks=new Dictionary<Material,Material>();
        Mesh sourcePatch,flapMesh;
        Mesh rimMesh;
        GameObject rim;
        Vector3[] rimVertices;
        MeshRenderer patchRenderer;
        DclPatientColliders patientColliders;
        MeshCollider flapCollider,rimCollider;
        public int SolidAnatomyCount=>patientColliders?.Count??0;
        GameObject fascia,flaps,assistants;
        Vector3[] flapSource,flapVertices;
        Transform[] hands=new Transform[2];
        public DclOpeningAssistance OpeningAssistance {get;private set;}
        const int Across=16,Along=80;
        float[] heights;
        float navelX,navelZ;

        public AbdominalAccessController(DclArt assets,DclScenarioProfile settings){art=assets;profile=settings;}
        public void Build(Transform patient,SurgeryCuttingSystem cutting,Transform owner)
        {
            Transform upper=null,lower=null;
            foreach(var t in patient.GetComponentsInChildren<Transform>(true))
            {if(!upper&&t.name=="Xiphoid process")upper=t;if(!lower&&t.name=="Pubic symphysis")lower=t;}
            if(!upper||!lower)throw new InvalidOperationException("DCL needs Xiphoid process and Pubic symphysis landmarks. Inspect the patient assignment and landmark names.");
            var outward=patient.TransformDirection(Vector3.forward).normalized;
            CreateFrame((upper.position+lower.position)*0.5f,Quaternion.LookRotation((upper.position-lower.position).normalized,outward),owner);
            HalfLength=Vector3.Distance(upper.position,lower.position)*0.5f;
            HalfWidth=Mathf.Max(profile.openingHalfWidth*2,HalfLength*0.46f);
            var query=new Bounds(Frame.position,Vector3.one*(HalfLength*2+0.6f));
            var wallRenderers=new List<MeshRenderer>();
            Material skinTemplate=null;
            foreach(var f in patient.GetComponentsInChildren<MeshFilter>(false))
            {
                var r=f.GetComponent<MeshRenderer>();if(!f.sharedMesh||!f.sharedMesh.isReadable||!r||!r.enabled||!r.bounds.Intersects(query))continue;
                bool skin=false;foreach(var m in r.sharedMaterials)if(DclArt.IsSkin(m))skin=true;
                // The fitted incision patch owns a different UV layout from the
                // anatomy atlas. Preserve its matching untextured skin tint.
                if(skin&&!skinTemplate)foreach(var m in r.sharedMaterials)if(m&&m.name.StartsWith("Skin-",StringComparison.OrdinalIgnoreCase)&&!m.name.StartsWith("Skin-in",StringComparison.OrdinalIgnoreCase)&&(!m.HasProperty("_BaseMap")||!m.GetTexture("_BaseMap"))){skinTemplate=m;break;}
                var local=Frame.InverseTransformPoint(r.bounds.center);
                if(Mathf.Abs(local.x)>HalfWidth+r.bounds.extents.magnitude||Mathf.Abs(local.z)>HalfLength+r.bounds.extents.magnitude)continue;
                string name=f.name.ToLowerInvariant();
                bool fascia=false;foreach(var m in r.sharedMaterials)if(m&&m.name.Equals("Fascia",StringComparison.OrdinalIgnoreCase))fascia=true;
                if(skin||fascia||name.Contains("abdom")||name.Contains("oblique")||name.Contains("transvers")||name.Contains("fascia")||name.Contains("aponeurosis")||name.Contains("epigastric")||name=="linea alba"||name.Contains("peritoneum"))wallRenderers.Add(r);
                if(!skin)continue;
                var collider=f.GetComponent<MeshCollider>();if(!collider){collider=f.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=f.sharedMesh;temporaryColliders.Add(collider);}
                projectors.Add(collider);
            }
            if(projectors.Count==0)throw new InvalidOperationException("DCL could not find readable abdominal skin. Prepare MainScene and verify skin materials.");
            if(!skinTemplate)
                foreach(var renderer in patient.GetComponentsInChildren<MeshRenderer>(true))
                {
                    foreach(var material in renderer.sharedMaterials)
                        if(material&&material.name.StartsWith("Skin-",StringComparison.OrdinalIgnoreCase)&&!material.name.StartsWith("Skin-in",StringComparison.OrdinalIgnoreCase)&&(!material.HasProperty("_BaseMap")||!material.GetTexture("_BaseMap"))){skinTemplate=material;break;}
                    if(skinTemplate)break;
                }
            if(!Project(Vector3.zero,out var center))throw new InvalidOperationException("DCL midline landmarks did not project onto active skin.");
            if(skinTemplate){art.skin.SetColor("_BaseColor",skinTemplate.GetColor("_BaseColor"));if(skinTemplate.HasProperty("_Smoothness"))art.skin.SetFloat("_Smoothness",skinTemplate.GetFloat("_Smoothness"));}
            Frame.position=Frame.TransformPoint(center);
            int navelCount=0;Vector3 navel=Vector3.zero;
            foreach(var t in patient.GetComponentsInChildren<Transform>(true))if(t.name=="Umbilicus.r"||t.name=="Umbilicus.l"){navel+=t.position;navelCount++;}
            if(navelCount>0){var p=Frame.InverseTransformPoint(navel/navelCount);navelX=p.x;navelZ=p.z;}
            else if(profile.umbilicalDetour>0)throw new InvalidOperationException("Assign an anatomy model with Umbilicus.r/l landmarks, or set Umbilical Detour to zero for a reviewed straight reference.");
            SampleHeights();
            foreach(var c in temporaryColliders)c.enabled=false;projectors.Clear();
            Depth=profile.cavityDepth;
            foreach(var r in patient.GetComponentsInChildren<MeshRenderer>(false))
                if(r.name=="Liver"||r.name=="Spleen")Depth=Mathf.Max(Depth,Mathf.Clamp(-Frame.InverseTransformPoint(r.bounds.max).y+0.025f,0.08f,0.25f));
            foreach(var f in patient.GetComponentsInChildren<MeshFilter>(false))
            {
                string n=f.name.ToLowerInvariant();bool organ=n=="liver"||n=="spleen"||n=="stomach"||n.Contains("intestine")||n.Contains("colon")||n.Contains("jejunum")||n.Contains("ileum");
                var r=f.GetComponent<MeshRenderer>();if(!r||!r.enabled||!f.sharedMesh||!f.sharedMesh.isReadable||!r.bounds.Intersects(query))continue;
                if(!organ&&!IsInternalBloodSurface(n,r.sharedMaterials))continue;
                var c=f.GetComponent<MeshCollider>();if(!c){c=f.gameObject.AddComponent<MeshCollider>();c.sharedMesh=f.sharedMesh;ownedOrganColliders.Add(c);}BloodSurfaces.Add(c);if(organ)ProtectedOrgans.Add(c);
            }
            CavityFloor=-Depth-0.03f;
            foreach(var organ in ProtectedOrgans)
            {
                var bounds=organ.sharedMesh.bounds;var matrix=Frame.worldToLocalMatrix*organ.transform.localToWorldMatrix;
                for(int corner=0;corner<8;corner++)
                {
                    var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    CavityFloor=Mathf.Min(CavityFloor,matrix.MultiplyPoint3x4(point).y-0.01f);
                }
            }
            var maskSource=Resources.Load<Material>("Dcl/Anatomy Window");
            if(!maskSource)throw new InvalidOperationException("Missing DCL anatomy-window material.");
            foreach(var r in wallRenderers)
            {
                var materials=r.sharedMaterials;originalMaterials.Add(r,materials);
                var replacement=new Material[materials.Length];
                for(int i=0;i<materials.Length;i++)
                {
                    var original=materials[i];if(!original){replacement[i]=original;continue;}
                    if(!masks.TryGetValue(original,out var mask))
                    {
                        mask=art.Own(new Material(maskSource){name=original.name+" (DCL access window)"});
                        DclArt.CopySurface(original,mask);masks.Add(original,mask);
                    }
                    replacement[i]=mask;
                }
                r.sharedMaterials=replacement;
            }
            UpdateMask();
            BuildPatch(cutting);
            BuildOpening(cutting);
            BuildHands();
            patientColliders=new DclPatientColliders(patient,this,originalMaterials.Keys);
        }
        void CreateFrame(Vector3 position,Quaternion rotation,Transform owner)
        {Frame=new GameObject("DCL Abdominal Frame").transform;Frame.SetParent(owner,false);Frame.SetPositionAndRotation(position,rotation);}
        static bool IsInternalBloodSurface(string name,Material[] materials)
        {
            if(name.EndsWith(".j",StringComparison.Ordinal)||name.EndsWith(".t",StringComparison.Ordinal)||name.Contains("nerve")||name.Contains("arter")||name.Contains("vein")||name.Contains("duct"))return false;
            foreach(var material in materials)if(DclArt.IsSkin(material))return false;
            if(DclPatientColliders.IsMainAnatomy(name,materials)||name.Contains("omentum")||name.Contains("mesenter")||name.Contains("mesocolon"))return true;
            // Also accept segmented organs and replacement anatomy with different object names.
            foreach(var material in materials)
            {
                if(!material)continue;string m=material.name;
                if(m.StartsWith("Organ",StringComparison.OrdinalIgnoreCase)||m.Equals("Intestine",StringComparison.OrdinalIgnoreCase)||m.Equals("Gland",StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
        bool Project(Vector3 local,out Vector3 result)
        {
            var ray=new Ray(Frame.TransformPoint(new Vector3(local.x,0.6f,local.z)),-Frame.up);float best=float.PositiveInfinity;result=local;
            foreach(var collider in projectors)if(collider&&collider.Raycast(ray,out var hit,1.2f)&&hit.distance<best){best=hit.distance;result=Frame.InverseTransformPoint(hit.point);}
            return best<float.PositiveInfinity;
        }
        void SampleHeights()
        {
            heights=new float[(Across+1)*(Along+1)];int missed=0;
            for(int z=0;z<=Along;z++)for(int x=0;x<=Across;x++)
            {
                var point=new Vector3(Mathf.Lerp(-HalfWidth,HalfWidth,x/(float)Across),0,Mathf.Lerp(-HalfLength-0.015f,HalfLength+0.015f,z/(float)Along));
                if(Project(point,out var hit))heights[z*(Across+1)+x]=hit.y+0.0003f;else{heights[z*(Across+1)+x]=0;missed++;}
            }
            if(missed>heights.Length/8)throw new InvalidOperationException("DCL skin calibration missed more than 12.5% of the surface. Inspect the patient landmarks and active skin before training.");
            profile.GetIncisionRange(HalfLength,out float start,out float end);
            int count=Mathf.Max(3,Mathf.CeilToInt((end-start)/Mathf.Max(0.001f,profile.sampleSpacing))+1);Reference=new Vector3[count];
            for(int i=0;i<count;i++){float z=Mathf.Lerp(start,end,i/(float)(count-1));float x=GuideX(z);Reference[i]=new Vector3(x,Height(x,z)+0.0005f,z);}
        }
        public float GuideX(float z)=>profile.umbilicalDetour<=0?0:(navelX+profile.umbilicalDetour)*Mathf.Exp(-Mathf.Pow((z-navelZ)/0.045f,2));
        public float Height(float x,float z)
        {
            float gx=Mathf.Clamp01((x+HalfWidth)/(HalfWidth*2))*Across,gz=Mathf.Clamp01((z+HalfLength+0.015f)/(2*HalfLength+0.03f))*Along;
            int ix=Mathf.Min(Across-1,Mathf.FloorToInt(gx)),iz=Mathf.Min(Along-1,Mathf.FloorToInt(gz));
            return Mathf.Lerp(Mathf.Lerp(heights[iz*(Across+1)+ix],heights[iz*(Across+1)+ix+1],gx-ix),Mathf.Lerp(heights[(iz+1)*(Across+1)+ix],heights[(iz+1)*(Across+1)+ix+1],gx-ix),gz-iz);
        }
        void BuildPatch(SurgeryCuttingSystem cutting)
        {
            var vertices=new Vector3[(Across+1)*(Along+1)];var uv=new Vector2[vertices.Length];var indices=new List<int>();
            for(int z=0;z<=Along;z++)for(int x=0;x<=Across;x++)
            {int i=z*(Across+1)+x;float px=Mathf.Lerp(-HalfWidth,HalfWidth,x/(float)Across),pz=Mathf.Lerp(-HalfLength-0.015f,HalfLength+0.015f,z/(float)Along);vertices[i]=new Vector3(px,Height(px,pz),pz);uv[i]=new Vector2(x/(float)Across,z/(float)Along);
                if(x<Across&&z<Along){indices.AddRange(new[]{i,i+Across+1,i+1,i+1,i+Across+1,i+Across+2});}}
            sourcePatch=art.Own(new Mesh{name="DCL fitted abdominal skin"});sourcePatch.vertices=vertices;sourcePatch.uv=uv;sourcePatch.SetTriangles(indices,0);sourcePatch.RecalculateNormals();sourcePatch.RecalculateBounds();
            var go=new GameObject("Scored abdominal skin");go.transform.SetParent(Frame,false);go.AddComponent<MeshFilter>().sharedMesh=sourcePatch;
            patchRenderer=go.AddComponent<MeshRenderer>();patchRenderer.sharedMaterial=art.skin;patchRenderer.shadowCastingMode=ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh=sourcePatch;
            var tissue=go.AddComponent<CuttableTissue>();tissue.profileOverride=cutting.skin;tissue.retainComponents=true;tissue.minimumCutVertexBudget=profile.incisionVertexBudget;tissue.contactPadding=profile.incisionContactOffset;Skin=cutting.RegisterTissue(go);
            Skin.WarmCollider();
            var deep=art.Own(UnityEngine.Object.Instantiate(sourcePatch));deep.name="Simplified fitted deeper abdominal wall";
            var deepVertices=deep.vertices;for(int i=0;i<deepVertices.Length;i++)deepVertices[i].y-=0.006f;deep.vertices=deepVertices;deep.RecalculateBounds();
            fascia=new GameObject("Deeper wall (assisted access)");fascia.transform.SetParent(Frame,false);fascia.AddComponent<MeshFilter>().sharedMesh=deep;fascia.AddComponent<MeshRenderer>().sharedMaterial=art.fascia;
            fascia.AddComponent<MeshCollider>().sharedMesh=deep;
        }
        void BuildOpening(SurgeryCuttingSystem cutting)
        {
            var points=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            for(int side=-1;side<=1;side+=2)
            {
                int start=points.Count;
                for(int z=0;z<=Along;z++)for(int x=0;x<=Across/2;x++)
                {float pz=Mathf.Lerp(-HalfLength-0.015f,HalfLength+0.015f,z/(float)Along);float px=Mathf.Lerp(GuideX(pz)+side*0.0008f,side*HalfWidth,x/(Across*0.5f));points.Add(new Vector3(px,Height(px,pz),pz));uv.Add(new Vector2(x/(Across*0.5f),z/(float)Along));
                    if(x<Across/2&&z<Along){int i=start+z*(Across/2+1)+x,j=i+Across/2+1;if(side>0)tris.AddRange(new[]{i,j,i+1,i+1,j,j+1});else tris.AddRange(new[]{i,i+1,j,i+1,j+1,j});}}
            }
            flapSource=points.ToArray();flapVertices=(Vector3[])flapSource.Clone();flapMesh=art.Own(new Mesh{name="DCL retracted skin flaps"});flapMesh.vertices=flapVertices;flapMesh.SetUVs(0,uv);flapMesh.SetTriangles(tris,0);flapMesh.RecalculateNormals();
            flaps=new GameObject("Retracted abdominal wall");flaps.transform.SetParent(Frame,false);flaps.AddComponent<MeshFilter>().sharedMesh=flapMesh;flaps.AddComponent<MeshRenderer>().sharedMaterial=art.skin;flaps.SetActive(false);
            flapCollider=flaps.AddComponent<MeshCollider>();flapCollider.sharedMesh=flapMesh;flapCollider.contactOffset=0.0005f;
            RetractedSkin=cutting.RegisterTissue(flaps);RetractedSkin.profileOverride=cutting.skin;RetractedSkin.retainComponents=true;
            rimVertices=new Vector3[(Along+1)*4];var rimIndices=new int[Along*12];int index=0;
            for(int side=0;side<2;side++)for(int z=0;z<Along;z++)
            {int a=(side*(Along+1)+z)*2,b=a+2;if(side==0){rimIndices[index++]=a;rimIndices[index++]=a+1;rimIndices[index++]=b;rimIndices[index++]=b;rimIndices[index++]=a+1;rimIndices[index++]=b+1;}else{rimIndices[index++]=a;rimIndices[index++]=b;rimIndices[index++]=a+1;rimIndices[index++]=b;rimIndices[index++]=b+1;rimIndices[index++]=a+1;}}
            // Face the wound lumen so a finger inside the opening can collide with the inner wall.
            for(int i=0;i<rimIndices.Length;i+=3){int swap=rimIndices[i+1];rimIndices[i+1]=rimIndices[i+2];rimIndices[i+2]=swap;}
            rimMesh=art.Own(new Mesh{name="DCL wound cross section"});rimMesh.MarkDynamic();rimMesh.vertices=rimVertices;rimMesh.triangles=rimIndices;
            rim=new GameObject("Incised wall edges");rim.transform.SetParent(Frame,false);rim.AddComponent<MeshFilter>().sharedMesh=rimMesh;rim.AddComponent<MeshRenderer>().sharedMaterial=art.wall;rim.SetActive(false);
            rimCollider=rim.AddComponent<MeshCollider>();rimCollider.sharedMesh=null;rimCollider.contactOffset=0.0005f;
            // A dark cavity backing is below the organ surfaces, not a replacement for the existing organs.
            DclArt.Shape(Frame,"Cavity backing",PrimitiveType.Cube,new Vector3(0,CavityFloor-0.004f,0),new Vector3(HalfWidth*2,0.006f,HalfLength*2),art.dark);
        }
        void BuildHands()
        {
            assistants=new GameObject("Assistant hands and handheld retractors");assistants.transform.SetParent(Frame,false);
            OpeningAssistance=new DclOpeningAssistance(assistants.transform,profile,art);hands=OpeningAssistance.Roots;
            assistants.SetActive(false);
        }
        public void SetOpening(float amount)
        {
            // A new authored assistant pose invalidates all contact patches on the old flap pose.
            if(RetractedSkin)RetractedSkin.ResetForAttempt();
            Opening=Mathf.Clamp01(amount);bool open=Opening>0;patchRenderer.enabled=!open;assistants.SetActive(open);fascia.SetActive(Opening<0.28f);
            int half=flapSource.Length/2;
            for(int i=0;i<flapSource.Length;i++)
            {
                var point=flapSource[i];float edge=Mathf.Clamp01(1-Mathf.Abs(point.x)/HalfWidth);
                float axial=Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow(point.z/HalfLength,2)));
                point.x+=(i<half?-1:1)*OpenHalfWidth*Opening*axial*edge;
                point.y-=Opening*edge*0.012f;flapVertices[i]=point;
            }
            flapMesh.vertices=flapVertices;flapMesh.RecalculateNormals();flapMesh.RecalculateBounds();
            for(int side=0;side<2;side++)for(int z=0;z<=Along;z++)
            {int source=side*(flapSource.Length/2)+z*(Across/2+1);int target=(side*(Along+1)+z)*2;rimVertices[target]=flapVertices[source];rimVertices[target+1]=flapVertices[source]-Vector3.up*0.018f;}
            rimMesh.vertices=rimVertices;rimMesh.RecalculateNormals();rimMesh.RecalculateBounds();
            flapCollider.sharedMesh=null;flapCollider.sharedMesh=flapMesh;
            if(open){rimCollider.sharedMesh=null;rimCollider.sharedMesh=rimMesh;}
            // Populate the wound geometry before activating its collider. The rim
            // starts with placeholder zero vertices until the first opening pose.
            flaps.SetActive(open);rim.SetActive(open);
            for(int side=0;side<2;side++){float sign=side==0?-1:1;float x=GuideX(0)+sign*(0.005f+OpenHalfWidth*Opening);hands[side].localPosition=new Vector3(x,Height(x,0)-.014f,0);}
            var body=Skin.GetComponent<MeshCollider>();if(body)body.enabled=!open;
        }
        float nextRetractionRim;
        public void RefreshRetractionRim()
        {
            if(!RetractedSkin||!RetractedSkin.HasDeformation||RetractedSkin.geometry==null||Opening<.99f)return;
            var vertices=RetractedSkin.geometry.vertices;
            if(vertices.Count!=flapSource.Length)return;
            for(int side=0;side<2;side++)for(int z=0;z<=Along;z++)
            {
                int source=side*(flapSource.Length/2)+z*(Across/2+1),target=(side*(Along+1)+z)*2;
                rimVertices[target]=vertices[source].position;rimVertices[target+1]=rimVertices[target]-Vector3.up*.018f;
            }
            rimMesh.vertices=rimVertices;rimMesh.RecalculateNormals();rimMesh.RecalculateBounds();
            if(Time.unscaledTime>=nextRetractionRim){rimCollider.sharedMesh=null;rimCollider.sharedMesh=rimMesh;nextRetractionRim=Time.unscaledTime+.1f;}
        }
        public float RetractionSkinWeight(Vector3 local)
        {
            float edge=Mathf.Clamp01((HalfWidth-Mathf.Abs(local.x))/.035f);
            float axial=Mathf.Clamp01((HalfLength-Mathf.Abs(local.z))/.035f);
            return edge*axial;
        }
        public void UpdateMask()
        {Shader.SetGlobalMatrix("_DclWorldToLocal",Frame.worldToLocalMatrix);Shader.SetGlobalVector("_DclWindow",new Vector4(HalfWidth,HalfLength+0.015f,-Depth+0.005f,0.4f));}
        public bool InstrumentAccess(Vector3 handleWorld,Vector3 portsWorld)
        {
            for(int i=0;i<=12;i++)
            {
                var p=Frame.InverseTransformPoint(Vector3.Lerp(handleWorld,portsWorld,i/12f));
                if(p.y<CavityFloor-0.01f)return false;
                float mouth=OpenHalfWidth*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow(p.z/HalfLength,2)));
                bool inside=Mathf.Abs(p.z)<HalfLength&&Mathf.Abs(p.x-GuideX(p.z))<mouth;
                if(p.y<Height(p.x,p.z)-0.014f&&!inside)return false;
            }
            return true;
        }
        public void ReapplyMask()
        {foreach(var pair in originalMaterials)if(pair.Key){var replacement=new Material[pair.Value.Length];for(int i=0;i<replacement.Length;i++)replacement[i]=pair.Value[i]&&masks.TryGetValue(pair.Value[i],out var mask)?mask:pair.Value[i];pair.Key.sharedMaterials=replacement;}patientColliders?.SetWindow(true);UpdateMask();}
        public void Restore(bool cleanup=false)
        {foreach(var pair in originalMaterials)if(pair.Key)pair.Key.sharedMaterials=pair.Value;patientColliders?.SetWindow(false);if(cleanup){patientColliders?.Dispose();patientColliders=null;originalMaterials.Clear();foreach(var c in ownedOrganColliders)if(c)UnityEngine.Object.Destroy(c);foreach(var c in temporaryColliders)if(c)UnityEngine.Object.Destroy(c);}}
    }
}

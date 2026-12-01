using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Grayscale splatters clipped to receiving organ triangles, batched per organ.</summary>
    public sealed class CavityBloodDecals : IDisposable
    {
        const float SurfaceOffset=0.00035f,ProjectionDepth=0.018f;
        const int MaximumStamps=128,AttemptsPerSurface=48;
        sealed class Receiver
        {
            public MeshCollider collider;
            public MeshRenderer anatomy,renderer;
            public Mesh sourceMesh,mesh;
            public TissueGeometry geometry;
            public TissueSpatialIndex spatial;
            public Matrix4x4 lastMatrix;
            public readonly List<Vector3> localPoints=new List<Vector3>(),localNormals=new List<Vector3>();
            public readonly List<Vector3> points=new List<Vector3>(),normals=new List<Vector3>();
            public readonly List<Vector2> uv=new List<Vector2>();
            public readonly List<Color> colors=new List<Color>();
            public readonly List<int> triangles=new List<int>(),uploadedTriangles=new List<int>();
            public readonly List<int> sampleTriangles=new List<int>();
            public readonly List<float> sampleAreas=new List<float>();
            public readonly List<Vector3> centres=new List<Vector3>();
            public float area;
            public DclTissueFade fade;
            public readonly MaterialPropertyBlock fadeProperties=new MaterialPropertyBlock();
            public void Clear(){localPoints.Clear();localNormals.Clear();points.Clear();normals.Clear();uv.Clear();colors.Clear();triangles.Clear();uploadedTriangles.Clear();centres.Clear();mesh.Clear();}
        }
        struct Vertex {public Vector3 point,normal,brush;}
        readonly AbdominalAccessController access;
        readonly CavityBloodLiquid liquid;
        readonly DclScenarioProfile settings;
        readonly DclArt art;
        readonly GameObject root;
        readonly Material material;
        readonly Dictionary<MeshCollider,Receiver> receivers=new Dictionary<MeshCollider,Receiver>();
        readonly List<int> candidates=new List<int>();
        readonly Vertex[] polygonA=new Vertex[16],polygonB=new Vertex[16];
        bool visible,generated,disposed;
        uint random;
        float stainOpacity=1;
        public int StampCount {get;private set;}
        public int ReceiverCount {get;private set;}
        public Texture Mask=>material?material.GetTexture("_MaskTex"):null;
        public Color Tint=>material?material.GetColor("_BaseColor"):Color.clear;
        public bool Visible=>root&&root.activeInHierarchy;
        public float StainOpacity=>stainOpacity;
        public void SetStainOpacity(float value)
        {
            stainOpacity=Mathf.Clamp01(value);
            if(material&&material.HasProperty("_StainOpacity"))material.SetFloat("_StainOpacity",stainOpacity);
        }

        public CavityBloodDecals(AbdominalAccessController geometry,CavityBloodLiquid fluid,DclArt assets,DclScenarioProfile profile)
        {
            access=geometry;liquid=fluid;art=assets;settings=profile;
            root=new GameObject("Organ blood splatter decals");root.transform.SetParent(access.Frame,false);root.SetActive(false);
            var source=profile&&profile.bloodDecalMaterial?profile.bloodDecalMaterial:Resources.Load<Material>("SurgeryBlood/Organ Blood Splatter");
            if(!source||!source.HasProperty("_MaskTex")||!source.GetTexture("_MaskTex"))
            {Debug.LogWarning("Organ blood decals need a material with a grayscale _MaskTex.");return;}
            material=art.Own(new Material(source){name="DCL organ blood splatter"});
            if(profile)material.SetColor("_BaseColor",profile.bloodDecalTint);
        }
        public void SetVisible(bool value)
        {
            visible=value&&material&&(!settings||settings.organBloodDecals);
            if(visible&&!generated)Generate();
            root.SetActive(visible&&StampCount>0);if(visible)Tick(true);
        }
        public void Reset()
        {
            visible=generated=false;StampCount=ReceiverCount=0;
            foreach(var receiver in receivers.Values){receiver.Clear();receiver.renderer.enabled=false;}
            if(root)root.SetActive(false);
        }
        void Generate()
        {
            generated=true;random=719231;StampCount=0;
            if(settings)material.SetColor("_BaseColor",settings.bloodDecalTint);
            int wanted=Mathf.Clamp(settings?settings.bloodDecalCount:128,0,MaximumStamps);
            var size=settings?settings.bloodDecalSize:new Vector2(0.008f,0.045f);
            float minimum=Mathf.Clamp(size.x,0.004f,0.15f),maximum=Mathf.Clamp(size.y,minimum,0.18f);
            var surfaces=access.BloodSurfaces.Count>0?access.BloodSurfaces:access.ProtectedOrgans;
            var eligible=new List<Receiver>();
            foreach(var collider in surfaces)
            {
                if(!collider||!collider.enabled||!collider.gameObject.activeInHierarchy)continue;
                var receiver=GetReceiver(collider);if(receiver==null||!receiver.anatomy||!receiver.anatomy.enabled)continue;
                PrepareSamples(receiver);if(receiver.area>0)eligible.Add(receiver);
            }
            // Give each internal organ a turn before filling the larger visible surfaces.
            // Sampling the organ itself reaches sidewalls and deeper organs hidden by bowel/omentum.
            for(int i=eligible.Count-1;i>0;i--){int j=(int)(Next()*(i+1));var swap=eligible[i];eligible[i]=eligible[j];eligible[j]=swap;}
            foreach(var receiver in eligible)
            {
                if(StampCount>=wanted)break;
                if(StampSurface(receiver,minimum,maximum))StampCount++;
            }
            float top=0.1f;
            foreach(var collider in surfaces)
            {
                if(!collider)continue;var bounds=collider.bounds;
                for(int corner=0;corner<8;corner++)
                {
                    var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    top=Mathf.Max(top,access.Frame.InverseTransformPoint(point).y+0.025f);
                }
            }
            for(int attempt=0;attempt<wanted*80&&StampCount<wanted;attempt++)
            {
                // Alternate organ samples with fluid-adjacent splashes for natural clustering.
                if(attempt%3!=0&&eligible.Count>0)
                {
                    float total=0;foreach(var receiver in eligible)total+=Mathf.Sqrt(receiver.area);
                    float pick=Next()*total;var selected=eligible[eligible.Count-1];
                    foreach(var receiver in eligible){pick-=Mathf.Sqrt(receiver.area);if(pick<=0){selected=receiver;break;}}
                    if(StampSurface(selected,minimum,maximum))StampCount++;
                    continue;
                }
                float width=StampWidth(minimum,maximum);Vector3 p;
                if(liquid!=null&&liquid.ParticleCount>0&&Next()<0.75f)
                {
                    p=liquid.GetParticlePosition(Mathf.Min(liquid.ParticleCount-1,(int)(Next()*liquid.ParticleCount)));
                    p.x+=(Next()-0.5f)*width*1.4f;p.z+=(Next()-0.5f)*width*1.4f;
                }
                else
                {p=new Vector3((Next()*2-1)*access.OpenHalfWidth*0.9f,0,(Next()*2-1)*access.HalfLength*0.88f);p.x+=access.GuideX(p.z);}
                float ellipse=Mathf.Pow((p.x-access.GuideX(p.z))/access.OpenHalfWidth,2)+Mathf.Pow(p.z/access.HalfLength,2);
                if(ellipse>0.9f)continue;
                p.y=top;var ray=new Ray(access.Frame.TransformPoint(p),-access.Frame.up);
                MeshCollider target=null;RaycastHit closest=default;float distance=float.PositiveInfinity;
                foreach(var collider in surfaces)
                {
                    if(!collider||!collider.enabled||!collider.gameObject.activeInHierarchy||!collider.Raycast(ray,out var hit,top-access.CavityFloor+0.02f)||hit.distance>=distance)continue;
                    target=collider;closest=hit;distance=hit.distance;
                }
                if(!target||Vector3.Dot(closest.normal,access.Frame.up)<0.15f)continue;
                var receiving=GetReceiver(target);if(receiving==null||Crowded(receiving,closest.point,minimum))continue;
                float angle=Next()*Mathf.PI*2;
                if(!Project(target,closest.point,closest.normal,width,width*0.8f*Mathf.Lerp(0.8f,1.2f,Next()),angle))continue;
                receiving.centres.Add(closest.point);StampCount++;
            }
            ReceiverCount=0;
            foreach(var receiver in receivers.Values)if(receiver.localPoints.Count>0){Upload(receiver);ReceiverCount++;}
        }
        bool InCavity(Vector3 world)
        {
            var p=access.Frame.InverseTransformPoint(world);
            float ellipse=Mathf.Pow((p.x-access.GuideX(p.z))/access.HalfWidth,2)+Mathf.Pow(p.z/access.HalfLength,2);
            return ellipse<1&&p.y<0.015f&&p.y>access.CavityFloor;
        }
        void PrepareSamples(Receiver receiver)
        {
            receiver.sampleTriangles.Clear();receiver.sampleAreas.Clear();receiver.area=0;
            var matrix=receiver.collider.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
            for(int i=0;i<receiver.geometry.triangles.Count;i++)
            {
                var t=receiver.geometry.triangles[i];var a=receiver.geometry.vertices[t.a];var b=receiver.geometry.vertices[t.b];var c=receiver.geometry.vertices[t.c];
                var centre=matrix.MultiplyPoint3x4((a.position+b.position+c.position)/3);
                if(!InCavity(centre)||Vector3.Dot(normalMatrix.MultiplyVector(a.normal+b.normal+c.normal).normalized,access.Frame.up)<-0.15f)continue;
                float area=Vector3.Cross(matrix.MultiplyVector(b.position-a.position),matrix.MultiplyVector(c.position-a.position)).magnitude*0.5f;
                if(area<1e-10f)continue;
                receiver.area+=area;receiver.sampleTriangles.Add(i);receiver.sampleAreas.Add(receiver.area);
            }
        }
        bool StampSurface(Receiver receiver,float minimum,float maximum)
        {
            for(int attempt=0;attempt<AttemptsPerSurface;attempt++)
            {
                float pick=Next()*receiver.area;int index=receiver.sampleAreas.BinarySearch(pick);if(index<0)index=~index;
                var t=receiver.geometry.triangles[receiver.sampleTriangles[Mathf.Min(index,receiver.sampleTriangles.Count-1)]];
                var a=receiver.geometry.vertices[t.a];var b=receiver.geometry.vertices[t.b];var c=receiver.geometry.vertices[t.c];
                float u=Mathf.Sqrt(Next()),v=Next();var bary=new Vector3(1-u,u*(1-v),u*v);
                var transform=receiver.collider.transform;
                var point=transform.TransformPoint(a.position*bary.x+b.position*bary.y+c.position*bary.z);
                var normal=transform.worldToLocalMatrix.transpose.MultiplyVector(a.normal*bary.x+b.normal*bary.y+c.normal*bary.z).normalized;
                if(!InCavity(point)||Crowded(receiver,point,minimum))continue;
                // Confirm the external surface along its own normal, rather than casting only down.
                if(!receiver.collider.Raycast(new Ray(point+normal*ProjectionDepth,-normal),out var hit,ProjectionDepth*2))continue;
                if(!InCavity(hit.point)||Crowded(receiver,hit.point,minimum))continue;
                float width=Mathf.Min(StampWidth(minimum,maximum),Mathf.Max(minimum,Mathf.Sqrt(receiver.area)*0.8f));
                if(!Project(receiver.collider,hit.point,hit.normal,width,width*Mathf.Lerp(0.55f,1.15f,Next()),Next()*Mathf.PI*2))continue;
                receiver.centres.Add(hit.point);return true;
            }
            return false;
        }
        bool Crowded(Receiver receiver,Vector3 point,float minimum)
        {foreach(var centre in receiver.centres)if((point-centre).sqrMagnitude<minimum*minimum*0.24f)return true;return false;}
        float StampWidth(float minimum,float maximum)=>Mathf.Lerp(minimum,maximum,Mathf.Pow(Next(),1.65f));
        Receiver GetReceiver(MeshCollider collider)
        {
            if(!collider.sharedMesh||!collider.sharedMesh.isReadable)return null;
            if(receivers.TryGetValue(collider,out var receiver))
            {
                if(receiver.sourceMesh!=collider.sharedMesh||receiver.geometry.vertices.Count!=collider.sharedMesh.vertexCount)
                {receiver.sourceMesh=collider.sharedMesh;receiver.geometry=TissueGeometry.Read(receiver.sourceMesh,false);receiver.spatial=new TissueSpatialIndex(receiver.geometry,0);}
                return receiver;
            }
            var mesh=collider.sharedMesh;if(!mesh||!mesh.isReadable)return null;
            var data=TissueGeometry.Read(mesh,false);
            var go=new GameObject(collider.name+" blood decals");go.transform.SetParent(root.transform,false);
            var output=art.Own(new Mesh{name=collider.name+" conformed blood decals",indexFormat=IndexFormat.UInt32});output.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=output;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            receiver=new Receiver{collider=collider,anatomy=collider.GetComponent<MeshRenderer>(),renderer=renderer,sourceMesh=mesh,mesh=output,geometry=data,spatial=new TissueSpatialIndex(data,0),fade=collider.GetComponent<DclTissueFade>()};
            receivers.Add(collider,receiver);return receiver;
        }
        bool Project(MeshCollider collider,Vector3 centre,Vector3 normal,float width,float height,float angle)
        {
            var receiver=GetReceiver(collider);if(receiver==null)return false;
            normal.Normalize();var tangent=Vector3.ProjectOnPlane(access.Frame.right,normal).normalized;
            if(tangent.sqrMagnitude<0.5f)tangent=Vector3.ProjectOnPlane(access.Frame.forward,normal).normalized;
            var bitangent=Vector3.Cross(normal,tangent);tangent=tangent*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle);bitangent=Vector3.Cross(normal,tangent);
            var half=new Vector3(width*0.5f,height*0.5f,ProjectionDepth);var bounds=new Bounds(centre,Vector3.zero);
            for(int corner=0;corner<8;corner++)bounds.Encapsulate(centre+tangent*half.x*((corner&1)==0?-1:1)+bitangent*half.y*((corner&2)==0?-1:1)+normal*half.z*((corner&4)==0?-1:1));
            receiver.spatial.Query(TissueSpatialIndex.LocalBounds(bounds,collider.transform.worldToLocalMatrix),candidates);
            var toWorld=collider.transform.localToWorldMatrix;var normalToWorld=collider.transform.worldToLocalMatrix.transpose;
            var toLocal=collider.transform.worldToLocalMatrix;var normalToLocal=collider.transform.localToWorldMatrix.transpose;
            int before=receiver.localPoints.Count;float shade=Mathf.Lerp(0.78f,1.08f,Next());
            var opacity=settings?settings.bloodDecalOpacity:new Vector2(0.55f,1);
            float low=Mathf.Clamp01(opacity.x),high=Mathf.Clamp(opacity.y,low,1);
            var color=new Color(shade,shade,shade,Mathf.Lerp(low,high,Next()));
            foreach(int triangle in candidates)
            {
                var tri=receiver.geometry.triangles[triangle];
                var a=receiver.geometry.vertices[tri.a];var b=receiver.geometry.vertices[tri.b];var c=receiver.geometry.vertices[tri.c];
                var average=normalToWorld.MultiplyVector(a.normal+b.normal+c.normal).normalized;
                if(Vector3.Dot(average,normal)<0.25f)continue;
                polygonA[0]=Brush(toWorld.MultiplyPoint3x4(a.position),normalToWorld.MultiplyVector(a.normal).normalized,centre,tangent,bitangent,normal);
                polygonA[1]=Brush(toWorld.MultiplyPoint3x4(b.position),normalToWorld.MultiplyVector(b.normal).normalized,centre,tangent,bitangent,normal);
                polygonA[2]=Brush(toWorld.MultiplyPoint3x4(c.position),normalToWorld.MultiplyVector(c.normal).normalized,centre,tangent,bitangent,normal);
                var input=polygonA;var output=polygonB;int count=3;
                for(int face=0;face<6&&count>=3;face++)
                {
                    int axis=face/2;float sign=face%2==0?1:-1;int kept=0;
                    var previous=input[count-1];float dp=previous.brush[axis]*sign-half[axis];
                    for(int i=0;i<count;i++)
                    {
                        var current=input[i];float dc=current.brush[axis]*sign-half[axis];
                        if((dp<=0)!=(dc<=0))output[kept++]=Lerp(previous,current,dp/(dp-dc));
                        if(dc<=0)output[kept++]=current;
                        previous=current;dp=dc;
                    }
                    var swap=input;input=output;output=swap;count=kept;
                }
                if(count<3)continue;
                int start=receiver.localPoints.Count;
                for(int i=0;i<count;i++)
                {
                    var vertex=input[i];receiver.localPoints.Add(toLocal.MultiplyPoint3x4(vertex.point+vertex.normal*SurfaceOffset));
                    receiver.localNormals.Add(normalToLocal.MultiplyVector(vertex.normal).normalized);
                    receiver.uv.Add(new Vector2(vertex.brush.x/width+0.5f,vertex.brush.y/height+0.5f));receiver.colors.Add(color);
                }
                for(int i=1;i<count-1;i++)
                {
                    var cross=Vector3.Cross(receiver.localPoints[start+i]-receiver.localPoints[start],receiver.localPoints[start+i+1]-receiver.localPoints[start]);
                    bool forward=Vector3.Dot(cross,receiver.localNormals[start])>=0;
                    receiver.triangles.Add(start);receiver.triangles.Add(start+(forward?i:i+1));receiver.triangles.Add(start+(forward?i+1:i));
                }
            }
            return receiver.localPoints.Count>before;
        }
        static Vertex Brush(Vector3 point,Vector3 normal,Vector3 centre,Vector3 tangent,Vector3 bitangent,Vector3 outward)
        {var d=point-centre;return new Vertex{point=point,normal=normal,brush=new Vector3(Vector3.Dot(d,tangent),Vector3.Dot(d,bitangent),Vector3.Dot(d,outward))};}
        static Vertex Lerp(Vertex a,Vertex b,float t)=>new Vertex{point=Vector3.LerpUnclamped(a.point,b.point,t),normal=Vector3.LerpUnclamped(a.normal,b.normal,t).normalized,brush=Vector3.LerpUnclamped(a.brush,b.brush,t)};
        void Upload(Receiver receiver)
        {
            var matrix=root.transform.worldToLocalMatrix*receiver.collider.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
            receiver.points.Clear();receiver.normals.Clear();receiver.uploadedTriangles.Clear();
            for(int i=0;i<receiver.localPoints.Count;i++){receiver.points.Add(matrix.MultiplyPoint3x4(receiver.localPoints[i]));receiver.normals.Add(normalMatrix.MultiplyVector(receiver.localNormals[i]).normalized);}
            bool flip=matrix.determinant<0;
            for(int i=0;i<receiver.triangles.Count;i+=3){receiver.uploadedTriangles.Add(receiver.triangles[i]);receiver.uploadedTriangles.Add(receiver.triangles[i+(flip?2:1)]);receiver.uploadedTriangles.Add(receiver.triangles[i+(flip?1:2)]);}
            receiver.mesh.SetVertices(receiver.points);receiver.mesh.SetNormals(receiver.normals);receiver.mesh.SetUVs(0,receiver.uv);receiver.mesh.SetColors(receiver.colors);receiver.mesh.SetTriangles(receiver.uploadedTriangles,0);receiver.mesh.RecalculateBounds();
            receiver.lastMatrix=matrix;
        }
        public void Tick(bool force=false)
        {
            if(!visible||disposed)return;
            foreach(var receiver in receivers.Values)
            {
                bool active=receiver.collider&&receiver.collider.gameObject.activeInHierarchy&&receiver.anatomy&&receiver.anatomy.enabled&&receiver.localPoints.Count>0&&receiver.collider.sharedMesh==receiver.sourceMesh&&receiver.sourceMesh.vertexCount==receiver.geometry.vertices.Count;
                receiver.renderer.enabled=active;if(!active)continue;
                if(!receiver.fade&&receiver.anatomy.name=="Greater omentum")receiver.fade=receiver.anatomy.GetComponent<DclTissueFade>();
                if(receiver.fade){receiver.fadeProperties.SetFloat("_DclTissueVisibility",receiver.fade.Visibility);receiver.renderer.SetPropertyBlock(receiver.fadeProperties);}
                var matrix=root.transform.worldToLocalMatrix*receiver.collider.transform.localToWorldMatrix;
                if(force||matrix!=receiver.lastMatrix)Upload(receiver);
            }
        }
        public void Dispose(){if(disposed)return;disposed=true;if(root){if(Application.isPlaying)UnityEngine.Object.Destroy(root);else UnityEngine.Object.DestroyImmediate(root);}}
        float Next(){random^=random<<13;random^=random>>17;random^=random<<5;return (random&0x00ffffff)/16777216f;}
    }
}

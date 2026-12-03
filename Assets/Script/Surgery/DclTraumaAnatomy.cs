using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Calibrated local access poses, not unrestricted organ physics. Owns no source anatomy assets.</summary>
    public sealed class DclTraumaAnatomy
    {
        sealed class MovedOrgan {public Transform transform;public Pose home;public Vector3 homeScale,start,startScale,endScale,end;public Quaternion startRotation,endRotation;public Mesh mesh;}
        readonly AbdominalAccessController access;
        readonly DclScenarioProfile profile;
        readonly DclArt art;
        readonly Dictionary<string,MeshFilter> organs=new Dictionary<string,MeshFilter>();
        readonly List<MovedOrgan> moved=new List<MovedOrgan>();
        readonly List<MeshCollider> owned=new List<MeshCollider>();
        readonly List<Transform> anchors=new List<Transform>();
        readonly Transform assistant;
        readonly Transform leftHand,rightHand;
        readonly Quaternion leftHandAxes,rightHandAxes;
        readonly GameObject proxy;
        float exposure;
        int requested=-1;
        bool pringleExposure;
        bool suspended;
        bool showAssistant=true;
        public void SetAssistantVisible(bool visible){showAssistant=visible;RefreshAssistant();}
        void RefreshAssistant(){if(assistant)assistant.gameObject.SetActive(showAssistant&&!suspended&&requested>=0);}
        const int MotionBoundsSamples=8;
        const float MotionClearance=0.025f;
        public bool PringleExposed=>pringleExposure;
        public Transform LeftHand=>leftHand;
        public Transform RightHand=>rightHand;
        public bool AssistantVisible=>assistant&&assistant.gameObject.activeInHierarchy;
        public Vector3 LeftPalmNormal=>leftHand.TransformDirection(leftHandAxes*Vector3.up);
        public Vector3 RightPalmNormal=>rightHand.TransformDirection(rightHandAxes*Vector3.up);
        public DclTissueFade OmentumFade {get;private set;}
        public Transform Pedicle {get;private set;}
        public Transform LiverWound {get;private set;}
        public Transform[] Regions {get;private set;}
        public DclPackingTarget[] PackingTargets {get;private set;}
        public bool ReadyForPlacement=>(requested<0||exposure>=0.999f)&&(!OmentumFade||!OmentumFade.Running);
        public bool Moving=>requested>=0&&(exposure<0.999f||OmentumFade&&OmentumFade.Running);
        public int ActiveRegion=>requested;
        public bool UsesXrHands=>leftHand.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length>0&&rightHand.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length>0;
        public DclTraumaAnatomy(Transform patient,AbdominalAccessController geometry,DclArt materials,DclScenarioProfile settings)
        {
            access=geometry;art=materials;profile=settings;
            try
            {
            foreach(var f in patient.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh&&!organs.ContainsKey(f.name))organs.Add(f.name,f);
            foreach(string name in new[]{"Liver","Spleen","Stomach","Greater omentum","Lesser omentum","Duodenum"})
            {
                if(!organs.TryGetValue(name,out var f))throw new InvalidOperationException("DCL hemorrhage-control anatomy is missing "+name);
                if(name!="Greater omentum")moved.Add(new MovedOrgan{transform=f.transform,home=new Pose(f.transform.localPosition,f.transform.localRotation),homeScale=f.transform.localScale,mesh=f.sharedMesh});
                if(name=="Greater omentum"||name=="Lesser omentum")
                {var c=f.GetComponent<MeshCollider>();if(!c){c=f.gameObject.AddComponent<MeshCollider>();c.sharedMesh=f.sharedMesh;owned.Add(c);}access.ProtectedOrgans.Add(c);}
            }
            // This model stores the gallbladder as a separate mesh. It must follow
            // the liver lift instead of remaining behind in the applier's path.
            if(organs.TryGetValue("Gallbladder",out var gallbladder)&&!gallbladder.transform.IsChildOf(organs["Liver"].transform))
                moved.Add(new MovedOrgan{transform=gallbladder.transform,home=new Pose(gallbladder.transform.localPosition,gallbladder.transform.localRotation),homeScale=gallbladder.transform.localScale,mesh=gallbladder.sharedMesh});
            Transform landmark=null;foreach(var t in patient.GetComponentsInChildren<Transform>(true))if(t.name=="Porta hepatis.j"){landmark=t;break;}
            if(!landmark)throw new InvalidOperationException("DCL Pringle needs the Porta hepatis.j landmark; calibrate the case before using this patient.");
            var local=access.Frame.InverseTransformPoint(landmark.position)+settings.pedicleOffset;
            Pedicle=Anchor("Prepared hepatoduodenal pedicle",local,Quaternion.Euler(settings.pedicleRotation),null);
            proxy=new GameObject("Prepared pedicle teaching proxy");proxy.transform.SetParent(Pedicle,false);
            DclArt.Shape(proxy.transform,"Pedicle sheath",PrimitiveType.Capsule,Vector3.zero,new Vector3(settings.preparedPedicleRadius*2,0.037f,settings.preparedPedicleRadius*1.84f),art.fascia).transform.localRotation=Quaternion.Euler(90,0,0);
            DclArt.Shape(proxy.transform,"Portal inflow representation",PrimitiveType.Cylinder,new Vector3(-0.004f,0.002f,0),new Vector3(0.010f,0.025f,0.010f),art.Material("Portal inflow",new Color(0.15f,0.19f,0.36f))).transform.localRotation=Quaternion.Euler(90,0,0);
            DclArt.Shape(proxy.transform,"Arterial inflow representation",PrimitiveType.Cylinder,new Vector3(0.006f,0.005f,0),new Vector3(0.005f,0.025f,0.005f),art.wall).transform.localRotation=Quaternion.Euler(90,0,0);
            proxy.SetActive(false);
            Physics.SyncTransforms();
            Regions=new Transform[4];var targets=new List<DclPackingTarget>();
            for(int quadrant=0;quadrant<4;quadrant++)
            {
                bool upper=quadrant<2;float sign=quadrant%2==0?-1:1;
                float x=upper?(quadrant==0?-0.085f:0.165f):sign*0.085f;
                float z=upper?(quadrant==0?0.19f:0.17f):-access.HalfLength*0.55f;
                string organ=quadrant==0?"Liver":quadrant==1?"Spleen":null;
                Regions[quadrant]=SurfaceAnchor("Packing region "+quadrant,x,z,organ);
                for(int pad=0;pad<settings.padsPerQuadrant;pad++)
                {
                    float offset=(pad-(settings.padsPerQuadrant-1)*0.5f)*0.057f;
                    var anchor=SurfaceAnchor("Packing target "+quadrant+"/"+pad,x,z+offset,organ);
                    targets.Add(new DclPackingTarget{quadrant=quadrant,anchor=anchor});
                }
            }
            PackingTargets=targets.ToArray();LiverWound=SurfaceAnchor("Hepatic compression target",-0.025f,0.19f,"Liver");LiverWound.position+=access.Frame.TransformVector(settings.liverPackingOffset);
            assistant=new GameObject("XR assistant access hands").transform;assistant.SetParent(access.Frame,false);
            leftHand=Hand(settings.assistantLeftHandPrefab?settings.assistantLeftHandPrefab:Resources.Load<GameObject>("Dcl/Assistant Left"),"Left XR assistant",true,out leftHandAxes);
            rightHand=Hand(settings.assistantRightHandPrefab?settings.assistantRightHandPrefab:Resources.Load<GameObject>("Dcl/Assistant Right"),"Right XR assistant",false,out rightHandAxes);
            if(!UsesXrHands)throw new InvalidOperationException("Generate the DCL XR assistant prefabs with Tools/Surgery/Prepare Phase 3 and 4 Assets.");
            assistant.gameObject.SetActive(false);
            foreach(var c in owned)c.enabled=false;
            var fat=organs["Greater omentum"].gameObject;OmentumFade=fat.AddComponent<DclTissueFade>();OmentumFade.Configure(fat.GetComponent<MeshRenderer>(),art,profile.omentumFadeSeconds);
            }
            catch {Dispose();throw;}
        }
        Transform Hand(GameObject prefab,string name,bool left,out Quaternion axes)
        {
            var hand=DclAssistantHand.Create(prefab,assistant,name,left,art.glove);axes=hand.Axes;return hand.transform;
        }
        Transform Anchor(string name,Vector3 point,Quaternion rotation,Transform support)
        {
            var t=new GameObject(name).transform;t.SetParent(access.Frame,false);t.localPosition=point;t.localRotation=rotation;
            if(support)t.SetParent(support,true);anchors.Add(t);return t;
        }
        Transform SurfaceAnchor(string name,float x,float z,string requiredOrgan)
        {
            bool found=TryProjectSupport(access.ProtectedOrgans,access.Frame,new Vector2(x,z),requiredOrgan,out var best);
            if(!found&&requiredOrgan!=null)
            {
                var renderer=organs[requiredOrgan].GetComponent<Renderer>();var p=access.Frame.InverseTransformPoint(renderer.bounds.center);
                x=Mathf.Lerp(x,p.x,0.6f);z=Mathf.Lerp(z,p.z,0.4f);
                found=TryProjectSupport(access.ProtectedOrgans,access.Frame,new Vector2(x,z),requiredOrgan,out best);
            }
            if(!found)throw new InvalidOperationException("Packing calibration cannot project "+name+" onto a valid anatomical support within 8 cm.");
            var support=best.collider.transform;
            var normal=best.normal;if(Vector3.Dot(normal,access.Frame.up)<0)normal=-normal;
            var forward=Vector3.ProjectOnPlane(access.Frame.forward,normal).normalized;
            float lift=0.008f/Mathf.Max(0.2f,Vector3.Dot(normal,access.Frame.up));
            return Anchor(name,access.Frame.InverseTransformPoint(best.point+access.Frame.up*lift),Quaternion.Inverse(access.Frame.rotation)*Quaternion.LookRotation(forward,normal),support);
        }
        public static bool TryProjectSupport(IReadOnlyList<MeshCollider> candidates,Transform frame,Vector2 desired,string requiredOrgan,out RaycastHit hit)
        {
            // Fixed coordinates can fall between bowel loops. Search nearby actual mesh
            // surfaces without crossing the midline or moving to another quadrant.
            for(int ring=0;ring<=8;ring++)
            {
                int samples=ring==0?1:24;
                for(int sample=0;sample<samples;sample++)
                {
                    float angle=sample*Mathf.PI*2/samples;
                    var point=desired+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(ring*0.01f);
                    if(point.x*desired.x<0||point.y*desired.y<0)continue;
                    float nearest=float.PositiveInfinity;hit=default;
                    foreach(var c in candidates)
                    {
                        if(!c||!c.enabled||!c.gameObject.activeInHierarchy)continue;
                        if(requiredOrgan!=null?c.name!=requiredOrgan:c.name=="Greater omentum"||c.name=="Lesser omentum")continue;
                        // Start above the mesh, including scaled/translated patient models.
                        float radius=c.bounds.extents.magnitude;
                        float top=Mathf.Max(0.15f,frame.InverseTransformPoint(c.bounds.center).y+radius+0.02f);
                        var ray=new Ray(frame.TransformPoint(new Vector3(point.x,top,point.y)),-frame.up);
                        if(c.Raycast(ray,out var candidate,Mathf.Max(0.65f,top+radius+0.3f))&&candidate.distance<nearest)
                        {nearest=candidate.distance;hit=candidate;}
                    }
                    if(hit.collider)return true;
                }
            }
            hit=default;return false;
        }
        public void Request(int region,bool pringle=false)
        {
            if(requested==region&&pringleExposure==pringle)return;
            requested=region;pringleExposure=pringle;exposure=0;
            foreach(var c in owned)if(c)c.enabled=region>=0;
            RefreshAssistant();proxy.SetActive(pringle);
            foreach(var organ in moved)
            {
                organ.start=organ.transform.localPosition;organ.startRotation=organ.transform.localRotation;organ.startScale=organ.transform.localScale;organ.endScale=organ.homeScale;
                var target=region<0?organ.home:AccessPose(organ,pringle);organ.end=target.position;organ.endRotation=target.rotation;
            }
            OmentumFade?.Apply();
        }
        Pose AccessPose(MovedOrgan organ,bool pringle)
        {
            var offset=Vector3.zero;
            if(organ.transform.name=="Stomach")offset=pringle?new Vector3(0.08f,0.015f,-0.035f):new Vector3(-0.055f,0.015f,0);
            if(pringle&&organ.transform.name=="Lesser omentum")offset=new Vector3(0.04f,0.025f,0.025f);
            if(pringle&&organ.transform.name=="Duodenum")offset=new Vector3(0.02f,-0.01f,-0.035f);
            var parent=organ.transform.parent;
            var pose=new Pose(organ.home.position+parent.InverseTransformVector(access.Frame.TransformVector(offset)),organ.home.rotation);
            if(pringle&&(organ.transform.name=="Liver"||organ.transform.name=="Gallbladder"))
            {
                var tilt=Quaternion.AngleAxis(profile.assistantLiverTilt,access.Frame.right);
                pose.position=parent.InverseTransformPoint(Pedicle.position+tilt*(parent.TransformPoint(organ.home.position)-Pedicle.position)+access.Frame.TransformVector(profile.assistantLiverOffset));
                pose.rotation=Quaternion.Inverse(parent.rotation)*tilt*parent.rotation*organ.home.rotation;
            }
            return pose;
        }
        public Bounds PringleMotionBounds
        {
            get
            {
                var bounds=new Bounds();bool first=true;
                foreach(var organ in moved)
                {
                    if(!organ.transform||!organ.mesh)continue;
                    var rest=AccessPose(organ,false);var lifted=AccessPose(organ,true);
                    if(rest.position==lifted.position&&rest.rotation==lifted.rotation)continue;
                    for(int sample=0;sample<=MotionBoundsSamples;sample++)
                    {
                        float t=sample/(float)MotionBoundsSamples;
                        var matrix=organ.transform.parent.localToWorldMatrix*Matrix4x4.TRS(Vector3.Lerp(rest.position,lifted.position,t),Quaternion.Slerp(rest.rotation,lifted.rotation,t),organ.homeScale);
                        for(int corner=0;corner<8;corner++)
                        {
                            var local=organ.mesh.bounds.center+Vector3.Scale(organ.mesh.bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                            var point=matrix.MultiplyPoint3x4(local);
                            if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
                        }
                    }
                }
                bounds.Expand(MotionClearance*2);return bounds;
            }
        }
        public void BeginPacking(){Request(0);OmentumFade.Begin();}
        public void Tick(float dt)
        {
            if(requested<0||suspended)return;
            RefreshAssistant();
            if(dt<=0)return;
            OmentumFade?.Tick(dt);
            exposure=Mathf.MoveTowards(exposure,1,dt/Mathf.Max(0.1f,profile.assistantOpeningSeconds));ApplyPose();
        }
        void ApplyPose()
        {
            float t=Mathf.SmoothStep(0,1,exposure);
            foreach(var organ in moved)
            {
                if(!organ.transform)continue;
                organ.transform.localPosition=Vector3.Lerp(organ.start,organ.end,t);organ.transform.localRotation=Quaternion.Slerp(organ.startRotation,organ.endRotation,t);organ.transform.localScale=Vector3.Lerp(organ.startScale,organ.endScale,t);
            }
            // During Pringle the hands support the lifted liver surface, above the deeper pedicle.
            var target=pringleExposure?LiverWound:Regions[requested];var point=access.Frame.InverseTransformPoint(target.position);
            PlaceHand(leftHand,leftHandAxes,point,-1);PlaceHand(rightHand,rightHandAxes,point,1);
            Physics.SyncTransforms();
        }
        void PlaceHand(Transform hand,Quaternion modelAxes,Vector3 target,float side)
        {
            var wrist=target+new Vector3(side*.13f,.085f,.025f);
            wrist.y=Mathf.Max(wrist.y,access.Height(wrist.x,wrist.z)+.045f);
            var contact=target+new Vector3(side*.025f,.005f,0);
            hand.localPosition=wrist;hand.localRotation=Quaternion.LookRotation(contact-wrist,Vector3.down)*Quaternion.Inverse(modelAxes);
        }
        public void Suspend()
        {suspended=true;OmentumFade?.Suspend();if(assistant)assistant.gameObject.SetActive(false);if(proxy)proxy.SetActive(false);foreach(var c in owned)if(c)c.enabled=false;foreach(var organ in moved)if(organ.transform){organ.transform.localPosition=organ.home.position;organ.transform.localRotation=organ.home.rotation;organ.transform.localScale=organ.homeScale;}}
        public void Resume(){suspended=false;OmentumFade?.Resume();if(requested<0)return;foreach(var c in owned)if(c)c.enabled=true;OmentumFade?.Apply();RefreshAssistant();proxy.SetActive(pringleExposure);ApplyPose();}
        public void Reset()
        {
            requested=-1;exposure=0;pringleExposure=suspended=false;if(assistant)assistant.gameObject.SetActive(false);if(proxy)proxy.SetActive(false);
            OmentumFade?.ResetFade();
            foreach(var organ in moved)if(organ.transform){organ.transform.localPosition=organ.home.position;organ.transform.localRotation=organ.home.rotation;organ.transform.localScale=organ.homeScale;}
            if(PackingTargets!=null)foreach(var target in PackingTargets)target.occupant=-1;
            foreach(var c in owned)if(c)c.enabled=false;
        }
        public void Dispose(){Reset();OmentumFade?.Dispose();foreach(var c in owned)if(c){access.ProtectedOrgans.Remove(c);UnityEngine.Object.Destroy(c);}foreach(var t in anchors)if(t)UnityEngine.Object.Destroy(t.gameObject);}
    }
}

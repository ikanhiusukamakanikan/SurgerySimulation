using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    [DisallowMultipleComponent]
    public sealed class DclPhase34Equipment : MonoBehaviour,IDisposable
    {
        public Transform bandageSpawnpoint,clampApplier,clamp,clampTop,clampBottom;
        [Range(1,40)] public int maximumBandages=20;
        [Min(.004f)] public float bandageColliderThickness=.012f;
        [Range(0,.03f)] public float bandageContactAllowance=.012f;
        [Min(.1f)] public float bandageStainingSeconds=14;
        [Range(0,1)] public float otherQuadrantBloodiness=.32f,liverBloodiness=.95f;
        [Min(.05f)] public float clampAnimationSeconds=.3f;
        [Range(0,1)] public float clampContactAlongJaw=.72f;
        public DclGrabItem Applier {get;private set;}
        public DclGrabItem Clamp {get;private set;}
        public Vector3 CouplingPosition {get;private set;}
        public Vector3 ClampMountOffset {get;private set;}
        public Quaternion MountRotation {get;private set;}
        readonly List<Binding> bindings=new List<Binding>();
        readonly List<GameObject> collisionObjects=new List<GameObject>();
        Vector3 topOpenPosition;Quaternion topOpenRotation;
        bool initialized,disposed;
        sealed class Binding
        {public Transform visual,parent;public Vector3 position,scale;public Quaternion rotation;public GameObject body;public string name;public bool active;}
        Transform Root(string name)
        {foreach(var root in gameObject.scene.GetRootGameObjects())if(root.name.Replace(" ","").Equals(name,StringComparison.OrdinalIgnoreCase))return root.transform;return null;}
        public void Resolve()
        {
            if(!bandageSpawnpoint)bandageSpawnpoint=Root("BandageSpawnpoint");
            if(!clampApplier)clampApplier=Root("ClampApplier");if(!clamp)clamp=Root("Clamp");
            if(clamp)foreach(var t in clamp.GetComponentsInChildren<Transform>(true)){if(t.name=="ClampTop")clampTop=t;if(t.name=="ClampBottom")clampBottom=t;}
        }
        public void InitializeTools(DclArt art)
        {
            if(initialized)return;Resolve();
            if(!clampApplier||!clamp||!clampTop||!clampBottom)throw new InvalidOperationException("Phase 4 requires the placed ClampApplier and Clamp/ClampTop/ClampBottom.");
            disposed=false;topOpenPosition=clampTop.localPosition;topOpenRotation=clampTop.localRotation;
            var compatibility=GetComponent<DclSceneEquipment>();compatibility?.PrepareMaterials(clampApplier,art);compatibility?.PrepareMaterials(clamp,art);
            var applierMesh=clampApplier.GetComponentInChildren<MeshFilter>();var applierBounds=applierMesh.sharedMesh.bounds;
            int longAxis=0;if(applierBounds.size.y>applierBounds.size[longAxis])longAxis=1;if(applierBounds.size.z>applierBounds.size[longAxis])longAxis=2;
            Vector3 End(float sign,out float width)
            {
                float edge=sign>0?applierBounds.max[longAxis]:applierBounds.min[longAxis],band=applierBounds.size[longAxis]*.025f;
                var average=Vector3.zero;int count=0;var region=new Bounds();
                foreach(var vertex in applierMesh.sharedMesh.vertices)if((vertex[longAxis]-edge)*sign>=-band){if(count==0)region=new Bounds(vertex,Vector3.zero);else region.Encapsulate(vertex);average+=vertex;count++;}
                width=region.size[(longAxis+1)%3]+region.size[(longAxis+2)%3];return applierMesh.transform.TransformPoint(count>0?average/count:applierBounds.center);
            }
            var positive=End(1,out float positiveWidth);var negative=End(-1,out float negativeWidth);float direction=positiveWidth<=negativeWidth?1:-1;
            var localAxis=Vector3.zero;localAxis[longAxis]=direction;var forward=applierMesh.transform.TransformDirection(localAxis);var up=applierMesh.transform.up;
            if(Mathf.Abs(Vector3.Dot(forward,up))>.95f)up=applierMesh.transform.forward;
            Applier=Wrap(clampApplier,Quaternion.LookRotation(forward,up),art,.13f);
            // The supplied clamp opens in its local X/Z plane. Map that plane onto the prepared bundle's X/Y plane.
            var jawMesh=clampBottom.GetComponent<MeshFilter>();var jawContact=jawMesh.sharedMesh.bounds.center;jawContact.x=Mathf.Lerp(jawMesh.sharedMesh.bounds.min.x,jawMesh.sharedMesh.bounds.max.x,clampContactAlongJaw);
            Clamp=Wrap(clamp,clamp.rotation*Quaternion.LookRotation(Vector3.down,Vector3.forward),art,.03f,jawMesh.transform.TransformPoint(jawContact));
            CouplingPosition=Applier.transform.InverseTransformPoint(direction>0?positive:negative);
            MountRotation=Quaternion.Inverse(Applier.transform.rotation)*Clamp.transform.rotation;
            var bottomBounds=DclEquipmentColliders.LocalBounds(clampBottom.GetComponent<MeshFilter>(),Clamp.transform);
            ClampMountOffset=bottomBounds.center-Vector3.right*bottomBounds.extents.x*.8f;
            initialized=true;
        }
        DclGrabItem Wrap(Transform visual,Quaternion rotation,DclArt art,float mass,Vector3? pivot=null)
        {
            var renderers=visual.GetComponentsInChildren<Renderer>(true);var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var binding=new Binding{visual=visual,parent=visual.parent,position=visual.localPosition,rotation=visual.localRotation,scale=visual.localScale,name=visual.name,active=visual.gameObject.activeSelf};
            var body=new GameObject(visual.name);body.SetActive(false);body.transform.SetPositionAndRotation(pivot??bounds.center,rotation);body.transform.SetParent(visual.parent,true);binding.body=body;bindings.Add(binding);
            visual.SetParent(body.transform,true);visual.name+=" visual";visual.gameObject.SetActive(true);body.AddComponent<Rigidbody>();
            foreach(var filter in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                var go=new GameObject(filter.name+" collision");go.transform.SetPositionAndRotation(filter.GetComponent<Renderer>().bounds.center,filter.transform.rotation);go.transform.SetParent(filter.transform,true);collisionObjects.Add(go);
                DclEquipmentColliders.Mesh(filter,go,art,true);
            }
            var item=body.AddComponent<DclGrabItem>();item.grabbable=DclArt.MakeGrabbable(body,mass);body.SetActive(true);item.SetHome();return item;
        }
        public void SetClosure(float amount)
        {if(!clampTop)return;amount=Mathf.SmoothStep(0,1,Mathf.Clamp01(amount));clampTop.localPosition=Vector3.Lerp(topOpenPosition,Vector3.zero,amount);clampTop.localRotation=Quaternion.Slerp(topOpenRotation,Quaternion.identity,amount);}
        public Bounds JawBounds(Transform jaw)=>DclEquipmentColliders.LocalBounds(jaw.GetComponent<MeshFilter>(),Clamp.transform);
        public GameObject CloneClamp(Transform parent,string name,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            foreach(var source in new[]{clampTop,clampBottom})
            {
                var child=new GameObject(source.name,typeof(MeshFilter),typeof(MeshRenderer));child.transform.SetParent(go.transform,false);
                var matrix=Clamp.transform.worldToLocalMatrix*source.localToWorldMatrix;
                child.transform.localPosition=matrix.MultiplyPoint3x4(Vector3.zero);child.transform.localRotation=Quaternion.Inverse(Clamp.transform.rotation)*source.rotation;child.transform.localScale=source.lossyScale;
                child.GetComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;child.GetComponent<MeshRenderer>().sharedMaterial=material;
            }
            return go;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;if(!initialized&&bindings.Count==0)return;
            SetClosure(0);foreach(var go in collisionObjects)if(go)Destroy(go);collisionObjects.Clear();
            foreach(var b in bindings)if(b.visual){b.visual.SetParent(b.parent,false);b.visual.SetLocalPositionAndRotation(b.position,b.rotation);b.visual.localScale=b.scale;b.visual.name=b.name;b.visual.gameObject.SetActive(b.active);if(b.body)Destroy(b.body);}
            bindings.Clear();initialized=false;
        }
        void OnDestroy(){Dispose();}
    }
}

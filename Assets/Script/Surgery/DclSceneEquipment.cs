using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Binds placed equipment while preserving its meshes and authored arrangement.</summary>
    [DisallowMultipleComponent]
    public sealed class DclSceneEquipment : MonoBehaviour,IDisposable
    {
        [Header("Scene models; unassigned references are resolved by name")]
        public Transform surgicalTools,suctionMachine,suction,container,connector,bloodFill,bowl;
        [Header("Hose anchors")]
        public Transform suctionEnd,containerStart,containerEnd,connectorEnd;
        [Header("Visual hose lines; no physics or reach constraint")]
        [Range(.002f,.012f)] public float hoseRadius=.004f;
        [Range(12,64)] public int hoseSegments=32;
        [Min(.05f)] public float hoseSlack=.25f;
        public DclGrabItem Suction {get;private set;}
        public DclGrabItem Bowl {get;private set;}
        public readonly List<DclGrabItem> Instruments=new List<DclGrabItem>();
        public readonly List<DclHoseLine> Hoses=new List<DclHoseLine>();
        public Bounds BowlBounds {get;private set;}
        public int BowlUpAxis {get;private set;}
        public float BowlUpSign {get;private set;}
        readonly List<Binding> bindings=new List<Binding>();
        readonly List<GameObject> owned=new List<GameObject>();
        readonly List<(Rigidbody body,bool kinematic,bool gravity)> fixedBodies=new List<(Rigidbody,bool,bool)>();
        readonly List<(Renderer renderer,Material[] originals)> materials=new List<(Renderer,Material[])>();
        readonly Dictionary<Material,Material> materialCopies=new Dictionary<Material,Material>();
        Transform fillTransform;
        Vector3 fillPosition,fillScale;
        int fillAxis;float fillBase;
        Renderer fillRenderer;Material[] fillMaterials;
        bool initialized,disposed,fillActive;
        bool hidden;
        readonly List<bool> visibleBefore=new List<bool>();
        sealed class Binding
        {
            public Transform visual,parent;public GameObject body;public string name;public Vector3 position,scale;public Quaternion rotation;public bool active;
        }
        static Transform Find(Transform root,string name)
        {
            if(!root)return null;string key=name.Replace(" ","");
            foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name.Replace(" ","").Equals(key,StringComparison.OrdinalIgnoreCase))return t;return null;
        }
        Transform FindRoot(string name)
        {foreach(var root in gameObject.scene.GetRootGameObjects()){var found=Find(root.transform,name);if(found)return found;}return null;}
        public void Initialize(Transform frame,DclArt art,DclScenarioProfile profile)
        {
            if(initialized&&!disposed)return;disposed=false;hidden=false;Instruments.Clear();bindings.Clear();owned.Clear();fixedBodies.Clear();Hoses.Clear();visibleBefore.Clear();materials.Clear();materialCopies.Clear();
            if(!surgicalTools)surgicalTools=FindRoot("SurgicalTools");if(!suctionMachine)suctionMachine=FindRoot("SuctionMachine");
            if(!suction)suction=Find(suctionMachine,"Suction");if(!container)container=Find(suctionMachine,"Container");if(!connector)connector=Find(suctionMachine,"Connector");
            if(!bloodFill)bloodFill=Find(suctionMachine,"BloodFill");if(!bowl)bowl=Find(surgicalTools,"Bowl");
            if(!suctionEnd)suctionEnd=Find(suction,"SuctionEnd");if(!containerStart)containerStart=Find(container,"ContainerStart");if(!containerEnd)containerEnd=Find(container,"ContainerEnd");
            if(!connectorEnd)connectorEnd=Find(connector,"ConnectorEnd");if(!connectorEnd)connectorEnd=Find(connector,"ConnecterEnd");
            if(!surgicalTools||!suction||!container||!connector||!bloodFill||!bowl||!suctionEnd||!containerStart||!containerEnd||!connectorEnd)
                throw new InvalidOperationException("Scene equipment requires SurgicalTools/Bowl, SuctionMachine parts and all four hose anchors.");
            PrepareMaterials(surgicalTools,art);PrepareMaterials(suctionMachine,art);
            var candidates=new List<Transform>();foreach(Transform child in surgicalTools)if(child.GetComponent<MeshFilter>())candidates.Add(child);
            foreach(var visual in candidates)
            {
                if(visual.GetComponent<ScalpelCutter>())continue;
                var item=Wrap(visual,art,visual==bowl);
                Instruments.Add(item);if(visual==bowl)Bowl=item;
            }
            Suction=Wrap(suction,art,false);
            var mesh=suction.GetComponent<MeshFilter>().sharedMesh;var bounds=mesh.bounds;
            int axis=bounds.size.x>bounds.size.y?0:1;if(bounds.size.z>bounds.size[axis])axis=2;
            var attachment=suction.InverseTransformPoint(suctionEnd.position);float sign=attachment[axis]>bounds.center[axis]?-1:1;
            var port=bounds.center;float edge=sign>0?bounds.max[axis]:bounds.min[axis];var sum=Vector3.zero;int samples=0;
            float band=Mathf.Min(bounds.size[axis]*.01f,.002f/Mathf.Max(.0001f,Mathf.Abs(suction.lossyScale[axis])));
            foreach(var vertex in mesh.vertices)if((vertex[axis]-edge)*sign>=-band){sum+=vertex;samples++;}
            if(samples>0)port=sum/samples;port[axis]=edge;
            var direction=suction.TransformDirection(Vector3.right);var localDirection=Vector3.zero;localDirection[axis]=sign;direction=suction.TransformDirection(localDirection).normalized;
            var tip=new GameObject("Suction ports").transform;tip.SetParent(Suction.transform,true);tip.position=suction.TransformPoint(port)-direction*.012f;tip.rotation=Quaternion.LookRotation(direction,Mathf.Abs(Vector3.Dot(direction,Vector3.up))<.95f?Vector3.up:Vector3.forward);Suction.tip=tip;
            StaticCollider(container,art);StaticCollider(connector,art);
            fillTransform=bloodFill;fillPosition=fillTransform.localPosition;fillScale=fillTransform.localScale;fillAxis=DclEquipmentColliders.UpAxis(fillTransform,out float fillSign);
            var fillBounds=bloodFill.GetComponent<MeshFilter>().sharedMesh.bounds;fillBase=fillSign>0?fillBounds.min[fillAxis]:fillBounds.max[fillAxis];
            fillRenderer=bloodFill.GetComponent<Renderer>();fillMaterials=fillRenderer.sharedMaterials;fillRenderer.sharedMaterial=art.blood;fillActive=bloodFill.gameObject.activeSelf;
            var hoseMaterial=profile.suctionHoseMaterial?profile.suctionHoseMaterial:art.fascia;
            Hose(frame,"Suction to container hose",suctionEnd,containerStart,hoseMaterial);Hose(frame,"Container to connector hose",containerEnd,connectorEnd,hoseMaterial);
            initialized=true;SetFill(0);
        }
        DclGrabItem Wrap(Transform visual,DclArt art,bool isBowl)
        {
            var filter=visual.GetComponent<MeshFilter>();var renderer=visual.GetComponent<Renderer>();
            if(!filter||!filter.sharedMesh||!renderer)throw new InvalidOperationException("Equipment needs a mesh and renderer: "+visual.name);
            var binding=new Binding{visual=visual,parent=visual.parent,name=visual.name,position=visual.localPosition,rotation=visual.localRotation,scale=visual.localScale,active=visual.gameObject.activeSelf};
            var go=new GameObject(visual.name);go.SetActive(false);go.transform.SetPositionAndRotation(renderer.bounds.center,visual.rotation);go.transform.SetParent(visual.parent,true);binding.body=go;bindings.Add(binding);
            visual.SetParent(go.transform,true);visual.name=binding.name+" visual";visual.gameObject.SetActive(true);
            var body=go.AddComponent<Rigidbody>();body.mass=isBowl ? 0.25f : 0.075f;
            if(isBowl)
            {
                BowlBounds=DclEquipmentColliders.LocalBounds(filter,go.transform);BowlUpAxis=DclEquipmentColliders.UpAxis(go.transform,out float sign);BowlUpSign=sign;DclEquipmentColliders.Bowl(go,BowlBounds,BowlUpAxis,sign,art);
            }
            else DclEquipmentColliders.Mesh(filter,go,art,true);
            var item=go.AddComponent<DclGrabItem>();item.grabbable=DclArt.MakeGrabbable(go,body.mass);go.SetActive(true);item.SetHome();return item;
        }
        void StaticCollider(Transform visual,DclArt art)
        {
            var body=visual.GetComponent<Rigidbody>();if(body){fixedBodies.Add((body,body.isKinematic,body.useGravity));body.isKinematic=true;body.useGravity=false;}
            var go=new GameObject(visual.name+" collision");go.transform.SetPositionAndRotation(visual.GetComponent<Renderer>().bounds.center,visual.rotation);go.transform.SetParent(visual,true);owned.Add(go);
            DclEquipmentColliders.Mesh(visual.GetComponent<MeshFilter>(),go,art,false);
        }
        internal void PrepareMaterials(Transform root,DclArt art)
        {
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var originals=renderer.sharedMaterials;var replacements=(Material[])originals.Clone();bool changed=false;
                for(int i=0;i<originals.Length;i++)
                {
                    var source=originals[i];if(!source||!source.shader)continue;string shader=source.shader.name;
                    if(shader!="Standard"&&!shader.StartsWith("Legacy Shaders/",StringComparison.Ordinal)&&shader!="Autodesk Interactive")continue;
                    if(!materialCopies.TryGetValue(source,out var material))
                    {
                        material=art.Own(new Material(Resources.Load<Material>("Dcl/Surface")){name=source.name+" (URP equipment)"});
                        var color=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.HasProperty("_Color")?source.GetColor("_Color"):Color.white;
                        material.SetColor("_BaseColor",color);
                        string map=source.HasProperty("_BaseMap")?"_BaseMap":"_MainTex";
                        if(source.HasProperty(map)){material.SetTexture("_BaseMap",source.GetTexture(map));material.SetTextureScale("_BaseMap",source.GetTextureScale(map));material.SetTextureOffset("_BaseMap",source.GetTextureOffset(map));}
                        if(source.HasProperty("_Metallic"))material.SetFloat("_Metallic",source.GetFloat("_Metallic"));
                        if(source.HasProperty("_Glossiness"))material.SetFloat("_Smoothness",source.GetFloat("_Glossiness"));
                        bool transparent=color.a<.99f||source.renderQueue>=3000||source.HasProperty("_Mode")&&source.GetFloat("_Mode")>=2;
                        if(transparent)
                        {
                            material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.SetOverrideTag("RenderType","Transparent");material.renderQueue=3000;material.SetShaderPassEnabled("ShadowCaster",false);
                        }
                        materialCopies.Add(source,material);
                    }
                    replacements[i]=material;changed=true;
                }
                if(changed){materials.Add((renderer,originals));renderer.sharedMaterials=replacements;}
            }
        }
        void Hose(Transform parent,string name,Transform a,Transform b,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,true);var hose=go.AddComponent<DclHoseLine>();hose.Initialize(a,b,material,hoseRadius,hoseSegments,hoseSlack);Hoses.Add(hose);
        }
        public bool InBowl(Vector3 world)
        {
            if(!Bowl)return false;var local=Bowl.transform.InverseTransformPoint(world)-BowlBounds.center;int x=(BowlUpAxis+1)%3,z=(BowlUpAxis+2)%3;
            float height=local[BowlUpAxis]*BowlUpSign;
            float ellipse=Mathf.Pow(local[x]/(BowlBounds.extents[x]*.87f),2)+Mathf.Pow(local[z]/(BowlBounds.extents[z]*.87f),2);
            var up=Vector3.zero;up[BowlUpAxis]=BowlUpSign;
            return Vector3.Dot(Bowl.transform.TransformDirection(up),Vector3.up)>.3f&&ellipse<1&&height> -BowlBounds.extents[BowlUpAxis]+.002f&&height<BowlBounds.extents[BowlUpAxis]+.025f;
        }
        public void SetFill(float fraction)
        {
            if(!fillTransform)return;fraction=Mathf.Clamp01(fraction);var scale=fillScale;scale[fillAxis]*=Mathf.Max(.001f,fraction);fillTransform.localScale=scale;
            var offset=Vector3.zero;offset[fillAxis]=fillBase*(1-Mathf.Max(.001f,fraction));fillTransform.localPosition=fillPosition+fillTransform.localRotation*Vector3.Scale(fillScale,offset);fillTransform.gameObject.SetActive(fraction>0);
        }
        public void ResetHoses(){foreach(var hose in Hoses)if(hose)hose.Refresh();}
        public void SetVisible(bool value)
        {
            if(value==!hidden)return;
            if(!value){visibleBefore.Clear();foreach(var b in bindings){visibleBefore.Add(b.body&&b.body.activeSelf);if(b.body)b.body.SetActive(false);}}
            else for(int i=0;i<bindings.Count;i++)if(bindings[i].body)bindings[i].body.SetActive(visibleBefore[i]);
            hidden=!value;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            foreach(var hose in Hoses)if(hose)hose.Release();
            if(fillTransform){fillTransform.localPosition=fillPosition;fillTransform.localScale=fillScale;fillTransform.gameObject.SetActive(fillActive);if(fillRenderer&&fillMaterials!=null)fillRenderer.sharedMaterials=fillMaterials;}
            foreach(var entry in materials)if(entry.renderer)entry.renderer.sharedMaterials=entry.originals;
            foreach(var b in bindings)if(b.visual)
            {b.visual.SetParent(b.parent,false);b.visual.localPosition=b.position;b.visual.localRotation=b.rotation;b.visual.localScale=b.scale;b.visual.name=b.name;b.visual.gameObject.SetActive(b.active);if(b.body)Destroy(b.body);}
            foreach(var go in owned)if(go)Destroy(go);
            foreach(var b in fixedBodies)if(b.body){b.body.isKinematic=b.kinematic;b.body.useGravity=b.gravity;}
        }
        void OnDestroy(){Dispose();}
    }
}

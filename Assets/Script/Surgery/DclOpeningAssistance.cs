using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>Two visual-only Langenbeck copies with posed Oculus hands; the original instrument stays on its table.</summary>
    public sealed class DclOpeningAssistance
    {
        public readonly Transform[] Roots=new Transform[2],BladeTips=new Transform[2],Grips=new Transform[2];
        public readonly DclAssistantHand[] Hands=new DclAssistantHand[2];
        public Mesh SourceMesh {get;}
        public DclOpeningAssistance(Transform parent,DclScenarioProfile profile,DclArt art)
        {
            MeshFilter source=null;
            foreach(var root in parent.gameObject.scene.GetRootGameObjects())foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if(filter.name=="RetractorLangenbeck"||filter.name=="RetractorLangenbeck visual"){source=filter;break;}
            if(!source)
            {var fallback=profile.retractorVisualPrefab?profile.retractorVisualPrefab:Resources.Load<GameObject>("Dcl/Assistant Langenbeck");if(fallback)source=fallback.GetComponentInChildren<MeshFilter>(true);}
            if(!source||!source.sharedMesh||!source.sharedMesh.isReadable)throw new InvalidOperationException("Opening assistance requires readable RetractorLangenbeck geometry.");
            SourceMesh=source.sharedMesh;var bounds=SourceMesh.bounds;var vertices=SourceMesh.vertices;var scale=source.transform.lossyScale;
            for(int axis=0;axis<3;axis++)scale[axis]=Mathf.Abs(scale[axis]);
            int along=0;for(int axis=1;axis<3;axis++)if(bounds.size[axis]*scale[axis]>bounds.size[along]*scale[along])along=axis;
            int depth=(along+1)%3,other=(along+2)%3;if(bounds.size[other]*scale[other]>bounds.size[depth]*scale[depth])depth=other;
            Bounds End(bool high)
            {var box=new Bounds();int count=0;foreach(var vertex in vertices)if(high?vertex[along]>bounds.max[along]-bounds.size[along]*.125f:vertex[along]<bounds.min[along]+bounds.size[along]*.125f){if(count++==0)box=new Bounds(vertex,Vector3.zero);else box.Encapsulate(vertex);}return box;}
            var low=End(false);var high=End(true);bool bladeAtHigh=high.size[depth]>low.size[depth];var bladeEnd=bladeAtHigh?high:low;var handleEnd=bladeAtHigh?low:high;
            float depthSign=bladeEnd.max[depth]-handleEnd.center[depth]>handleEnd.center[depth]-bladeEnd.min[depth]?1:-1;
            float extreme=depthSign>0?bladeEnd.max[depth]:bladeEnd.min[depth];var blade=Vector3.zero;int samples=0;
            foreach(var vertex in vertices)if((bladeAtHigh?vertex[along]>bounds.max[along]-bounds.size[along]*.125f:vertex[along]<bounds.min[along]+bounds.size[along]*.125f)&&(vertex[depth]-extreme)*depthSign>=-bounds.size[depth]*.06f){blade+=vertex;samples++;}
            blade=samples>0?blade/samples:bladeEnd.center;
            float gripAlong=Mathf.Lerp(bladeAtHigh?bounds.max[along]:bounds.min[along],bladeAtHigh?bounds.min[along]:bounds.max[along],.77f);var grip=Vector3.zero;samples=0;
            foreach(var vertex in vertices)if(Mathf.Abs(vertex[along]-gripAlong)<bounds.size[along]*.07f){grip+=vertex;samples++;}grip=samples>0?grip/samples:handleEnd.center;
            var longDirection=Vector3.zero;longDirection[along]=bladeAtHigh?-1:1;var bend=Vector3.zero;bend[depth]=depthSign;
            var modelAxes=Quaternion.LookRotation(longDirection,bend);
            var materials=source.GetComponent<Renderer>().sharedMaterials;
            for(int side=0;side<2;side++)
            {
                float sign=side==0?-1:1;var root=new GameObject(side==0?"Assistant left retractor":"Assistant right retractor").transform;root.SetParent(parent,false);Roots[side]=root;
                var rotation=Quaternion.LookRotation(Vector3.right*sign,Vector3.down)*Quaternion.Inverse(modelAxes);
                var visual=new GameObject("RetractorLangenbeck assistant copy",typeof(MeshFilter),typeof(MeshRenderer));visual.transform.SetParent(root,false);visual.transform.SetLocalPositionAndRotation(-(rotation*Vector3.Scale(scale,blade)),rotation);visual.transform.localScale=scale;visual.GetComponent<MeshFilter>().sharedMesh=SourceMesh;visual.GetComponent<MeshRenderer>().sharedMaterials=materials;
                var tip=new GameObject("Retractor blade contact").transform;tip.SetParent(root,false);BladeTips[side]=tip;
                var handle=new GameObject("Retractor grip").transform;handle.SetParent(root,false);handle.localPosition=rotation*Vector3.Scale(scale,grip-blade);Grips[side]=handle;
                var prefab=side==0?(profile.assistantLeftHandPrefab?profile.assistantLeftHandPrefab:Resources.Load<GameObject>("Dcl/Assistant Left")):(profile.assistantRightHandPrefab?profile.assistantRightHandPrefab:Resources.Load<GameObject>("Dcl/Assistant Right"));
                Hands[side]=DclAssistantHand.Create(prefab,root,side==0?"Opening Oculus left hand":"Opening Oculus right hand",side==0,art.glove,true);
                Hands[side].PlacePalm(handle.localPosition+Vector3.up*.018f,-Vector3.right*sign,Vector3.down);
            }
        }
    }
}

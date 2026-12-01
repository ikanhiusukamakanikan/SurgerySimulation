using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>Posed Oculus assistant visual, independent of the player's tracked hands.</summary>
    public sealed class DclAssistantHand : MonoBehaviour
    {
        public Quaternion Axes {get;private set;}
        public Vector3 PalmCentre {get;private set;}
        public static DclAssistantHand Create(GameObject prefab,Transform parent,string name,bool left,Material material,bool gripping=false)
        {
            if(!prefab)throw new InvalidOperationException("Missing Oculus assistant hand: "+name);
            var go=Instantiate(prefab,parent,false);go.name=name;var hand=go.AddComponent<DclAssistantHand>();
            foreach(var animator in go.GetComponentsInChildren<Animator>(true))animator.enabled=false;
            foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))renderer.sharedMaterial=material;
            Transform Bone(string suffix){foreach(var bone in go.GetComponentsInChildren<Transform>(true))if(bone.name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))return bone;return null;}
            var wrist=Bone("_wrist");var middle=Bone("_middle1");var index=Bone("_index1");var pinky=Bone("_pinky1");
            if(!wrist||!middle||!index||!pinky)throw new InvalidOperationException("Assistant hand needs wrist, middle, index and pinky bones: "+name);
            var inverse=go.transform.worldToLocalMatrix;var origin=inverse.MultiplyPoint3x4(wrist.position);var m=inverse.MultiplyPoint3x4(middle.position);var i=inverse.MultiplyPoint3x4(index.position);var p=inverse.MultiplyPoint3x4(pinky.position);
            hand.Axes=Quaternion.LookRotation((m-origin).normalized,Vector3.Cross(i-origin,p-origin).normalized*(left?1:-1));hand.PalmCentre=(origin+(m+i+p)/3)*.5f;
            if(gripping)
            {
                foreach(string finger in new[]{"index","middle","ring","pinky"})for(int joint=1;joint<=3;joint++)
                {var bone=Bone("_"+finger+joint);if(bone)bone.localRotation*=Quaternion.Euler(0,0,joint==1?-25:joint==2?-65:-45);}
                for(int joint=1;joint<=3;joint++){var bone=Bone("_thumb"+joint);if(bone)bone.localRotation*=Quaternion.Euler(0,0,joint==1?-12:-25);}
            }
            foreach(var renderer in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.updateWhenOffscreen=true;renderer.allowOcclusionWhenDynamic=false;var mesh=new Mesh();renderer.BakeMesh(mesh);var bounds=renderer.localBounds;bounds.Encapsulate(mesh.bounds);bounds.Expand(.04f);renderer.localBounds=bounds;Destroy(mesh);
            }
            return hand;
        }
        public void PlacePalm(Vector3 centre,Vector3 fingers,Vector3 normal)
        {var rotation=Quaternion.LookRotation(fingers,normal)*Quaternion.Inverse(Axes);transform.SetLocalPositionAndRotation(centre-rotation*PalmCentre,rotation);}
    }
}

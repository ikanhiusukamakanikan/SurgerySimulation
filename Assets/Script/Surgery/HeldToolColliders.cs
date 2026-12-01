using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

namespace Surgery
{
    /// <summary>Keep grab/contact detection while letting held instruments pass through anatomy.</summary>
    [DisallowMultipleComponent]
    public sealed class HeldToolColliders : MonoBehaviour
    {
        sealed class Original {public bool trigger,disabledForHold;}
        readonly Dictionary<Collider,Original> originals=new Dictionary<Collider,Original>();
        readonly List<Collider> colliders=new List<Collider>();
        Grabbable grabbable;
        Rigidbody body;
        bool subscribed;
        public bool WasSolid(Collider collider)=>originals.TryGetValue(collider,out var original)&&!original.trigger;
        public static HeldToolColliders Install(GameObject tool,Grabbable source)
        {
            var policy=tool.GetComponent<HeldToolColliders>();if(!policy)policy=tool.AddComponent<HeldToolColliders>();
            policy.Unsubscribe();policy.grabbable=source;policy.body=tool.GetComponent<Rigidbody>();policy.Subscribe();policy.RefreshNow();return policy;
        }
        void OnEnable(){if(!grabbable)grabbable=GetComponent<Grabbable>();body=GetComponent<Rigidbody>();Subscribe();RefreshNow();}
        void Subscribe(){if(!subscribed&&isActiveAndEnabled&&grabbable){grabbable.WhenPointerEventRaised+=OnPointer;subscribed=true;}}
        void Unsubscribe(){if(subscribed&&grabbable)grabbable.WhenPointerEventRaised-=OnPointer;subscribed=false;}
        void OnPointer(PointerEvent value){if(value.Type==PointerEventType.Select||value.Type==PointerEventType.Unselect||value.Type==PointerEventType.Cancel)RefreshNow();}
        void LateUpdate(){RefreshNow();}
        public void RefreshNow()
        {
            bool held=grabbable&&grabbable.enabled&&grabbable.GrabPoints!=null&&grabbable.GrabPoints.Count>0;
#if UNITY_EDITOR
            var item=GetComponent<DclGrabItem>();var scalpel=GetComponent<ScalpelCutter>();
            held|=item&&item.simulateHeld||scalpel&&scalpel.editorSimulateHeld;
#endif
            GetComponentsInChildren(true,colliders);
            foreach(var collider in colliders)
            {
                // An attached clamp has its own body and its own collider policy.
                if(!collider||collider.attachedRigidbody!=body)continue;
                if(!originals.TryGetValue(collider,out var original)){original=new Original{trigger=collider.isTrigger};originals.Add(collider,original);}
                if(held&&collider is MeshCollider mesh&&!mesh.convex)
                {if(collider.enabled){collider.enabled=false;original.disabledForHold=true;}continue;}
                bool trigger=held||original.trigger;if(collider.isTrigger!=trigger)collider.isTrigger=trigger;
                if(!held&&original.disabledForHold){collider.enabled=true;original.disabledForHold=false;}
            }
        }
        void OnDisable()
        {
            Unsubscribe();foreach(var pair in originals)if(pair.Key)
            {pair.Key.isTrigger=pair.Value.trigger;if(pair.Value.disabledForHold){pair.Key.enabled=true;pair.Value.disabledForHold=false;}}
        }
    }
}

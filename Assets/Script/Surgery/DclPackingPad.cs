using UnityEngine;

namespace Surgery
{
    [DisallowMultipleComponent]
    public sealed class DclPackingPad : MonoBehaviour
    {
        public DclGrabItem item;
        public DclPadRecord evidence=new DclPadRecord();
        public Renderer[] visuals;
        public bool reservedForCompression;
        public bool Issued {get;set;}
        public bool IsSupply {get;set;}
        public int SpawnOrder {get;set;}
        public bool EnteredField {get;set;}
        public bool WasHeld {get;set;}
        public Vector3 PreviousPosition {get;set;}
        public float Wetness {get;private set;}
        public bool Locked=>item&&item.InteractionLocked;
        BoxCollider contact;
        Transform lockedAnchor;
        Vector3 lockedPosition;
        Quaternion lockedRotation;
        public BoxCollider ContactCollider {get {if(!contact)contact=GetComponent<BoxCollider>();return contact;}}
        public void LockTo(Transform anchor)
        {
            if(Locked)return;
            transform.SetParent(anchor,true);lockedAnchor=anchor;lockedPosition=transform.localPosition;lockedRotation=transform.localRotation;
            item.SetInteractionLocked(true);MaintainLock();
        }
        public void MaintainLock()
        {
            if(!Locked||!lockedAnchor)return;
            if(transform.parent!=lockedAnchor)transform.SetParent(lockedAnchor,false);
            transform.SetLocalPositionAndRotation(lockedPosition,lockedRotation);
            var body=GetComponent<Rigidbody>();if(!body)return;
            if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;body.isKinematic=true;}body.useGravity=false;
        }
        void LateUpdate(){MaintainLock();}
        MaterialPropertyBlock properties;
        public Color BloodTint {get;set;}=new Color(0.27f,0.035f,0.045f);
        public Color CleanTint {get;set;}=Color.white;
        public float TargetWetness {get;set;}=1;
        public void TickStaining(float dt,float seconds)
        {if(evidence.effective)Wet(Mathf.Max(0,dt)*TargetWetness/Mathf.Max(.1f,seconds));}
        public void Wet(float amount)
        {
            Wetness=Mathf.Clamp(Wetness+amount,0,TargetWetness);if(properties==null)properties=new MaterialPropertyBlock();
            properties.SetColor("_BaseColor",Color.Lerp(CleanTint,BloodTint,Wetness));
            properties.SetFloat("_Smoothness",Mathf.Lerp(.15f,.55f,Wetness));
            foreach(var r in visuals)if(r&&r.name.IndexOf("marker",System.StringComparison.OrdinalIgnoreCase)<0)r.SetPropertyBlock(properties);
        }
        public void ResetPad()
        {
            item.SetInteractionLocked(false);lockedAnchor=null;
            int id=evidence.id;evidence=new DclPadRecord{id=id,compression=reservedForCompression};
            EnteredField=WasHeld=false;Wetness=0;item.ResetItem();Wet(0);PreviousPosition=transform.position;
            var body=GetComponent<Rigidbody>();body.isKinematic=false;body.useGravity=true;
        }
    }
}

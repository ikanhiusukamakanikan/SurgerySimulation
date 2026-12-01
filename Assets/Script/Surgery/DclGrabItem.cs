using Oculus.Interaction;
using UnityEngine;

namespace Surgery
{
    [DisallowMultipleComponent]
    public sealed class DclGrabItem : MonoBehaviour
    {
        public Grabbable grabbable;
        public Transform tip;
        public bool isClot;
        public int clotIndex;
        public bool Disposed {get;private set;}
        public Pose Home {get;private set;}
        public int LastPointerId {get;private set;}
        public bool InteractionLocked {get;private set;}
        Behaviour[] lockedInteractions;
        bool[] interactionStates;
        public void SetInteractionLocked(bool value)
        {
            if(InteractionLocked==value)return;
            InteractionLocked=value;
            if(value)
            {
                lockedInteractions=new Behaviour[]{grabbable,GetComponent<GrabInteractable>(),GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>()};
                interactionStates=new bool[lockedInteractions.Length];
                for(int i=0;i<lockedInteractions.Length;i++)if(lockedInteractions[i]){interactionStates[i]=lockedInteractions[i].enabled;lockedInteractions[i].enabled=false;}
            }
            else if(lockedInteractions!=null)
            {for(int i=0;i<lockedInteractions.Length;i++)if(lockedInteractions[i])lockedInteractions[i].enabled=interactionStates[i];lockedInteractions=null;interactionStates=null;}
        }
        public event System.Action<Collider> Contact;
        void OnCollisionEnter(Collision collision){Contact?.Invoke(collision.collider);}
        void OnCollisionStay(Collision collision){Contact?.Invoke(collision.collider);}
        void OnTriggerEnter(Collider other){Contact?.Invoke(other);}
        void OnTriggerStay(Collider other){Contact?.Invoke(other);}
        void OnEnable(){if(grabbable)grabbable.WhenPointerEventRaised+=OnPointer;}
        void OnDisable(){if(grabbable)grabbable.WhenPointerEventRaised-=OnPointer;}
        void OnPointer(PointerEvent value)
        {
            if(InteractionLocked||value.Type!=PointerEventType.Select)return;
            LastPointerId=value.Identifier;
            // Wake a resting instrument before the physics grab applies velocities.
            var body=GetComponent<Rigidbody>();if(body){body.isKinematic=false;body.WakeUp();}
        }
        public Oculus.Interaction.Input.IController HeldController
        {
            get
            {
                var grab=GetComponent<GrabInteractable>();if(!grab)return null;
                foreach(var interactor in grab.SelectingInteractors)
                {
                    var source=interactor.GetComponentInParent<Oculus.Interaction.Input.ControllerRef>();if(source)return source;
                    var controller=interactor.GetComponentInParent<Oculus.Interaction.Input.Controller>();if(controller)return controller;
                }
                return null;
            }
        }
#if UNITY_EDITOR
        [System.NonSerialized] public bool simulateHeld;
#endif
        public bool IsHeld
        {
            get {
                if(InteractionLocked)return false;
#if UNITY_EDITOR
                if(simulateHeld)return true;
#endif
                return grabbable&&grabbable.GrabPoints!=null&&grabbable.GrabPoints.Count>0;
            }
        }
        public string InputKind
        {get {var controller=GetComponent<GrabInteractable>();return controller&&controller.State==InteractableState.Select?"controller":"hand";}}
        public void SetHome(){Home=new Pose(transform.position,transform.rotation);}
        public void Recover(){if(IsHeld||Disposed)return;DclArt.ResetBody(transform,Home);}
        public void ResetItem(){SetInteractionLocked(false);Disposed=false;gameObject.SetActive(true);DclArt.ResetBody(transform,Home);}
        public void DisposeIntoTray(){if(IsHeld||Disposed)return;Disposed=true;gameObject.SetActive(false);}
        public void DisposeIntoBowl()
        {
            if(IsHeld||Disposed)return;Disposed=true;SetInteractionLocked(true);
            var body=GetComponent<Rigidbody>();if(body){body.isKinematic=false;body.useGravity=true;}
        }
    }
}

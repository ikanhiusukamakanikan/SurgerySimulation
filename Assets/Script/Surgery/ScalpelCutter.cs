using Oculus.Interaction;
using UnityEngine;

namespace Surgery
{
    [DefaultExecutionOrder(100),DisallowMultipleComponent]
    public sealed class ScalpelCutter : MonoBehaviour
    {
        public SurgeryCuttingSystem cuttingSystem;
        public Grabbable grabbable;
        public Transform bladeHeel,bladeTip;
        [Tooltip("Local direction perpendicular to the flat blade face.")]
        public Vector3 bladeNormal=Vector3.forward;
        [Tooltip("Use Meta's velocity-driven grab transformer. Tool colliders become triggers while held and return to solid on release.")]
        public bool usePhysicsGrab=true;
        [Range(0.0002f,0.002f)] public float bladeCollisionRadius=0.0004f;
        [Tooltip("Reject tracking jumps larger than this distance between frames, in metres.")]
        [Min(0.01f)] public float maximumTrackingStep=0.06f;
        [Tooltip("Editor-only test mode. A player build always requires the scalpel to be held.")]
        public bool editorSimulateHeld;
        Vector3 previousHeel,previousTip;
        bool hadPose;
        float previousSample;
        public bool IsHeld { get; private set; }
        public static readonly Vector3 CalibratedHeel=new Vector3(0.0007197913f,0.010466773f,0.00001391497f);
        public static readonly Vector3 CalibratedTip=new Vector3(-0.0003547457f,0.013539387f,0.00001391450f);
        public void MigrateLegacyBladeMarkers()
        {
            // The first setup used blade-mesh coordinates in the handle/root space. Only
            // migrate that exact legacy pair; preserve deliberate user calibrations.
            if(bladeHeel&&bladeTip&&bladeHeel.parent==transform&&bladeTip.parent==transform&&
               (bladeHeel.localPosition-new Vector3(0.00273f,0.0071f,0)).sqrMagnitude<1e-14f&&
               (bladeTip.localPosition-new Vector3(0.00230f,0.014205f,0)).sqrMagnitude<1e-14f)
            {bladeHeel.localPosition=CalibratedHeel;bladeTip.localPosition=CalibratedTip;}
        }
        public void ConfigurePhysicsGrab()
        {
            MigrateLegacyBladeMarkers();
            if(!grabbable)grabbable=GetComponent<Grabbable>();
            if(grabbable)HeldToolColliders.Install(gameObject,grabbable);
            if(!usePhysicsGrab||!grabbable)return;
            var body=GetComponent<Rigidbody>();if(!body)body=gameObject.AddComponent<Rigidbody>();
            body.isKinematic=false;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.maxDepenetrationVelocity=1;
            // Keep the large grab trigger separate from the narrow solid cutting edge.
            var transformer=GetComponent<GrabFreePhysicsTransformer>();
            if(!transformer)transformer=gameObject.AddComponent<GrabFreePhysicsTransformer>();
            transformer.InjectOptionalRigidbody(body);transformer.VelocityFactor=30;
            transformer.MaxLinearDelta=0.5f;transformer.AngularVelocityFactor=0.4f;transformer.MaxAngularDelta=4;
            grabbable.InjectOptionalOneGrabTransformer(transformer);grabbable.InjectOptionalTwoGrabTransformer(transformer);
            grabbable.InjectOptionalRigidbody(body);
            grabbable.InjectOptionalKinematicWhileSelected(false);
            if(!bladeHeel||!bladeTip)return;
            var edge=transform.Find("Blade Collision");
            if(!edge){edge=new GameObject("Blade Collision").transform;edge.SetParent(transform,false);}
            var heel=transform.InverseTransformPoint(bladeHeel.position);var tip=transform.InverseTransformPoint(bladeTip.position);
            edge.localPosition=(heel+tip)*0.5f;edge.localRotation=Quaternion.FromToRotation(Vector3.up,(tip-heel).normalized);edge.localScale=Vector3.one;
            var capsule=edge.GetComponent<CapsuleCollider>();if(!capsule)capsule=edge.gameObject.AddComponent<CapsuleCollider>();
            float scale=Mathf.Max(0.00001f,Mathf.Abs(transform.lossyScale.x));
            capsule.direction=1;capsule.radius=bladeCollisionRadius/scale;capsule.height=(tip-heel).magnitude+capsule.radius*2;
            capsule.isTrigger=false;capsule.contactOffset=0.0001f;edge.gameObject.layer=gameObject.layer;
            var meshFilter=GetComponent<MeshFilter>();
            if(meshFilter&&meshFilter.sharedMesh)
            {
                var handle=transform.Find("Handle Collision");
                if(!handle){handle=new GameObject("Handle Collision").transform;handle.SetParent(transform,false);}
                var box=handle.GetComponent<BoxCollider>();if(!box)box=handle.gameObject.AddComponent<BoxCollider>();
                box.center=meshFilter.sharedMesh.bounds.center;box.size=Vector3.Max(meshFilter.sharedMesh.bounds.size,Vector3.one*(0.0005f/scale));
                box.isTrigger=false;box.contactOffset=0.0001f;handle.gameObject.layer=gameObject.layer;
            }
            GetComponent<HeldToolColliders>().RefreshNow();
        }
        void Awake(){if(!grabbable)grabbable=GetComponent<Grabbable>();ConfigurePhysicsGrab();}
        void OnEnable(){if(grabbable)grabbable.WhenPointerEventRaised+=OnGrabChanged;}
        void OnGrabChanged(PointerEvent pointer)
        {
            // A select can arrive after the procedure froze an unheld tool. Velocity
            // transformers require a dynamic body, including when resuming a grab.
            if(pointer.Type==PointerEventType.Select&&usePhysicsGrab)
            {
                var body=GetComponent<Rigidbody>();
                if(body){body.isKinematic=false;body.WakeUp();}
            }
            if(pointer.Type==PointerEventType.Select||pointer.Type==PointerEventType.Unselect||pointer.Type==PointerEventType.Cancel)
            {hadPose=false;if(cuttingSystem)cuttingSystem.EndStroke();}
        }
        void LateUpdate()
        {
            bool held=grabbable&&grabbable.GrabPoints.Count>0;
#if UNITY_EDITOR
            held|=editorSimulateHeld;
#endif
            IsHeld=held;
            if(!held||!cuttingSystem||!bladeHeel||!bladeTip){if(hadPose&&cuttingSystem)cuttingSystem.EndStroke();hadPose=false;return;}
            var heel=bladeHeel.position;var tip=bladeTip.position;
            cuttingSystem.WarmScalpelCollisions(heel,tip);
            if((tip-heel).sqrMagnitude<0.000001f){hadPose=false;return;}
            if(!hadPose){previousHeel=heel;previousTip=tip;hadPose=true;previousSample=Time.time;return;}
            // Preserve the whole sweep between cutting ticks, but never sweep a tracking teleport.
            if(Vector3.Distance(heel,previousHeel)>maximumTrackingStep||Vector3.Distance(tip,previousTip)>maximumTrackingStep){previousHeel=heel;previousTip=tip;previousSample=Time.time;return;}
            if(Time.time-previousSample<1f/cuttingSystem.cuttingUpdatesPerSecond)return;
            cuttingSystem.ProcessStroke(previousHeel,previousTip,heel,tip,transform.TransformDirection(bladeNormal).normalized);
            previousHeel=heel;previousTip=tip;previousSample=Time.time;
        }
        void OnDisable(){if(grabbable)grabbable.WhenPointerEventRaised-=OnGrabChanged;if(cuttingSystem)cuttingSystem.EndStroke();hadPose=false;}
        void OnDrawGizmosSelected(){if(!bladeHeel||!bladeTip)return;Gizmos.color=Color.cyan;Gizmos.DrawLine(bladeHeel.position,bladeTip.position);Gizmos.DrawSphere(bladeHeel.position,0.001f);Gizmos.DrawSphere(bladeTip.position,0.001f);}
    }
}

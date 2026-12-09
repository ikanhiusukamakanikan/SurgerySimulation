using System;
using UnityEngine;

namespace Surgery
{
    public enum DclClampState { Tray, MountedOpen, ClosedOnPedicle, RecapturedOpen, ClosedOnWrongStructure }
    /// <summary>One authoritative spring-clamp state, shared by hand-operated lever and controller trigger.</summary>
    public sealed class DclPringleTool
    {
        readonly DclScenarioController owner;
        readonly AbdominalAccessController access;
        readonly DclScenarioProfile profile;
        readonly DclTraumaAnatomy anatomy;
        readonly DclPhase34Equipment equipment;
        readonly Transform frame,coupler,upper,lower;
        readonly Rigidbody clampBody;
        readonly Collider[] clampColliders,applierColliders;
        readonly bool[] clampColliderEnabled;
        readonly GameObject ghost,returnGhost;
        readonly BoxCollider ghostContact,returnContact;
        readonly Vector3 closedUpper,closedLower;
        readonly Quaternion joint=Quaternion.Euler(-65,0,0);
        readonly OVRCameraRig rig;
        readonly Oculus.Interaction.Input.Controller[] controllers;
        Oculus.Interaction.Input.IController selectedInput;
        readonly GameObject mountedCollision;
        readonly BoxCollider mountedUpper,mountedLower;
        readonly Vector3 mountOffset=new Vector3(-0.035f,0,0);
        bool squeeze,handSqueeze,returned,withdrawn;
        bool awaitingActuation,contactArmed=true;
        bool recaptureLeftGhost,waitForActuatorRelease,returnClearanceRequired;
        const float ContactSlack=0.002f;
        const float RearmClearance=0.02f;
        const float RecoveryDepth=.8f,RecoveryRadiusSquared=9;
        bool wasApplierHeld;
        int previousOwner;
        string lastInput;
        OVRInput.Controller selectedController;
        float detachStable;
        float closure,closureTarget;
        bool suspended,applierActive,clampActive;
        public float Closure=>equipment?closure:JawClosed?1:0;
        public bool UsesSceneEquipment=>equipment;
        public DclGrabItem Applier {get;private set;}
        public DclGrabItem Clamp {get;private set;}
        public Transform Tray {get;private set;}
        public DclClampState State {get;private set;}
        public bool Closed=>State==DclClampState.ClosedOnPedicle&&(!equipment||closure>=.999f);
        public bool JawClosed=>State==DclClampState.ClosedOnPedicle||State==DclClampState.ClosedOnWrongStructure;
        public bool Detached=>Closed&&withdrawn;
        public bool Returned=>returned&&State==DclClampState.Tray;
        public float PositionErrorMm {get;private set;}
        public float AngleError {get;private set;}
        public float Quality {get;private set;}
        public int RejectedApplications {get;private set;}
        public float OcclusionSeconds {get;private set;}
        public string Feedback {get;private set;}="clamp_load";
        public string LastObstruction {get;private set;}
        public bool AnyHeld=>Applier.IsHeld||Clamp.IsHeld;
        public bool ClearOfOrganMotion
        {
            get
            {
                var path=anatomy.PringleMotionBounds;
                foreach(var collider in applierColliders)
                    if(collider&&collider.enabled&&collider.gameObject.activeInHierarchy&&path.Intersects(collider.bounds))return false;
                return true;
            }
        }
        public Transform VesselTarget=>ghost.transform;
        public Pose ReturnPose=>new Pose(returnGhost.transform.position,returnGhost.transform.rotation);
        public Pose Candidate
        {
            get {var rotation=coupler.rotation*joint;return new Pose(coupler.position-rotation*mountOffset,rotation);}
        }
        public Pose DesiredApplierPose
        {
            get {var rotation=anatomy.Pedicle.rotation*Quaternion.Inverse(joint);return new Pose(anatomy.Pedicle.position+anatomy.Pedicle.rotation*mountOffset-rotation*coupler.localPosition,rotation);}
        }
        public DclPringleTool(DclScenarioController scenario,DclTraumaAnatomy structures,DclArt art)
        {
            owner=scenario;profile=owner.profile;access=owner.Access;frame=access.Frame;anatomy=structures;equipment=owner.GetComponent<DclPhase34Equipment>();
            rig=UnityEngine.Object.FindAnyObjectByType<OVRCameraRig>();
            controllers=UnityEngine.Object.FindObjectsByType<Oculus.Interaction.Input.Controller>(FindObjectsInactive.Include);
            Tray=new GameObject(equipment?"Clamp return location":"Bulldog instrument tray").transform;Tray.SetParent(frame,false);Tray.localPosition=new Vector3(-0.46f,-0.04f,-0.40f);
            if(equipment)
            {
                equipment.InitializeTools(art);Applier=equipment.Applier;Clamp=equipment.Clamp;upper=equipment.clampTop;lower=equipment.clampBottom;
                Tray.SetPositionAndRotation(Clamp.Home.position-frame.up*.02f,frame.rotation);joint=equipment.MountRotation;mountOffset=equipment.ClampMountOffset;
            }
            else
            {
            DclArt.Shape(Tray,"Clamp tray",PrimitiveType.Cube,Vector3.zero,new Vector3(0.30f,0.015f,0.45f),art.tray,true);
            DclArt.Shape(Tray,"Clamp resting cradle",PrimitiveType.Cube,new Vector3(-0.075f,0.012f,0.06f),new Vector3(0.09f,0.012f,0.03f),art.tray,true);
            Applier=Tool("Bulldog applier",profile.applierVisualPrefab?profile.applierVisualPrefab:Resources.Load<GameObject>("Dcl/Bulldog Applier"),Tray.localPosition+new Vector3(0.055f,0.035f,-0.08f),false);
            Clamp=Tool("Detachable bulldog clamp",profile.bulldogVisualPrefab?profile.bulldogVisualPrefab:Resources.Load<GameObject>("Dcl/Bulldog Clamp"),Tray.localPosition+new Vector3(-0.075f,0.025f,0.06f),true);
            }
            coupler=new GameObject("Applier coupling").transform;coupler.SetParent(Applier.transform,false);coupler.localPosition=equipment?equipment.CouplingPosition:new Vector3(0,0,0.32f);
            foreach(var t in Clamp.GetComponentsInChildren<Transform>()){if(t.name=="UpperJaw")upper=t;if(t.name=="LowerJaw")lower=t;}
            if(!upper||!lower)throw new InvalidOperationException("Bulldog visual needs UpperJaw and LowerJaw transform markers.");
            closedUpper=upper.localPosition;closedLower=lower.localPosition;if(!equipment){var scale=upper.localScale;scale.x=profile.clampJawLength;upper.localScale=lower.localScale=scale;}
            clampBody=Clamp.GetComponent<Rigidbody>();
            clampColliders=Clamp.GetComponentsInChildren<Collider>(true);clampColliderEnabled=new bool[clampColliders.Length];
            for(int i=0;i<clampColliders.Length;i++)clampColliderEnabled[i]=clampColliders[i].enabled;
            clampBody.isKinematic=true;clampBody.useGravity=false;
            // While mounted, the jaws collide as part of the applier's dynamic body.
            // The detached clamp keeps its own grab collider for pickup/return.
            mountedCollision=new GameObject("Mounted clamp collision");mountedCollision.transform.SetParent(coupler,false);
            mountedCollision.transform.localRotation=joint;mountedCollision.transform.localPosition=-(joint*mountOffset);
            BoxCollider Jaw(string name)
            {
                var go=new GameObject(name);go.transform.SetParent(mountedCollision.transform,false);var c=go.AddComponent<BoxCollider>();
                c.size=new Vector3(profile.clampJawLength,0.004f,0.009f);c.contactOffset=0.0005f;return c;
            }
            mountedUpper=Jaw("Upper jaw collision");mountedLower=Jaw("Lower jaw collision");mountedCollision.SetActive(false);
            var lever=new GameObject("Hand operated applier lever");lever.transform.SetParent(Applier.transform,false);lever.transform.localPosition=equipment?new Vector3(.015f,0,-.13f):new Vector3(0.048f,0,0);
            var leverCollider=lever.AddComponent<BoxCollider>();leverCollider.size=new Vector3(0.028f,0.025f,0.045f);lever.layer=5;
            var button=lever.AddComponent<DclUiButton>();button.scenario=owner;button.action=10;
            leverCollider.isTrigger=equipment;
            if(!equipment)DclArt.Shape(lever.transform,"Lever touch surface",PrimitiveType.Cube,Vector3.zero,leverCollider.size,art.cyan);
            applierColliders=Applier.GetComponentsInChildren<Collider>(true);Clamp.Contact+=OnClampContact;
            ghost=equipment?equipment.CloneClamp(anatomy.Pedicle,"Clamp target ghost",Resources.Load<Material>("Dcl/Ghost")):UnityEngine.Object.Instantiate(profile.bulldogVisualPrefab?profile.bulldogVisualPrefab:Resources.Load<GameObject>("Dcl/Bulldog Clamp"),anatomy.Pedicle,false);ghost.name="Bulldog target ghost";
            foreach(var r in ghost.GetComponentsInChildren<Renderer>(true))r.sharedMaterial=Resources.Load<Material>("Dcl/Ghost");
            foreach(var c in ghost.GetComponentsInChildren<Collider>(true))c.enabled=false;ghost.SetActive(false);
            BoxCollider QueryVolume(GameObject visual)
            {
                var contactBounds=new Bounds();bool firstMesh=true;
                foreach(var filter in visual.GetComponentsInChildren<MeshFilter>(true))
                {var bounds=DclEquipmentColliders.LocalBounds(filter,visual.transform);if(firstMesh){contactBounds=bounds;firstMesh=false;}else contactBounds.Encapsulate(bounds);}
                // Keep the trigger independent from the hidden guide so PhysX always has a live shape.
                var probe=new GameObject(visual.name+" contact query");probe.layer=2;probe.transform.SetParent(visual.transform.parent,false);probe.transform.SetLocalPositionAndRotation(visual.transform.localPosition,visual.transform.localRotation);probe.transform.localScale=visual.transform.localScale;
                var query=probe.AddComponent<BoxCollider>();query.center=contactBounds.center;query.size=contactBounds.size+Vector3.one*.001f;query.isTrigger=true;return query;
            }
            ghostContact=QueryVolume(ghost);
            returnGhost=equipment?equipment.CloneClamp(frame,"Clamp return ghost",Resources.Load<Material>("Dcl/Ghost")):UnityEngine.Object.Instantiate(profile.bulldogVisualPrefab?profile.bulldogVisualPrefab:Resources.Load<GameObject>("Dcl/Bulldog Clamp"),frame,false);returnGhost.name="Bulldog return ghost";
            returnGhost.transform.SetPositionAndRotation(Clamp.Home.position,Clamp.Home.rotation);
            foreach(var r in returnGhost.GetComponentsInChildren<Renderer>(true))r.sharedMaterial=Resources.Load<Material>("Dcl/Ghost");
            foreach(var c in returnGhost.GetComponentsInChildren<Collider>(true))c.enabled=false;returnGhost.SetActive(false);
            returnContact=QueryVolume(returnGhost);
            Applier.gameObject.SetActive(false);Clamp.gameObject.SetActive(false);
        }
        DclGrabItem Tool(string name,GameObject prefab,Vector3 home,bool clamp)
        {
            if(!prefab)throw new InvalidOperationException("Missing temporary tool visual: "+name);
            var go=new GameObject(name);go.SetActive(false);go.transform.SetParent(frame,false);go.transform.localPosition=home;UnityEngine.Object.Instantiate(prefab,go.transform,false);
            if(clamp){var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(0.09f,0.018f,0.024f);collider.center=new Vector3(-0.01f,0,0);}
            else
            {
                var grip=go.AddComponent<CapsuleCollider>();grip.direction=2;grip.height=0.11f;grip.radius=0.013f;
                var shaft=new GameObject("Applier shaft collision");shaft.transform.SetParent(go.transform,false);
                var collider=shaft.AddComponent<CapsuleCollider>();collider.direction=2;collider.height=0.308f;collider.center=new Vector3(0,0,0.17f);collider.radius=0.004f;
                var tip=new GameObject("Articulated tip collision");tip.transform.SetParent(go.transform,false);tip.transform.localPosition=new Vector3(0,0,0.32f);tip.transform.localRotation=joint;
                tip.AddComponent<BoxCollider>().size=new Vector3(0.016f,0.016f,0.02f);
            }
            var item=go.AddComponent<DclGrabItem>();item.grabbable=DclArt.MakeGrabbable(go,clamp?0.03f:0.13f);go.SetActive(true);item.SetHome();return item;
        }
        public void Show(){Applier.gameObject.SetActive(true);Clamp.gameObject.SetActive(true);ParkAtHome(Applier);ParkAtHome(Clamp);clampBody.useGravity=false;}
        public void ToggleHandLever()
        {
            if(!Applier.IsHeld||owner.Paused||owner.Stopped||(!owner.FreeAssessment&&owner.Phase!=DclPhase.Pringle))return;
            if(Applier.InputKind=="controller"&&!Application.isEditor)return;
            handSqueeze=!squeeze;SetActuator(handSqueeze);
        }
        public static bool ValidPose(Pose actual,Pose target,DclScenarioProfile settings,out float distance,out float angle,out float quality)
        {
            distance=Vector3.Distance(actual.position,target.position);angle=Quaternion.Angle(actual.rotation,target.rotation);
            // Full width of the prepared bundle must fit within the jaw contact length and open gap.
            bool span=true;var inverse=Quaternion.Inverse(actual.rotation);
            for(int i=0;i<8;i++)
            {
                float t=i*Mathf.PI/4;var point=target.position+target.rotation*new Vector3(Mathf.Cos(t)*settings.preparedPedicleRadius,Mathf.Sin(t)*settings.preparedPedicleRadius,0);
                var local=inverse*(point-actual.position);
                if(Mathf.Abs(local.x)>settings.clampJawLength*0.5f-0.002f||Mathf.Abs(local.y)>settings.clampJawOpening*0.5f-0.002f)span=false;
            }
            quality=0.7f*(1-Mathf.Clamp01(distance/settings.clampPositionTolerance))+0.3f*(1-Mathf.Clamp01(angle/settings.clampAngleTolerance));
            return span&&distance<=settings.clampPositionTolerance&&angle<=settings.clampAngleTolerance;
        }
        public bool SetActuator(bool pressed)
        {
            if(owner.Paused||owner.Stopped||(!owner.FreeAssessment&&owner.Phase!=DclPhase.Pringle)||!anatomy.ReadyForPlacement)return false;
            if(JawClosed&&!anatomy.PringleExposed)return false;
            if(pressed&&!Applier.IsHeld)return false;
            awaitingActuation=false;
            if(pressed==squeeze&&(!pressed||State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen))return true;
            squeeze=pressed;
            if(pressed)
            {
                if(State==DclClampState.Tray||JawClosed)
                {
                    if(!TouchesApplier()){Feedback="clamp_coupling";return false;}
                    MountClamp(false);
                }
            }
            else if(State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen)
            {
                if(!TryMountedPlacement(true))
                {
                    // Releasing a trigger, hand grip, or lever never drops a mounted
                    // clamp in air or on a different organ. Only a ghost can accept it.
                    squeeze=awaitingActuation=true;handSqueeze=false;Feedback="clamp_position";
                    if(owner.Trauma!=null&&owner.Trauma.Packing.InOperativeField(Candidate.position))
                    {RejectedApplications++;owner.Recorder.Log(owner.Phase,"clamp_rejected","ghost pose");}
                    return false;
                }
            }
            return true;
        }
        bool TryMountedPlacement(bool explicitActuation)
        {
            if(owner.Paused||owner.Stopped||(!owner.FreeAssessment&&owner.Phase!=DclPhase.Pringle)||!anatomy.ReadyForPlacement)return false;
            if(State==DclClampState.RecapturedOpen)
            {
                var target=ReturnPose;
                if(TouchesReturnGhost())
                {
                    FinishMount(target,frame);State=DclClampState.Tray;returned=true;returnClearanceRequired=true;SetClampPickable(true);Feedback="clamp_returned";
                    owner.Recorder.Log(owner.Phase,"clamp_returned");return true;
                }
                if(!explicitActuation&&!recaptureLeftGhost)return false;
            }
            if(State!=DclClampState.MountedOpen&&State!=DclClampState.RecapturedOpen)return false;
            if(!anatomy.PringleExposed)return false;
            var ghostPose=new Pose(ghost.transform.position,ghost.transform.rotation);
            if(owner.FreeAssessment&&!explicitActuation)return false;
            if(!TouchesVesselGhost())
            {
                if(owner.FreeAssessment&&explicitActuation&&owner.Injuries.TryWrongClamp(Candidate,out var receiver))
                {
                    var wrongPose=Candidate;Quality=0;FinishMount(wrongPose,receiver.transform);
                    State=DclClampState.ClosedOnWrongStructure;closure=closureTarget=1;if(equipment)equipment.SetClosure(1);
                    owner.Recorder.Log(owner.Phase,"clamp_wrong_structure",receiver.name);
                    string incidentId="";foreach(var incident in owner.Penalties.Tracker.Incidents)if(incident.rule=="P05")incidentId=incident.id;
                    owner.StopSimulation("stop_wrong_clamp",incidentId,receiver.name);
                    return true;
                }
                return false;
            }
            var actual=Candidate;
            PositionErrorMm=Vector3.Distance(actual.position,ghostPose.position)*1000;AngleError=Quaternion.Angle(actual.rotation,ghostPose.rotation);Quality=1;
            if(owner.FreeAssessment)
            {
                bool valid=ValidPose(actual,ghostPose,profile,out _,out _,out float measuredQuality);Quality=valid?measuredQuality:0;
            }
            FinishMount(owner.FreeAssessment?actual:ghostPose,anatomy.Pedicle);State=DclClampState.ClosedOnPedicle;closureTarget=1;returned=false;withdrawn=false;detachStable=0;Feedback="clamp_closed";
            if(owner.FreeAssessment&&Quality<=0)owner.Recorder.Log(owner.Phase,"clamp_misplaced","pedicle pose");
            owner.Recorder.Log(owner.Phase,"clamp_closed",value:$"mm={PositionErrorMm:0.000};degrees={AngleError:0.000}");return true;
        }
        public bool TouchesVesselGhost()=>TouchesGhost(ghostContact);
        public bool TouchesReturnGhost()=>TouchesGhost(returnContact);
        bool TouchesGhost(BoxCollider volume)
        {
            bool Touches(BoxCollider collider)=>Physics.ComputePenetration(collider,collider.transform.position,collider.transform.rotation,volume,volume.transform.position,volume.transform.rotation,out _,out _);
            return Touches(mountedUpper)||Touches(mountedLower);
        }
        void FinishMount(Pose target,Transform parent)
        {
            mountedCollision.SetActive(false);contactArmed=false;squeeze=handSqueeze=awaitingActuation=false;waitForActuatorRelease=true;
            Clamp.transform.SetParent(parent,true);DclArt.ResetBody(Clamp.transform,target);clampBody.isKinematic=true;clampBody.useGravity=false;SetClampColliders(true);
            if(equipment)closureTarget=0;
            else{upper.localPosition=new Vector3(closedUpper.x,0.006f,closedUpper.z);lower.localPosition=new Vector3(closedLower.x,-0.006f,closedLower.z);}
        }
        bool CanAttach=>!owner.Paused&&!owner.Stopped&&!returnClearanceRequired&&anatomy.ReadyForPlacement&&(!equipment||Applier.IsHeld)&&(owner.FreeAssessment||owner.Phase==DclPhase.Pringle)&&Applier.gameObject.activeInHierarchy&&Clamp.gameObject.activeInHierarchy&&(State==DclClampState.Tray||State==DclClampState.ClosedOnPedicle&&withdrawn&&anatomy.PringleExposed);
        void OnClampContact(Collider other)
        {
            if(contactArmed&&CanAttach&&other&&other.transform.IsChildOf(Applier.transform))MountClamp(true);
        }
        bool TouchesApplier(float slack=ContactSlack)
        {
            // Check the whole physical tool, including its grip and shaft. The small
            // slack matches PhysX contact separation, rather than a coupling target.
            foreach(var clamp in clampColliders)
            {
                if(!clamp||!clamp.enabled||!clamp.gameObject.activeInHierarchy)continue;
                foreach(var applier in applierColliders)
                {
                    if(!applier||!applier.enabled||!applier.gameObject.activeInHierarchy)continue;
                    var bounds=applier.bounds;bounds.Expand(slack*2);if(!bounds.Intersects(clamp.bounds))continue;
                    if(Physics.ComputePenetration(clamp,clamp.transform.position,clamp.transform.rotation,applier,applier.transform.position,applier.transform.rotation,out _,out _))return true;
                    var point=clamp.ClosestPoint(applier.bounds.center);
                    for(int i=0;i<4;i++)point=clamp.ClosestPoint(applier.ClosestPoint(point));
                    if((point-applier.ClosestPoint(point)).sqrMagnitude<=slack*slack)return true;
                }
            }
            return false;
        }
        void MountClamp(bool automatic)
        {
            bool recapture=JawClosed;
            State=recapture?DclClampState.RecapturedOpen:DclClampState.MountedOpen;
            // Disabling the Meta grab cancels any off-hand selection, so a held
            // clamp can transfer to the applier without two transformers fighting.
            SetClampPickable(false);SetClampColliders(false);clampBody.isKinematic=true;clampBody.useGravity=false;
            Clamp.transform.SetParent(coupler,true);DclArt.ResetBody(Clamp.transform,Candidate);
            squeeze=true;handSqueeze=false;awaitingActuation=automatic;contactArmed=false;withdrawn=false;returned=false;
            recaptureLeftGhost=false;
            if(equipment)closureTarget=0;
            else{upper.localPosition=new Vector3(closedUpper.x,profile.clampJawOpening*0.5f,closedUpper.z);lower.localPosition=new Vector3(closedLower.x,-profile.clampJawOpening*0.5f,closedLower.z);}
            UpdateMountedCollision();Feedback="clamp_loaded";
            owner.Recorder.Log(owner.Phase,recapture?"clamp_recaptured_open":"clamp_loaded_open",value:automatic?"tool contact":"actuator");
        }
        void SetClampColliders(bool enabled)
        {for(int i=0;i<clampColliders.Length;i++)if(clampColliders[i])clampColliders[i].enabled=enabled&&clampColliderEnabled[i];}
        void UpdateMountedCollision()
        {
            bool mounted=State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen;
            mountedCollision.SetActive(mounted);
            if(equipment){var a=equipment.JawBounds(upper);var b=equipment.JawBounds(lower);mountedUpper.center=a.center;mountedUpper.size=a.size;mountedLower.center=b.center;mountedLower.size=b.size;return;}
            mountedUpper.center=new Vector3(closedUpper.x,profile.clampJawOpening*0.5f,closedUpper.z);
            mountedLower.center=new Vector3(closedLower.x,-profile.clampJawOpening*0.5f,closedLower.z);
        }
        void SelectController()
        {
            selectedInput=Applier.HeldController;
            if(selectedInput==null)
            {
                float nearest=float.PositiveInfinity;
                foreach(var controller in controllers)
                    if(controller&&controller.isActiveAndEnabled&&controller.IsConnected&&controller.IsPoseValid&&controller.TryGetPose(out var pose))
                    {float d=(pose.position-Applier.transform.position).sqrMagnitude;if(d<nearest){nearest=d;selectedInput=controller;}}
            }
            if(selectedInput!=null)selectedController=selectedInput.Handedness==Oculus.Interaction.Input.Handedness.Left?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
            else if(rig)selectedController=Vector3.SqrMagnitude(rig.leftControllerAnchor.position-Applier.transform.position)<Vector3.SqrMagnitude(rig.rightControllerAnchor.position-Applier.transform.position)?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
        }
        bool ControllerPressed()
        {
            if(!Applier.IsHeld)return false;
            if(selectedInput!=null&&selectedInput.IsConnected&&selectedInput.IsPoseValid)
                return selectedInput.IsButtonUsageAnyActive(Oculus.Interaction.Input.ControllerButtonUsage.TriggerButton);
            var node=selectedController==OVRInput.Controller.LTouch?UnityEngine.XR.XRNode.LeftHand:UnityEngine.XR.XRNode.RightHand;
            var device=UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if(device.isValid&&(!device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)||tracked))
            {
                bool hasButton=device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton,out bool pressed);
                bool hasAxis=device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger,out float trigger);
                if(hasButton||hasAxis)return pressed||trigger>0.65f;
            }
            return selectedController!=OVRInput.Controller.None&&OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger,selectedController)>0.65f;
        }
        void UpdateControllerActuator()
        {
            bool pressed=ControllerPressed();
            if(waitForActuatorRelease){if(!pressed)waitForActuatorRelease=false;return;}
            if(pressed||!awaitingActuation)SetActuator(pressed);
        }
        void SetClampPickable(bool enabled)
        {Clamp.grabbable.enabled=enabled;var controller=Clamp.GetComponent<Oculus.Interaction.GrabInteractable>();if(controller)controller.enabled=enabled;var hand=Clamp.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>();if(hand)hand.enabled=enabled;}
        public void Tick(float dt,bool active,bool showGhost)
        {
            ghost.SetActive(active&&showGhost&&!JawClosed);
            returnGhost.SetActive(active&&owner.guidance&&State==DclClampState.RecapturedOpen&&!owner.Stopped);
            if(!active||dt<=0||owner.Stopped||owner.Paused)return;
            // Recover a released assembly as one operation, before coupling/placement can run.
            bool mounted=State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen;
            bool dropped=mounted?!AnyHeld&&(OutsideRecoveryArea(Applier)||OutsideRecoveryArea(Clamp)):
                (!Applier.IsHeld&&OutsideRecoveryArea(Applier)||State==DclClampState.Tray&&!Clamp.IsHeld&&OutsideRecoveryArea(Clamp));
            if(dropped)
            {Recover();owner.Recorder.Log(owner.Phase,"clamp_tools_recovered","outside operative area");}
            if(returnClearanceRequired&&!TouchesReturnGhost())returnClearanceRequired=false;
            if(State==DclClampState.Tray||State==DclClampState.ClosedOnPedicle)
            {
                bool touching=TouchesApplier();if(!touching&&!contactArmed&&!TouchesApplier(RearmClearance))contactArmed=true;
                else if(touching&&contactArmed&&CanAttach)MountClamp(true);
            }
            if(Applier.IsHeld!=wasApplierHeld){owner.Recorder.Log(owner.Phase,(Applier.IsHeld?"applier_grab_":"applier_release_")+(Applier.IsHeld?Applier.InputKind:lastInput));wasApplierHeld=Applier.IsHeld;}
            if(Applier.IsHeld)
            {
                if(previousOwner!=Applier.LastPointerId||lastInput!=Applier.InputKind||(Applier.InputKind=="controller"&&selectedController==OVRInput.Controller.None))
                {
                    owner.Recorder.Log(owner.Phase,"applier_input_handover");
                    SelectController();
                }
                previousOwner=Applier.LastPointerId;lastInput=Applier.InputKind;
            }
            if(Applier.InputKind=="controller")
            {
                // Auto-loading stays attached with no trigger input. A deliberate
                // press followed by release closes the jaws for placement/return.
                UpdateControllerActuator();
            }
            else if(!Applier.IsHeld&&squeeze&&!awaitingActuation){handSqueeze=false;SetActuator(false);}
            else if(Applier.IsHeld&&squeeze&&(State==DclClampState.Tray||JawClosed))SetActuator(true);
            if(State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen)
            {
                var p=Candidate;Clamp.transform.SetPositionAndRotation(p.position,p.rotation);
                if(State==DclClampState.RecapturedOpen&&!TouchesVesselGhost())recaptureLeftGhost=true;
                TryMountedPlacement(false);
            }
            float closedTime=equipment?Mathf.Max(0,dt-(1-closure)*equipment.clampAnimationSeconds):dt;
            if(equipment){closure=Mathf.MoveTowards(closure,closureTarget,dt/Mathf.Max(.05f,equipment.clampAnimationSeconds));equipment.SetClosure(closure);if(State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen)UpdateMountedCollision();}
            else{float jaw=squeeze&&(State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen)?profile.clampJawOpening*0.5f:0.006f;upper.localPosition=new Vector3(closedUpper.x,jaw,closedUpper.z);lower.localPosition=new Vector3(closedLower.x,-jaw,closedLower.z);}
            if(Closed)
            {
                OcclusionSeconds+=closedTime;
                bool clear=Vector3.Distance(coupler.position,Clamp.transform.TransformPoint(mountOffset))>0.05f;
                detachStable=clear?detachStable+closedTime:0;if(detachStable>=0.25f&&!withdrawn){withdrawn=true;owner.Recorder.Log(owner.Phase,"applier_withdrawn");}
            }
            else detachStable=0;
            if(State==DclClampState.Tray&&!Clamp.IsHeld)
            {var p=Tray.InverseTransformPoint(Clamp.transform.position);returned=Mathf.Abs(p.x)<0.12f&&Mathf.Abs(p.z)<0.14f&&p.y>0&&p.y<0.10f;clampBody.isKinematic=returned;clampBody.useGravity=!returned;}
        }
        public void Reset()
        {
            squeeze=handSqueeze=returned=withdrawn=wasApplierHeld=false;detachStable=0;State=DclClampState.Tray;RejectedApplications=0;PositionErrorMm=AngleError=Quality=OcclusionSeconds=0;Feedback="clamp_load";
            awaitingActuation=recaptureLeftGhost=waitForActuatorRelease=returnClearanceRequired=false;contactArmed=true;
            Clamp.transform.SetParent(frame,true);clampBody.isKinematic=true;clampBody.useGravity=false;SetClampColliders(true);SetClampPickable(true);selectedController=OVRInput.Controller.None;
            selectedInput=null;mountedCollision.SetActive(false);
            Applier.ResetItem();Clamp.ResetItem();closure=closureTarget=0;if(equipment)equipment.SetClosure(0);else{upper.localPosition=closedUpper;lower.localPosition=closedLower;}Applier.gameObject.SetActive(false);Clamp.gameObject.SetActive(false);ghost.SetActive(false);returnGhost.SetActive(false);
        }
        bool OutsideRecoveryArea(DclGrabItem item)
        {var local=frame.InverseTransformPoint(item.transform.position);return local.y<-RecoveryDepth||local.sqrMagnitude>RecoveryRadiusSquared;}
        static void ParkAtHome(DclGrabItem item)
        {
            if(item.IsHeld)return;
            item.Recover();var body=item.GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=true;
            // DclGrabItem.OnPointer wakes the body on the next real Meta select.
        }
        public void Recover()
        {
            bool mounted=State==DclClampState.MountedOpen||State==DclClampState.RecapturedOpen;
            if(mounted&&AnyHeld)return;
            if((mounted||State==DclClampState.Tray)&&!Clamp.IsHeld)
            {
                // Unparent before returning either body: a mounted clamp must never be
                // teleported as a child of an applier that is itself being restored.
                mountedCollision.SetActive(false);Clamp.transform.SetParent(frame,true);
                SetClampColliders(true);SetClampPickable(true);ParkAtHome(Clamp);clampBody.useGravity=false;
                State=DclClampState.Tray;returned=true;withdrawn=false;detachStable=0;
                squeeze=handSqueeze=awaitingActuation=recaptureLeftGhost=waitForActuatorRelease=false;
                returnClearanceRequired=true;contactArmed=false;closure=closureTarget=0;
                if(equipment)equipment.SetClosure(0);else{upper.localPosition=closedUpper;lower.localPosition=closedLower;}
                Feedback="clamp_returned";
            }
            // A clamp already on the vessel stays attached and keeps providing occlusion.
            if(!Applier.IsHeld)ParkAtHome(Applier);
        }
        public void Suspend(){if(suspended)return;suspended=true;applierActive=Applier&&Applier.gameObject.activeSelf;clampActive=Clamp&&Clamp.gameObject.activeSelf;if(Applier)Applier.gameObject.SetActive(false);if(Clamp)Clamp.gameObject.SetActive(false);}
        public void Resume(){if(!suspended)return;suspended=false;if(Applier)Applier.gameObject.SetActive(applierActive);if(Clamp)Clamp.gameObject.SetActive(clampActive);}
        public void Dispose(){if(ghostContact)UnityEngine.Object.Destroy(ghostContact.gameObject);if(returnContact)UnityEngine.Object.Destroy(returnContact.gameObject);if(ghost)UnityEngine.Object.Destroy(ghost);if(returnGhost)UnityEngine.Object.Destroy(returnGhost);if(Clamp)Clamp.Contact-=OnClampContact;if(equipment)equipment.Dispose();else{if(Clamp)UnityEngine.Object.Destroy(Clamp.gameObject);if(Applier)UnityEngine.Object.Destroy(Applier.gameObject);}}
    }
}

using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace Surgery
{
    /// <summary>Ray/poke adapter for saved Unity Buttons and Sliders. Creates no visual objects.</summary>
    public sealed class DclUiInput : MonoBehaviour
    {
        public EventSystem eventSystem;
        public LineRenderer[] pointers;
        [Header("Controller ray (world metres)")]
        [Min(0.001f)] public float rayWidth=0.005f;
        public Color rayIdle=new Color(0.12f,0.8f,1f,0.9f),rayHover=new Color(0.25f,1f,0.65f,1),rayPressed=new Color(1f,0.7f,0.12f,1);
        DclProcedureUi owner;
        OVRHand[] ovrHands;
        Hand[] hands;
        Controller[] controllers;
        OVRCameraRig rig;
        readonly Collider[] hits=new Collider[12];
        readonly RaycastHit[] rayHits=new RaycastHit[64];
        readonly bool[] pressedBefore=new bool[5],pokedBefore=new bool[2],handUsed=new bool[2];
        readonly GameObject[] hover=new GameObject[5],pressedTarget=new GameObject[5];
        PointerEventData[] data;
        bool ClinicalInput=>owner.Screen==DclUiScreen.Clinical&&!owner.reminder.activeSelf&&!owner.homeConfirm.activeSelf&&!owner.stopWarning.activeSelf;
        void Awake()
        {
            owner=GetComponent<DclProcedureUi>();hands=FindObjectsByType<Hand>(FindObjectsInactive.Include);ovrHands=FindObjectsByType<OVRHand>(FindObjectsInactive.Include);rig=FindAnyObjectByType<OVRCameraRig>();
            controllers=FindObjectsByType<Controller>(FindObjectsInactive.Include);
            var rayMaterial=Resources.Load<Material>("Dcl/Controller Ray");
            foreach(var line in pointers)
            {
                if(!line)continue;
                line.useWorldSpace=true;line.widthMultiplier=rayWidth;
                line.widthCurve=AnimationCurve.Linear(0,1,1,0.55f);
                line.numCapVertices=8;line.alignment=LineAlignment.View;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                if(owner.canvas){line.sortingLayerID=owner.canvas.sortingLayerID;line.sortingOrder=owner.canvas.sortingOrder+1;}
                if(rayMaterial)line.sharedMaterial=rayMaterial;
            }
            data=new PointerEventData[5];for(int i=0;i<5;i++)data[i]=new PointerEventData(eventSystem){pointerId=i,button=PointerEventData.InputButton.Left};
        }
        bool Allowed(Transform target)
        {
            if(owner.stopWarning.activeSelf)return target.IsChildOf(owner.stopWarning.transform);
            if(owner.homeConfirm.activeSelf)return target.IsChildOf(owner.homeConfirm.transform);
            if(owner.reminder.activeSelf)return target.IsChildOf(owner.reminder.transform);
            return target.IsChildOf(owner.screens[(int)owner.Screen].transform);
        }
        void Update()
        {
            foreach(var p in pointers)if(p)p.enabled=false;System.Array.Clear(handUsed,0,2);
            foreach(var hand in hands)
            {
                if(!hand||!hand.isActiveAndEnabled||!hand.IsTrackedDataValid)continue;int i=hand.Handedness==Handedness.Left?0:1;if(handUsed[i])continue;
                bool hasPointer=hand.GetPointerPose(out var pose);handUsed[i]=true;
                bool poking=false;
                if(hand.GetJointPose(HandJointId.HandIndexTip,out var tip))
                {
                    int count=Physics.OverlapSphereNonAlloc(tip.position,0.008f,hits,1<<5,QueryTriggerInteraction.Collide);
                    for(int j=0;j<count;j++)
                    {
                        var action=hits[j].GetComponent<DclUiAction>();var slider=hits[j].GetComponent<Slider>();
                        if((action||slider)&&Allowed(hits[j].transform)){poking=true;if(slider)Slide(slider,tip.position);else if(!pokedBefore[i])action.Press();break;}
                        var legacy=hits[j].GetComponent<DclUiButton>();if(legacy&&ClinicalInput){poking=true;if(!pokedBefore[i])legacy.Press();break;}
                    }
                }
                pokedBefore[i]=poking;
                if(poking)Clear(i);else if(hasPointer)Ray(i,new Ray(pose.position,pose.rotation*Vector3.forward),hand.GetFingerIsPinching(HandFinger.Index));else Clear(i);
            }
            int slot=0;foreach(var hand in ovrHands)
            {
                if(slot>=2)break;if(handUsed[slot]){slot++;continue;}
                if(hand&&hand.isActiveAndEnabled&&hand.IsTracked&&hand.IsPointerPoseValid&&!hand.IsSystemGestureInProgress)Ray(slot,new Ray(hand.PointerPose.position,hand.PointerPose.forward),hand.GetFingerIsPinching(OVRHand.HandFinger.Index));else Clear(slot);slot++;
            }
            ControllerRay(2,Handedness.Left,UnityEngine.XR.XRNode.LeftHand,rig?rig.leftControllerAnchor:null);
            ControllerRay(3,Handedness.Right,UnityEngine.XR.XRNode.RightHand,rig?rig.rightControllerAnchor:null);
#if UNITY_EDITOR
            if(Mouse.current!=null&&Camera.main)Ray(4,Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue()),Mouse.current.leftButton.isPressed);
            if(Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame&&ClinicalInput)owner.Scenario?.HandleAction(10);
#endif
        }
        void ControllerRay(int slot,Handedness side,UnityEngine.XR.XRNode node,Transform anchor)
        {
            foreach(var controller in controllers)
            {
                if(!controller||!controller.isActiveAndEnabled||controller.Handedness!=side||!controller.IsConnected||!controller.IsPoseValid)continue;
                if(!controller.TryGetPointerPose(out var pose))continue;
                Ray(slot,new Ray(pose.position,pose.rotation*Vector3.forward),controller.IsButtonUsageAnyActive(ControllerButtonUsage.TriggerButton));return;
            }
            // OpenXR fallback: do not require the legacy OVRInput connection flag.
            var device=UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if(anchor&&device.isValid&&(!device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)||tracked))
            {
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton,out bool pressed);
                if(device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger,out float trigger))pressed|=trigger>0.65f;
                Ray(slot,new Ray(anchor.position,anchor.forward),pressed);return;
            }
            Clear(slot);
        }
        GameObject RayTarget(Collider collider)
        {
            var action=collider.GetComponentInParent<DclUiAction>();
            if(action&&Allowed(action.transform))return action.gameObject;
            var slider=collider.GetComponentInParent<Slider>();
            if(slider&&Allowed(slider.transform))return slider.gameObject;
            var legacy=collider.GetComponentInParent<DclUiButton>();
            return legacy&&ClinicalInput?legacy.gameObject:null;
        }
        public void Ray(int i,Ray ray,bool pressed)
        {
            GameObject target=null;RaycastHit hit=default;
            int count=Physics.RaycastNonAlloc(ray,rayHits,5,1<<5,QueryTriggerInteraction.Collide);
            var candidates=count==rayHits.Length?Physics.RaycastAll(ray,5,1<<5,QueryTriggerInteraction.Collide):rayHits;
            if(candidates!=rayHits)count=candidates.Length;
            float nearest=float.PositiveInfinity;
            float surfaceDistance=float.PositiveInfinity;
            for(int j=0;j<count;j++)
            {
                var surface=candidates[j];
                if(surface.transform.IsChildOf(owner.transform)&&(Allowed(surface.transform)||surface.transform==owner.transform))
                    surfaceDistance=Mathf.Min(surfaceDistance,surface.distance);
                var candidate=RayTarget(candidates[j].collider);
                if(candidate&&candidates[j].distance<nearest){target=candidate;hit=candidates[j];nearest=hit.distance;}
            }
            // The canvas itself is a ray stop even where there is no clickable collider.
            if(owner.canvas&&owner.canvas.transform is RectTransform panel&&new Plane(panel.forward,panel.position).Raycast(ray,out float panelDistance)&&panelDistance>=0&&panelDistance<=5)
            {
                var local=panel.InverseTransformPoint(ray.GetPoint(panelDistance));
                if(panel.rect.Contains(new Vector2(local.x,local.y)))surfaceDistance=Mathf.Min(surfaceDistance,panelDistance);
            }
            surfaceDistance=Mathf.Min(surfaceDistance,nearest);
            bool touchingUi=!float.IsPositiveInfinity(surfaceDistance);
            if((touchingUi||i==2||i==3)&&i<pointers.Length&&pointers[i])
            {
                var line=pointers[i];line.enabled=true;
                var color=pressed?rayPressed:target?rayHover:rayIdle;
                line.startColor=color;line.endColor=new Color(color.r,color.g,color.b,touchingUi?1:0.6f);
                line.SetPosition(0,ray.origin+ray.direction*0.025f);line.SetPosition(1,ray.GetPoint(touchingUi?Mathf.Max(0,surfaceDistance-0.002f):3));
            }
            if(hover[i]!=target){if(hover[i])ExecuteEvents.Execute(hover[i],data[i],ExecuteEvents.pointerExitHandler);hover[i]=target;if(target)ExecuteEvents.Execute(target,data[i],ExecuteEvents.pointerEnterHandler);}
            if(pressed&&!pressedBefore[i]){pressedTarget[i]=target;if(target){ExecuteEvents.Execute(target,data[i],ExecuteEvents.pointerDownHandler);target.GetComponent<DclUiButton>()?.Press();}}
            if(pressed&&target){var slider=target.GetComponent<Slider>();if(slider&&slider.IsInteractable())Slide(slider,hit.point);}
            if(!pressed&&pressedBefore[i])
            {
                if(pressedTarget[i]){ExecuteEvents.Execute(pressedTarget[i],data[i],ExecuteEvents.pointerUpHandler);if(pressedTarget[i]==target&&target.GetComponent<DclUiAction>())target.GetComponent<DclUiAction>().Press();}
                pressedTarget[i]=null;
            }
            pressedBefore[i]=pressed;
        }
        static void Slide(Slider slider,Vector3 world)
        {var rect=slider.GetComponent<RectTransform>();var local=rect.InverseTransformPoint(world);slider.normalizedValue=Mathf.InverseLerp(rect.rect.xMin+18,rect.rect.xMax-18,local.x);}
        void Clear(int i){if(pressedTarget[i])ExecuteEvents.Execute(pressedTarget[i],data[i],ExecuteEvents.pointerUpHandler);if(hover[i])ExecuteEvents.Execute(hover[i],data[i],ExecuteEvents.pointerExitHandler);hover[i]=pressedTarget[i]=null;pressedBefore[i]=false;}
        void OnDisable(){if(data!=null)for(int i=0;i<5;i++)Clear(i);foreach(var p in pointers)if(p)p.enabled=false;}
    }
}

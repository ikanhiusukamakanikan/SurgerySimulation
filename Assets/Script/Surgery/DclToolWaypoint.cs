using UnityEngine;
using UnityEngine.UI;

namespace Surgery
{
    /// <summary>Non-interactive, stereo-aware UI marker for the current practice target.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class DclToolWaypoint : MonoBehaviour
    {
        public RawImage arrow;
        [Min(0.01f)] public float heightMetres=0.12f;
        [Min(0)] public float targetClearance=0.035f;
        [Min(0)] public float bobMetres=0.006f;
        [Min(0)] public float bobFrequency=1.2f;
        static readonly int Center=Shader.PropertyToID("_BillboardCenter");
        static readonly int Size=Shader.PropertyToID("_BillboardSize");
        Canvas canvas;
        Material material;
        DclScenarioController scenario;
        Transform target;
        public Transform Target=>target;
        public bool Visible=>canvas&&canvas.enabled;

        void Awake()
        {
            canvas=GetComponent<Canvas>();
            material=new Material(arrow.material){name="DCL Tool Waypoint (instance)"};
            arrow.material=material;
            arrow.raycastTarget=false;
            arrow.maskable=false;
            canvas.enabled=false;
        }
        public void Follow(DclScenarioController owner,Transform value)
        {scenario=owner;target=value;RefreshPose();}
        void OnEnable(){Application.onBeforeRender+=RefreshPose;}
        void OnDisable(){Application.onBeforeRender-=RefreshPose;if(canvas)canvas.enabled=false;}
        void LateUpdate(){RefreshPose();}
        void RefreshPose()
        {
            if(!canvas||!material)return;
            var camera=Camera.main;
            canvas.enabled=scenario&&scenario.isActiveAndEnabled&&scenario.mode==DclMode.Training
                &&scenario.guidance&&!scenario.Stopped&&!scenario.Paused&&target&&target.gameObject.activeInHierarchy
                &&scenario.View&&scenario.View.Screen==DclUiScreen.Clinical&&camera;
            if(!canvas.enabled)return;
            float width=heightMetres*arrow.texture.width/arrow.texture.height;
            float bob=Mathf.Sin(Time.unscaledTime*bobFrequency*Mathf.PI*2)*bobMetres;
            var center=target.position+Vector3.up*targetClearance+camera.transform.up*(heightMetres*0.5f+bob);
            // Keep CPU canvas bounds aligned too; the shader faces each eye independently.
            transform.SetPositionAndRotation(center,camera.transform.rotation);
            ((RectTransform)transform).sizeDelta=new Vector2(width,heightMetres);
            canvas.worldCamera=camera;
            material.SetVector(Center,new Vector4(center.x,center.y,center.z,1));
            material.SetVector(Size,new Vector4(width,heightMetres,0,0));
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}

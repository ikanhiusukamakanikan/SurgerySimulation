#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Surgery
{
    public static class DclWaypointPlayChecks
    {
        public static void Run(DclScenarioController scenario,Action<bool,string> check)
        {
            var marker=UnityEngine.Object.FindAnyObjectByType<DclToolWaypoint>();
            scenario.RefreshPresentation();
            check(marker&&marker.Visible&&marker.Target==scenario.scalpel.transform,"practice waypoint selects the scalpel");
            check(marker.arrow.texture&&UnityEditor.AssetDatabase.GetAssetPath(marker.arrow.texture)=="Assets/Assets/ArrowPointer.png","waypoint uses the supplied PNG");
            check(!marker.arrow.raycastTarget&&!marker.arrow.maskable&&!marker.GetComponent<Collider>()&&!marker.GetComponent<GraphicRaycaster>(),"waypoint cannot intercept UI or tool input");
            check(marker.arrow.material.shader.isSupported&&!UnityEditor.ShaderUtil.ShaderHasError(marker.arrow.material.shader),"waypoint shader compiles on the active graphics backend");
            check(marker.arrow.material.renderQueue==(int)UnityEngine.Rendering.RenderQueue.Transparent&&!marker.GetComponent<Canvas>().overrideSorting&&marker.GetComponent<Canvas>().sortingOrder==0,"waypoint uses normal transparency and canvas sorting");
            scenario.guidance=false;scenario.RefreshPresentation();check(!marker.Visible,"guidance toggle hides the waypoint");scenario.guidance=true;
            scenario.mode=DclMode.Assessment;scenario.RefreshPresentation();check(!marker.Visible,"assessment never shows the waypoint");scenario.mode=DclMode.Training;
            scenario.HandleAction(6);scenario.RefreshPresentation();check(!marker.Visible,"pause hides the waypoint");scenario.HandleAction(6);scenario.RefreshPresentation();
            check(marker.Visible,"resuming restores the waypoint");

            var phase=typeof(DclScenarioController).GetProperty("Phase");
            phase.SetValue(scenario,DclPhase.Evacuation);scenario.RefreshPresentation();check(marker.Target==scenario.Tools.Suction.transform,"evacuation points to suction");
            phase.SetValue(scenario,DclPhase.Packing);scenario.RefreshPresentation();check(marker.Target==scenario.Trauma.Packing.SupplyPoint,"packing points to the bandage supply");
            var step=typeof(DclHemorrhageProcedure).GetProperty("Step");var original=scenario.Trauma.Step;
            phase.SetValue(scenario,DclPhase.Pringle);step.SetValue(scenario.Trauma,DclPringleStep.LoadAndApply);scenario.RefreshPresentation();check(marker.Target==scenario.Trauma.Tool.Applier.transform,"Pringle points to the clamp applier");
            var vesselTarget=scenario.Trauma.Tool.VesselTarget;
            var vesselMarker=scenario.Access.Frame.Find("Clamp vessel waypoint").GetComponent<DclToolWaypoint>();
            bool ghostWasActive=vesselTarget.gameObject.activeSelf;
            try
            {
                vesselTarget.gameObject.SetActive(true);
                scenario.RefreshPresentation();
                check(scenario.Trauma.Tool.State==DclClampState.Tray&&marker.Target==scenario.Trauma.Tool.Applier.transform
                    &&vesselMarker.Visible&&vesselMarker.Target==vesselTarget,"Pringle marks both the applier and vessel before the clamp is mounted");
                vesselTarget.gameObject.SetActive(false);
                scenario.RefreshPresentation();
                check(!vesselMarker.Visible,"vessel waypoint hides with the clamp ghost");
            }
            finally {vesselTarget.gameObject.SetActive(ghostWasActive);}
            step.SetValue(scenario.Trauma,DclPringleStep.ResidualEvacuation);scenario.RefreshPresentation();check(marker.Target==scenario.Tools.Suction.transform,"final evacuation points to suction");
            step.SetValue(scenario.Trauma,original);phase.SetValue(scenario,DclPhase.Incision);scenario.RefreshPresentation();

            var camera=Camera.main;var pose=new Pose(camera.transform.position,camera.transform.rotation);
            float fov=camera.fieldOfView;int mask=camera.cullingMask;var clear=camera.clearFlags;var background=camera.backgroundColor;
            var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
            var host=new GameObject("Waypoint occlusion checks");
            var target=new GameObject("Waypoint check target");target.transform.SetParent(host.transform);target.transform.position=new Vector3(20,20,20);
            var test=UnityEngine.Object.Instantiate(Resources.Load<DclToolWaypoint>("Dcl/Tool Waypoint"),host.transform);test.gameObject.layer=30;test.bobMetres=0;test.targetClearance=0;
            var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.SetParent(host.transform);blocker.layer=30;
            var surface=new Material(Shader.Find("Universal Render Pipeline/Unlit"));surface.color=Color.green;blocker.GetComponent<Renderer>().sharedMaterial=surface;
            var panel=new GameObject("Opaque world UI occluder",typeof(RectTransform),typeof(Canvas),typeof(CanvasRenderer),typeof(RawImage));panel.transform.SetParent(host.transform);panel.layer=30;
            var canvas=panel.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.overrideSorting=true;canvas.sortingOrder=20;canvas.worldCamera=camera;
            panel.GetComponent<RawImage>().color=Color.magenta;((RectTransform)panel.transform).sizeDelta=Vector2.one;
            var rt=new RenderTexture(512,512,24);var pixels=new Texture2D(512,512,TextureFormat.RGBA32,false);
            try
            {
                camera.fieldOfView=35;camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.targetTexture=rt;
                var center=target.transform.position+Vector3.up*test.heightMetres*0.5f;
                for(int angle=0;angle<3;angle++)
                {
                    var rotation=Quaternion.Euler(angle*15,angle*65,0);
                    camera.transform.SetPositionAndRotation(center-rotation*Vector3.forward,rotation);
                    test.Follow(scenario,target.transform);
                    var facing=camera.transform.rotation;
                    blocker.transform.SetPositionAndRotation(camera.transform.position+camera.transform.forward*0.5f,facing);blocker.transform.localScale=new Vector3(0.5f,0.5f,0.04f);
                    panel.transform.SetPositionAndRotation(camera.transform.position+camera.transform.forward*0.4f,facing);
                    for(int occlusion=0;occlusion<4;occlusion++)
                    {
                        blocker.SetActive((occlusion&1)!=0);panel.SetActive((occlusion&2)!=0);Canvas.ForceUpdateCanvases();camera.Render();
                        RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,512,512),0,0);pixels.Apply();
                        Color pixel=pixels.GetPixel(256,256);int yellow=0;foreach(var p in pixels.GetPixels32())if(p.r>180&&p.g>140&&p.b<125)yellow++;
                        bool visible=pixel.r>.7f&&pixel.g>.55f&&pixel.b<.5f&&yellow>1000;
                        check(occlusion==0?visible:yellow==0,"billboard obeys mesh/UI occlusion at orbit "+angle+" with occlusion "+occlusion+"; center="+pixel+", yellow="+yellow);
                        if(occlusion==0||occlusion==3)File.WriteAllBytes("Library/dcl-waypoint-"+(occlusion==0?"visible-":"occluded-")+angle+".png",pixels.EncodeToPNG());
                    }
                    panel.SetActive(false);blocker.SetActive(true);
                    blocker.transform.position=camera.transform.position+camera.transform.forward*1.5f;
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,512,512),0,0);pixels.Apply();
                    var front=pixels.GetPixel(256,256);
                    check(front.r>.7f&&front.g>.55f&&front.b<.5f,"waypoint stays visible when the mesh is behind it at orbit "+angle);
                }
                target.SetActive(false);test.Follow(scenario,target.transform);check(!test.Visible,"inactive target hides the waypoint");
                target.SetActive(true);test.Follow(scenario,null);check(!test.Visible,"missing target hides the waypoint");
            }
            finally
            {
                camera.targetTexture=previousTarget;RenderTexture.active=previousActive;camera.fieldOfView=fov;camera.cullingMask=mask;camera.clearFlags=clear;camera.backgroundColor=background;camera.transform.SetPositionAndRotation(pose.position,pose.rotation);
                UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(surface);UnityEngine.Object.DestroyImmediate(pixels);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
                scenario.RefreshPresentation();
            }
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.HandGrab;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Small temporary, replaceable models. Owns only its runtime materials and meshes.</summary>
    public sealed class DclArt : IDisposable
    {
        readonly List<Material> owned=new List<Material>();
        readonly List<Mesh> meshes=new List<Mesh>();
        public Material skin,fascia,wall,metal,glove,blood,clot,tray,cyan,dark;
        public DclArt(Material assistantMaterial=null,float assistantOpacity=0.5f)
        {
            skin=Material("Skin",new Color(0.55f,0.32f,0.24f),0.28f);
            fascia=Material("Fascia",new Color(0.72f,0.62f,0.49f),0.35f);
            wall=Material("Wound wall",new Color(0.34f,0.055f,0.07f),0.65f);
            metal=Material("Surgical steel",new Color(0.56f,0.62f,0.65f),0.85f,0.65f);
            if(!assistantMaterial){var settings=Resources.Load<DclScenarioProfile>("Dcl/Default Scenario");if(settings)assistantMaterial=settings.assistantGloveMaterial;}
            glove=assistantMaterial?Own(new Material(assistantMaterial){name="DCL translucent assistant gloves"}):Material("Assistant gloves",new Color(0.63f,0.77f,0.76f),0.25f);
            var gloveTint=glove.GetColor("_BaseColor");gloveTint.a=Mathf.Clamp01(assistantOpacity);glove.SetColor("_BaseColor",gloveTint);
            if(glove.HasProperty("_Color"))glove.SetColor("_Color",gloveTint);
            glove.SetOverrideTag("RenderType","Transparent");glove.SetFloat("_Surface",1);glove.SetFloat("_Blend",0);
            glove.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);glove.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glove.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);glove.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            glove.SetFloat("_ZWrite",0);glove.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glove.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            glove.renderQueue=(int)RenderQueue.Transparent;glove.SetShaderPassEnabled("ShadowCaster",false);
            blood=Material("Pooled blood",new Color(0.22f,0.006f,0.012f),0.9f);
            clot=Material("Blood clot",new Color(0.105f,0.009f,0.015f),0.55f);
            tray=Material("Tray",new Color(0.12f,0.19f,0.21f),0.35f);
            cyan=Material("Guidance",new Color(0.05f,0.85f,0.8f),0.2f);
            dark=Material("Cavity",new Color(0.09f,0.018f,0.024f),0.45f);
        }
        public Material Material(string name,Color color,float smoothness=0.5f,float metallic=0)
        {
            var source=Resources.Load<Material>("Dcl/Surface");
            if(!source)throw new InvalidOperationException("Missing DCL surface material in Resources/Dcl.");
            var m=new Material(source){name="DCL "+name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smoothness);m.SetFloat("_Metallic",metallic);owned.Add(m);return m;
        }
        public Material Own(Material material){owned.Add(material);return material;}
        public static bool IsSkin(Material material)
        {
            if(!material)return false;
            return string.Equals(material.GetTag("DclTissue",false,""),"Skin",StringComparison.OrdinalIgnoreCase)
                ||material.name.StartsWith("Skin",StringComparison.OrdinalIgnoreCase)
                ||material.name.StartsWith("AbdominalSkin",StringComparison.OrdinalIgnoreCase);
        }
        /// <summary>Preserve baked PBR maps when an organ uses an access/fade shader.</summary>
        public static void CopySurface(Material source,Material destination)
        {
            if(IsSkin(source))destination.SetOverrideTag("DclTissue","Skin");
            foreach(string property in new[]{"_BaseColor","_Color"})
                if(source.HasProperty(property)&&destination.HasProperty(property))destination.SetColor(property,source.GetColor(property));
            foreach(string property in new[]{"_Smoothness","_Metallic","_BumpScale","_OcclusionStrength"})
                if(source.HasProperty(property)&&destination.HasProperty(property))destination.SetFloat(property,source.GetFloat(property));
            foreach(string property in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                if(source.HasProperty(property)&&destination.HasProperty(property))
                {
                    destination.SetTexture(property,source.GetTexture(property));
                    destination.SetTextureScale(property,source.GetTextureScale(property));
                    destination.SetTextureOffset(property,source.GetTextureOffset(property));
                }
            foreach(var pair in new[]{("_BumpMap","_UseNormalMap"),("_MetallicGlossMap","_UseMetallicGlossMap"),("_OcclusionMap","_UseOcclusionMap")})
                if(destination.HasProperty(pair.Item2))destination.SetFloat(pair.Item2,source.HasProperty(pair.Item1)&&source.GetTexture(pair.Item1)?1:0);
        }
        public Mesh Own(Mesh mesh){meshes.Add(mesh);return mesh;}
        public static GameObject Shape(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material,bool solid=false)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;
            var c=go.GetComponent<Collider>();if(!solid){c.enabled=false;UnityEngine.Object.Destroy(c);}return go;
        }
        public static Grabbable MakeGrabbable(GameObject go,float mass=0.1f)
        {
            var body=go.GetComponent<Rigidbody>();if(!body)body=go.AddComponent<Rigidbody>();
            body.mass=mass;body.useGravity=true;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.maxDepenetrationVelocity=1;body.solverIterations=12;body.solverVelocityIterations=4;
            foreach(var collider in go.GetComponentsInChildren<Collider>(true))if(!collider.isTrigger)collider.contactOffset=0.0005f;
            var grabbable=go.GetComponent<Grabbable>();if(!grabbable)grabbable=go.AddComponent<Grabbable>();
            var transformer=go.GetComponent<GrabFreePhysicsTransformer>();if(!transformer)transformer=go.AddComponent<GrabFreePhysicsTransformer>();transformer.InjectOptionalRigidbody(body);
            transformer.VelocityFactor=30;transformer.MaxLinearDelta=0.5f;transformer.AngularVelocityFactor=0.4f;transformer.MaxAngularDelta=4;
            grabbable.InjectOptionalTargetTransform(go.transform);
            grabbable.InjectOptionalOneGrabTransformer(transformer);grabbable.InjectOptionalTwoGrabTransformer(transformer);
            grabbable.InjectOptionalRigidbody(body);grabbable.InjectOptionalKinematicWhileSelected(false);grabbable.InjectOptionalThrowWhenUnselected(false);
            var hand=go.GetComponent<HandGrabInteractable>();if(!hand)hand=go.AddComponent<HandGrabInteractable>();hand.InjectRigidbody(body);hand.InjectSupportedGrabTypes(GrabTypeFlags.All);hand.InjectOptionalPointableElement(grabbable);
            var controller=go.GetComponent<GrabInteractable>();if(!controller)controller=go.AddComponent<GrabInteractable>();controller.InjectRigidbody(body);controller.InjectOptionalPointableElement(grabbable);controller.UseClosestPointAsGrabSource=true;
            HeldToolColliders.Install(go,grabbable);
            return grabbable;
        }
        public static void ResetBody(Transform target,Pose pose)
        {
            target.SetPositionAndRotation(pose.position,pose.rotation);var body=target.GetComponent<Rigidbody>();
            if(body){body.position=pose.position;body.rotation=pose.rotation;if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}}
        }
        public static void ReplaceVisual(Transform parent,GameObject prefab,Material material,Vector3 position,Vector3 scale)
        {
            if(!prefab)return;
            foreach(var r in parent.GetComponentsInChildren<MeshRenderer>(true))if(material==null||r.sharedMaterial==material)r.enabled=false;
            var replacement=UnityEngine.Object.Instantiate(prefab,parent,false);replacement.name=prefab.name+" (visual)";replacement.transform.localPosition=position;replacement.transform.localRotation=Quaternion.identity;replacement.transform.localScale=scale;
            foreach(var c in replacement.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var body in replacement.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.useGravity=false;}
        }
        public void Dispose(){foreach(var m in owned)if(m)UnityEngine.Object.Destroy(m);foreach(var m in meshes)if(m)UnityEngine.Object.Destroy(m);}
    }
}

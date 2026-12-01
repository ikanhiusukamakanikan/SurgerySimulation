using System;
using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Temporary wet blood tint on internal anatomy, driven by evacuation progress.</summary>
    public sealed class CavityBloodStaining : MonoBehaviour,IDisposable
    {
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor"),ColorId=Shader.PropertyToID("_Color"),Smoothness=Shader.PropertyToID("_Smoothness");
        sealed class Slot
        {
            public Material material;
            public readonly MaterialPropertyBlock original=new MaterialPropertyBlock(),working=new MaterialPropertyBlock();
            public Color baseColor,color;
            public float smoothness;
            public bool hasBaseColor,hasColor,hasSmoothness,applied;
        }
        sealed class Receiver
        {
            public MeshRenderer renderer;
            public readonly List<Material> materials=new List<Material>();
            public readonly List<Slot> slots=new List<Slot>();
        }
        readonly List<Receiver> receivers=new List<Receiver>();
        DclScenarioProfile settings;
        float remainingFraction=1,lastStrength=-1;
        bool visible,disposed;
        public float Strength {get;private set;}
        public int AppliedRendererCount {get;private set;}
        public float DecalOpacity=>EvaluateBloodiness(settings,remainingFraction);

        public void Configure(AbdominalAccessController access,DclScenarioProfile profile)
        {
            settings=profile;
            var seen=new HashSet<MeshRenderer>();
            var surfaces=access.BloodSurfaces.Count>0?access.BloodSurfaces:access.ProtectedOrgans;
            foreach(var collider in surfaces)
            {
                if(!collider)continue;var renderer=collider.GetComponent<MeshRenderer>();
                if(renderer&&seen.Add(renderer))receivers.Add(new Receiver{renderer=renderer});
            }
        }
        static float ClearanceProgress(DclScenarioProfile profile,float remaining)
        {
            float target=Mathf.Clamp(profile?profile.requiredDrainFraction:0.6f,0.01f,1);
            float progress=Mathf.Clamp01((1-remaining)/target);
            return progress*progress*(3-2*progress);
        }
        public static float EvaluateBloodiness(DclScenarioProfile profile,float remaining)
        {
            float initial=Mathf.Clamp01(profile?profile.initialOrganBloodiness:0.5f);
            float residual=Mathf.Clamp(profile?profile.residualOrganBloodiness:0.2f,0,initial);
            return Mathf.Lerp(initial,residual,ClearanceProgress(profile,remaining));
        }
        public void SetVisible(bool value){visible=value;lastStrength=-1;Tick(remainingFraction);}
        public void Tick(float remaining)
        {
            if(disposed)return;remainingFraction=remaining;
            Strength=visible?EvaluateBloodiness(settings,remaining):0;
            if(!visible||!isActiveAndEnabled||settings&&!settings.organBloodStaining){Restore();return;}
            bool changed=!Mathf.Approximately(lastStrength,Strength);lastStrength=Strength;AppliedRendererCount=0;
            var blood=settings?settings.organBloodTint:new Color(0.38f,0.006f,0.014f,1);
            float wetness=Mathf.Clamp01(settings?settings.bloodOrganSmoothness:0.94f);
            foreach(var receiver in receivers)
            {
                var renderer=receiver.renderer;if(!renderer)continue;
                renderer.GetSharedMaterials(receiver.materials);
                while(receiver.slots.Count>receiver.materials.Count)receiver.slots.RemoveAt(receiver.slots.Count-1);
                bool applied=false;
                for(int i=0;i<receiver.materials.Count;i++)
                {
                    var material=receiver.materials[i];
                    if(i==receiver.slots.Count)receiver.slots.Add(new Slot());
                    var slot=receiver.slots[i];bool recapture=slot.material!=material;
                    if(recapture)
                    {
                        Restore(renderer,slot,i);slot.material=material;
                        renderer.GetPropertyBlock(slot.original,i);renderer.GetPropertyBlock(slot.working,i);
                        // Preserve any renderer-wide overrides when adding a per-material block.
                        if(slot.working.isEmpty)renderer.GetPropertyBlock(slot.working);
                        slot.hasBaseColor=material&&material.HasProperty(BaseColor);slot.hasColor=material&&material.HasProperty(ColorId);
                        slot.hasSmoothness=material&&material.HasProperty(Smoothness);
                        if(slot.hasBaseColor)slot.baseColor=slot.working.HasColor(BaseColor)?slot.working.GetColor(BaseColor):material.GetColor(BaseColor);
                        if(slot.hasColor)slot.color=slot.working.HasColor(ColorId)?slot.working.GetColor(ColorId):material.GetColor(ColorId);
                        if(slot.hasSmoothness)slot.smoothness=slot.working.HasFloat(Smoothness)?slot.working.GetFloat(Smoothness):material.GetFloat(Smoothness);
                    }
                    if(!renderer.enabled||!renderer.gameObject.activeInHierarchy){Restore(renderer,slot,i);continue;}
                    if(!slot.hasBaseColor&&!slot.hasColor)continue;
                    if(changed||recapture||!slot.applied)
                    {
                        if(slot.hasBaseColor)slot.working.SetColor(BaseColor,Tint(slot.baseColor,blood,Strength));
                        if(slot.hasColor)slot.working.SetColor(ColorId,Tint(slot.color,blood,Strength));
                        if(slot.hasSmoothness)slot.working.SetFloat(Smoothness,Mathf.Lerp(slot.smoothness,Mathf.Max(slot.smoothness,wetness),Strength));
                        renderer.SetPropertyBlock(slot.working,i);slot.applied=true;
                    }
                    applied=true;
                }
                if(applied)AppliedRendererCount++;
            }
        }
        static Color Tint(Color original,Color blood,float amount)
        {var result=Color.Lerp(original,blood,amount);result.a=original.a;return result;}
        static void Restore(MeshRenderer renderer,Slot slot,int index)
        {if(!slot.applied)return;renderer.SetPropertyBlock(slot.original.isEmpty?null:slot.original,index);slot.applied=false;}
        void Restore()
        {
            AppliedRendererCount=0;lastStrength=-1;
            foreach(var receiver in receivers)
            {
                if(!receiver.renderer)continue;
                receiver.renderer.GetSharedMaterials(receiver.materials);
                for(int i=0;i<Mathf.Min(receiver.slots.Count,receiver.materials.Count);i++)Restore(receiver.renderer,receiver.slots[i],i);
            }
        }
        void OnEnable(){if(visible)Tick(remainingFraction);}
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();disposed=true;}
        public void Dispose()
        {
            if(disposed)return;Restore();disposed=true;
            if(Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);
        }
    }
}

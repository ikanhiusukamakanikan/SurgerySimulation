using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>Fades one anatomy renderer in place without changing shared assets or leaving invisible collision.</summary>
    public sealed class DclTissueFade : MonoBehaviour,IDisposable
    {
        MeshRenderer target;
        Material[] originals,copies;
        Collider[] colliders;
        bool[] colliderStates;
        bool rendererEnabled,started,suspended,disposed;
        float elapsed,duration;
        public float Visibility {get;private set;}=1;
        public bool Running=>started&&Visibility>0;
        public bool Started=>started;
        public void Configure(MeshRenderer renderer,DclArt art,float seconds)
        {
            target=renderer;duration=Mathf.Max(.1f,seconds);rendererEnabled=target.enabled;originals=target.sharedMaterials;copies=new Material[originals.Length];
            var template=Resources.Load<Material>("Dcl/Tissue Fade");if(!template)throw new InvalidOperationException("Missing Resources/Dcl/Tissue Fade material.");
            for(int i=0;i<originals.Length;i++)
            {
                var source=originals[i];var copy=art.Own(new Material(template){name=source.name+" (temporary exposure fade)"});
                if(source.HasProperty("_BaseColor"))copy.SetColor("_BaseColor",source.GetColor("_BaseColor"));
                if(source.HasProperty("_BaseMap")){copy.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));copy.SetTextureScale("_BaseMap",source.GetTextureScale("_BaseMap"));copy.SetTextureOffset("_BaseMap",source.GetTextureOffset("_BaseMap"));}
                foreach(string property in new[]{"_Smoothness","_Metallic"})if(source.HasProperty(property))copy.SetFloat(property,source.GetFloat(property));copies[i]=copy;
            }
            colliders=target.GetComponents<Collider>();colliderStates=new bool[colliders.Length];for(int i=0;i<colliders.Length;i++)colliderStates[i]=colliders[i].enabled;
        }
        public void Begin(){if(disposed||started)return;started=true;elapsed=0;Visibility=1;if(!suspended)target.sharedMaterials=copies;Apply();}
        public void Tick(float dt)
        {if(disposed||!started||suspended||dt<=0)return;elapsed=Mathf.Min(duration,elapsed+dt);Visibility=1-Mathf.SmoothStep(0,1,elapsed/duration);Apply();}
        public void Apply()
        {
            if(disposed||suspended||!started||!target)return;
            foreach(var material in copies)if(material)material.SetFloat("_DclTissueVisibility",Visibility);
            target.enabled=rendererEnabled&&Visibility>0;
            for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=Visibility>0&&colliderStates[i];
        }
        void Restore()
        {if(target){target.sharedMaterials=originals;target.enabled=rendererEnabled;}if(colliders!=null)for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=colliderStates[i];}
        public void Suspend(){suspended=true;Restore();}
        public void Resume(){suspended=false;if(started&&target)target.sharedMaterials=copies;Apply();}
        public void ResetFade(){started=suspended=false;elapsed=0;Visibility=1;Restore();}
        public void Dispose(){if(disposed)return;Restore();disposed=true;Destroy(this);}
        void OnDestroy(){if(!disposed)Restore();}
    }
}

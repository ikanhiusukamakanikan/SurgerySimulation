#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Surgery
{
    /// <summary>Exercise the authored bindings and temporary surgical shader copies.</summary>
    public static class DclBakedAnatomyPlayChecks
    {
        static readonly string[] Names={"Liver","Spleen","Kidney.l","Kidney.r","Stomach","Jejunum","Duodenum","Ascending colon","Transverse colon","Descending colon","Sigmoid colon","Greater omentum","Lesser omentum","Epigastric region.l","Epigastric region.r","Umbilical region.l","Umbilical region.r","Hypogastric region.l","Hypogastric region.r","Gallbladder","Pancreas"};
        public static void Run(DclScenarioController owner,Action<bool,string> check)
        {
            Directory.CreateDirectory("outputs/AnatomyBake/MainSceneBinding");
            DclProcedurePlayChecks.CaptureField("outputs/AnatomyBake/MainSceneBinding/closed-field.png",owner.Access.Frame);
            var canonical=AssetDatabase.LoadAssetAtPath<Material>("Assets/Assets/3D/Material/HumanModel/Baked/AbdominalSkin_Baked.mat");
            check(canonical&&canonical.name=="AbdominalSkin_Baked"&&DclArt.IsSkin(canonical),"filename-synchronized baked skin is recognized");
            check(canonical.GetTag("DclTissue",false,"")=="Skin","baked skin stores explicit tissue classification");
            var renamed=new Material(canonical);renamed.SetOverrideTag("DclTissue","");renamed.name="AbdominalSkin_Baked";
            check(DclArt.IsSkin(renamed),"filename fallback recognizes baked skin even without a custom tag");
            UnityEngine.Object.Destroy(renamed);
            int count=0;
            var filters=owner.cuttingSystem.humanModel.GetComponentsInChildren<MeshFilter>(true);
            foreach(string name in Names)
            {
                var filter=filters.Single(f=>f.name==name);var mesh=filter.sharedMesh;
                check(AssetDatabase.GetAssetPath(mesh)=="Assets/Assets/3D/Mesh/HumanModel/Baked/"+name+".asset",name+" uses persistent baked UV mesh");
                check(mesh.isReadable&&mesh.uv.Length==mesh.vertexCount&&mesh.tangents.Length==mesh.vertexCount,name+" readable UV and tangents");
                check(mesh.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),name+" finite geometry");
                var renderer=filter.GetComponent<MeshRenderer>();
                foreach(var material in renderer.sharedMaterials)Maps(material,check,name);
                var collider=filter.GetComponent<MeshCollider>();
                bool skin=renderer.sharedMaterials.Any(DclArt.IsSkin);
                // A wall entirely inside the surgical mask deliberately has no
                // collider; the fitted scored skin supplies that surface.
                check(collider&&(collider.sharedMesh||skin&&!collider.enabled),name+" retains collision or the intentionally masked wall");
                count++;
            }
            var skinMaterial=owner.Access.Skin.GetComponent<MeshRenderer>().sharedMaterial;
            check(skinMaterial.GetColor("_BaseColor")!=Color.white,"procedural incision patch keeps matching skin tint with its own UV layout");
            check(owner.Access.Skin.GetComponent<MeshRenderer>().enabled&&owner.Access.Opening==0,"operative skin is rendered before the incision opens");
            CheckSkinProjection(owner,check,filters);
            var fade=owner.Trauma.Anatomy.OmentumFade;
            fade.Begin();
            foreach(var material in filters.Single(f=>f.name=="Greater omentum").GetComponent<MeshRenderer>().sharedMaterials)
            {
                Maps(material,check,"fading omentum");
                check(material.HasProperty("_UseNormalMap")&&material.GetFloat("_UseNormalMap")==1,"fade preserves procedural bump normal");
            }
            fade.ResetFade();
            Directory.CreateDirectory("outputs/AnatomyBake/MainSceneBinding");
            DclProcedurePlayChecks.CaptureField("outputs/AnatomyBake/MainSceneBinding/closed-field.png",owner.Access.Frame);
            File.WriteAllText("outputs/AnatomyBake/MainSceneBinding/runtime-bindings.txt","PASS: "+count+" real MainScene anatomical meshes, skin access masks, organ fade, PBR maps, UV, tangents and collision.");
        }
        static void CheckSkinProjection(DclScenarioController owner,Action<bool,string> check,MeshFilter[] filters)
        {
            var baseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen/AbdominalSkin/AbdominalSkin_BaseColor.png");
            var samples=filters.Where(f=>{var r=f.GetComponent<MeshRenderer>();return r&&r.sharedMaterials.Any(m=>m&&m.HasProperty("_BaseMap")&&m.GetTexture("_BaseMap")==baseTexture);}).ToArray();
            check(samples.Length==6,"all six baked skin regions participate in surface recognition");
            var probes=samples.Select(f=>{var go=new GameObject("Skin projection check");go.transform.SetParent(f.transform,false);var c=go.AddComponent<MeshCollider>();c.sharedMesh=f.sharedMesh;return c;}).ToArray();
            Physics.SyncTransforms();int hits=0;
            try
            {
                foreach(float x in new[]{-.035f,.035f})foreach(float z in new[]{-.5f,0,.5f})
                {
                    float axial=z*owner.Access.HalfLength;var frame=owner.Access.Frame;
                    var ray=new Ray(frame.TransformPoint(new Vector3(x,.5f,axial)),-frame.up);
                    float nearest=float.PositiveInfinity;Vector3 point=Vector3.zero;
                    foreach(var collider in probes)if(collider.Raycast(ray,out var hit,1)&&hit.distance<nearest){nearest=hit.distance;point=hit.point;}
                    if(!float.IsFinite(nearest))continue;
                    hits++;float expected=frame.InverseTransformPoint(point).y;
                    check(Mathf.Abs(owner.Access.Height(x,axial)-expected)<.003f,"operative skin projection follows the baked abdomen surface at "+x+", "+z);
                }
                check(hits>=4,"projection regression samples hit the actual baked abdominal skin");
            }
            finally{foreach(var collider in probes)UnityEngine.Object.DestroyImmediate(collider.gameObject);}
        }
        static void Maps(Material material,Action<bool,string> check,string label)
        {
            foreach(string slot in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                check(material.HasProperty(slot)&&material.GetTexture(slot),label+" retains "+slot);
            foreach(string flag in new[]{"_UseNormalMap","_UseMetallicGlossMap","_UseOcclusionMap"})
                if(material.HasProperty(flag))check(material.GetFloat(flag)==1,label+" enables "+flag);
            check(!ShaderUtil.ShaderHasError(material.shader),label+" shader compiles");
        }
    }
}
#endif

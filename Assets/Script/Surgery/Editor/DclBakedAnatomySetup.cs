using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Surgery.Editor
{
    /// <summary>Bind baked UV copies without replacing anatomy transforms or landmarks.</summary>
    public static class DclBakedAnatomySetup
    {
        public const string MaterialRoot="Assets/Assets/3D/Material/HumanModel/Baked/";
        public const string TextureRoot="Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen/";
        static readonly string[] Keys={"Liver","Spleen","Kidneys","Stomach","SmallIntestine","LargeIntestine","Omentum","AbdominalSkin","Gallbladder","Pancreas"};
        public const string MeshRoot="Assets/Assets/3D/Mesh/HumanModel/Baked/";
        sealed class Plan {public MeshFilter target;public Mesh mesh;public Material material;public string key,path;public Bounds originalBounds;}
        [Serializable] sealed class AppliedEntry {public string source,set,mesh,material;public float centerError,sizeError;}
        [Serializable] sealed class AppliedReport {public int renderers;public bool saved;public List<AppliedEntry> entries=new List<AppliedEntry>();}
        [Serializable] sealed class MeshEntry
        {
            public string set,source,bakedMesh,originalMesh;
            public int bakedVertices,originalVertices;
            public Vector3 originalCenter,originalSize,bakedCenter,bakedSize;
            public float[] originalToPatient,bakedToRoot;
        }
        [Serializable] sealed class AuditReport
        {
            public int materials,textureSlots,renderers;
            public bool materialImportPassed;
            public List<MeshEntry> anatomy=new List<MeshEntry>();
        }
        public static void Audit()
        {
            var report=new AuditReport();
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
            var system=UnityEngine.Object.FindAnyObjectByType<SurgeryCuttingSystem>();
            if(!system||!system.humanModel)throw new InvalidOperationException("MainScene patient is missing.");
            var patient=system.humanModel;
            var originals=patient.GetComponentsInChildren<MeshFilter>(true);
            foreach(var key in Keys)
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+key+"_Baked.mat");
                Require(mat&&mat.shader&&mat.shader.name=="Universal Render Pipeline/Lit",key+" URP material");
                foreach(var slot in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                {
                    var texture=mat.GetTexture(slot) as Texture2D;
                    Require(texture&&texture.width==2048&&texture.height==2048,key+" "+slot);
                    var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
                    Require(importer&&(slot=="_BaseMap"?importer.sRGBTexture:!importer.sRGBTexture),key+" color space "+slot);
                    if(slot=="_BumpMap")Require(importer.textureType==TextureImporterType.NormalMap,key+" normal import");
                    report.textureSlots++;
                }
                Require(mat.IsKeywordEnabled("_NORMALMAP")&&mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP")&&mat.IsKeywordEnabled("_OCCLUSIONMAP"),key+" shader keywords");
                Require(mat.GetColor("_BaseColor")==Color.white&&Mathf.Approximately(mat.GetFloat("_Smoothness"),1),key+" untinted albedo and packed smoothness");
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(TextureRoot+key+"/"+key+"_BakeUV.fbx");
                Require(root,key+" mesh asset");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Require(renderer.sharedMaterials.Length>0&&renderer.sharedMaterials.All(m=>m==mat),key+" FBX material remap");
                    report.renderers++;
                }
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    int separator=filter.name.IndexOf("__",StringComparison.Ordinal);
                    // Unity can collapse a single exported mesh into the file root.
                    var source=separator>=0?filter.name.Substring(separator+2):key;
                    var original=originals.FirstOrDefault(f=>f.name==source);
                    Require(original&&original.sharedMesh,source+" original mesh");
                    var oldMatrix=patient.worldToLocalMatrix*original.transform.localToWorldMatrix;
                    var newMatrix=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                    var oldBounds=BoundsIn(original.sharedMesh.bounds,oldMatrix);
                    var newBounds=BoundsIn(filter.sharedMesh.bounds,newMatrix);
                    report.anatomy.Add(new MeshEntry{set=key,source=source,bakedMesh=filter.name,
                        originalMesh=AssetDatabase.GetAssetPath(original.sharedMesh),
                        bakedVertices=filter.sharedMesh.vertexCount,originalVertices=original.sharedMesh.vertexCount,
                        originalCenter=oldBounds.center,originalSize=oldBounds.size,
                        bakedCenter=newBounds.center,bakedSize=newBounds.size,
                        originalToPatient=Values(oldMatrix),bakedToRoot=Values(newMatrix)});
                }
                report.materials++;
            }
            report.materialImportPassed=true;
            Directory.CreateDirectory("outputs/AnatomyBake");
            File.WriteAllText("outputs/AnatomyBake/unity_material_audit.json",JsonUtility.ToJson(report,true));
            Debug.Log($"BAKED ANATOMY MATERIALS PASSED: {report.materials} materials, {report.textureSlots} texture slots, {report.renderers} renderers.");
        }
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException("Baked anatomy: "+message);}
        static float[] Values(Matrix4x4 matrix){var values=new float[16];for(int i=0;i<16;i++)values[i]=matrix[i];return values;}
        static Bounds BoundsIn(Bounds b,Matrix4x4 matrix)
        {
            var result=new Bounds(matrix.MultiplyPoint3x4(b.center),Vector3.zero);
            for(int i=0;i<8;i++)result.Encapsulate(matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            return result;
        }
        static Scene MainScene()
        {
            var scene=SceneManager.GetSceneByPath("Assets/Scenes/MainScene.unity");
            return scene.IsValid()&&scene.isLoaded?scene:EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity",OpenSceneMode.Additive);
        }
        static void Folder(string path)
        {
            var parts=path.TrimEnd('/').Split('/');string parent=parts[0];
            for(int i=1;i<parts.Length;i++){string child=parent+"/"+parts[i];if(!AssetDatabase.IsValidFolder(child))AssetDatabase.CreateFolder(parent,parts[i]);parent=child;}
        }
        public static void ApplyToMainScene()
        {
            Require(!EditorApplication.isPlaying,"leave Play Mode before binding scene assets");
            var scene=MainScene();
            var system=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SurgeryCuttingSystem>(true)).FirstOrDefault();
            Require(system&&system.humanModel,"MainScene patient");
            var patient=system.humanModel;
            var originals=patient.GetComponentsInChildren<MeshFilter>(true);
            var plans=new List<Plan>();
            // Preflight every pose before changing scene objects or writing mesh assets.
            foreach(string key in Keys)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+key+"_Baked.mat");
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(TextureRoot+key+"/"+key+"_BakeUV.fbx");
                Require(material&&asset,key+" baked assets");
                foreach(var source in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    int separator=source.name.IndexOf("__",StringComparison.Ordinal);
                    string name=separator>=0?source.name.Substring(separator+2):key;
                    var target=originals.SingleOrDefault(f=>f.name==name);
                    Require(target&&target.sharedMesh&&target.GetComponent<MeshRenderer>(),name+" existing renderer");
                    Require(source.sharedMesh.isReadable,name+" baked mesh Read/Write");
                    // FBX single-mesh roots carry their source pose and unit scale.
                    // Include that root instead of removing its transform.
                    var matrix=target.transform.worldToLocalMatrix*patient.localToWorldMatrix*source.transform.localToWorldMatrix;
                    var mesh=UnityEngine.Object.Instantiate(source.sharedMesh);mesh.name=name+" (baked UV)";
                    var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);mesh.vertices=vertices;
                    var normals=mesh.normals;var normalMatrix=matrix.inverse.transpose;
                    for(int i=0;i<normals.Length;i++)normals[i]=normalMatrix.MultiplyVector(normals[i]).normalized;mesh.normals=normals;
                    var tangents=mesh.tangents;float sign=matrix.determinant<0?-1:1;
                    for(int i=0;i<tangents.Length;i++)
                    {var t=Vector3.ProjectOnPlane(matrix.MultiplyVector(new Vector3(tangents[i].x,tangents[i].y,tangents[i].z)),normals[i]).normalized;tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w*sign);}
                    mesh.tangents=tangents;
                    if(sign<0)for(int sub=0;sub<mesh.subMeshCount;sub++){var triangles=mesh.GetTriangles(sub);for(int i=0;i<triangles.Length;i+=3){int swap=triangles[i];triangles[i]=triangles[i+1];triangles[i+1]=swap;}mesh.SetTriangles(triangles,sub);}
                    mesh.RecalculateBounds();
                    var oldBounds=BoundsIn(target.sharedMesh.bounds,target.transform.localToWorldMatrix);
                    var newBounds=BoundsIn(mesh.bounds,target.transform.localToWorldMatrix);
                    Require(Vector3.Distance(oldBounds.center,newBounds.center)<.0005f&&Vector3.Distance(oldBounds.size,newBounds.size)<.0015f,name+" geometry alignment; old="+oldBounds+", new="+newBounds);
                    Require(mesh.uv.Length==mesh.vertexCount&&mesh.tangents.Length==mesh.vertexCount,name+" baked UV and tangents");
                    plans.Add(new Plan{target=target,mesh=mesh,material=material,key=key,path=MeshRoot+name+".asset",originalBounds=oldBounds});
                }
            }
            Require(plans.Count==21,"all 21 anatomical meshes prepared");
            Folder(MeshRoot);Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Apply baked abdominal anatomy");
            var skin=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"AbdominalSkin_Baked.mat");
            Undo.RecordObject(skin,"Preserve skin tissue classification");skin.name="AbdominalSkin_Baked";skin.SetOverrideTag("DclTissue","Skin");EditorUtility.SetDirty(skin);
            var report=new AppliedReport();
            foreach(var plan in plans)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(plan.path);
                if(mesh){EditorUtility.CopySerialized(plan.mesh,mesh);UnityEngine.Object.DestroyImmediate(plan.mesh);EditorUtility.SetDirty(mesh);}
                else{mesh=plan.mesh;AssetDatabase.CreateAsset(mesh,plan.path);}
                var renderer=plan.target.GetComponent<MeshRenderer>();
                Undo.RecordObject(plan.target,"Apply baked UV mesh");Undo.RecordObject(renderer,"Apply organ material");
                plan.target.sharedMesh=mesh;renderer.sharedMaterials=Enumerable.Repeat(plan.material,mesh.subMeshCount).ToArray();
                foreach(var collider in plan.target.GetComponents<MeshCollider>())
                {Undo.RecordObject(collider,"Match baked anatomy collider");collider.sharedMesh=null;collider.sharedMesh=mesh;EditorUtility.SetDirty(collider);}
                EditorUtility.SetDirty(plan.target);EditorUtility.SetDirty(renderer);
                var bounds=BoundsIn(mesh.bounds,plan.target.transform.localToWorldMatrix);
                report.entries.Add(new AppliedEntry{source=plan.target.name,set=plan.key,mesh=plan.path,material=AssetDatabase.GetAssetPath(plan.material),centerError=Vector3.Distance(bounds.center,plan.originalBounds.center),sizeError=Vector3.Distance(bounds.size,plan.originalBounds.size)});
            }
            Undo.CollapseUndoOperations(group);AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);Require(EditorSceneManager.SaveScene(scene),"save MainScene");
            report.saved=true;report.renderers=plans.Count;
            Directory.CreateDirectory("outputs/AnatomyBake/MainSceneBinding");
            File.WriteAllText("outputs/AnatomyBake/MainSceneBinding/applied.json",JsonUtility.ToJson(report,true));
            Debug.Log("BAKED ANATOMY MAINSCENE APPLIED: "+plans.Count+" renderers; original transforms preserved.");
        }
        public static void AuditBatch()
        {try{Audit();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void RepairSkinClassification()
        {
            string path=MaterialRoot+"AbdominalSkin_Baked.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);Require(material,"baked abdominal skin material");
            Undo.RecordObject(material,"Repair baked skin classification");
            material.name="AbdominalSkin_Baked";material.SetOverrideTag("DclTissue","Skin");
            EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            material=AssetDatabase.LoadAssetAtPath<Material>(path);
            Require(DclArt.IsSkin(material)&&material.GetTag("DclTissue",false,"")=="Skin","skin classification survives material reimport");
            Debug.Log("BAKED SKIN CLASSIFICATION REPAIRED: stable tissue tag and filename-aware recognition.");
        }
    }
}

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Surgery.Editor
{
    public static class SurgerySetup
    {
        const string Folder="Assets/Script/Surgery/Profiles";
        public static void CreateDefaults(SurgeryCuttingSystem system)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)shader=Shader.Find("Standard");
            var interior=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Tissue Interior.mat");
            if(!interior)
            {
                interior=new Material(shader){name="Tissue Interior"};
                interior.color=new Color(0.34f,0.055f,0.065f,1);
                if(interior.HasProperty("_BaseColor"))interior.SetColor("_BaseColor",interior.color);
                if(interior.HasProperty("_Cull"))interior.SetFloat("_Cull",0);
                if(interior.HasProperty("_Smoothness"))interior.SetFloat("_Smoothness",0.3f);
                AssetDatabase.CreateAsset(interior,Folder+"/Tissue Interior.mat");
            }
            TissueProfile Profile(string name,float resistance,float indentation,float stiffness,float thickness)
            {
                string path=Folder+"/"+name+".asset";var p=AssetDatabase.LoadAssetAtPath<TissueProfile>(path);
                if(p)return p;
                p=ScriptableObject.CreateInstance<TissueProfile>();p.name=name;p.cutResistance=resistance;p.maximumIndentation=indentation;p.springStiffness=stiffness;p.damping=2*Mathf.Sqrt(stiffness);p.surfaceThickness=thickness;p.interiorMaterial=interior;
                if(name=="Vessels")p.bloodFlow=BloodFlow.AutomaticVessel;
                AssetDatabase.CreateAsset(p,path);return p;
            }
            system.defaultTissue=Profile("Visceral Tissue",0.45f,0.005f,90,0.002f);
            system.skin=Profile("Skin",0.5f,0.004f,110,0.0015f);
            system.muscle=Profile("Muscle",0.65f,0.003f,150,0.002f);
            system.bone=Profile("Bone - Uncuttable",1,0,1000,0);
            system.cartilage=Profile("Cartilage",0.9f,0.0005f,400,0.001f);
            system.vessel=Profile("Vessels",0.35f,0.002f,80,0.0005f);
            system.nerve=Profile("Nervous Tissue",0.4f,0.003f,75,0.001f);
            system.lymph=Profile("Lymphoid Tissue",0.4f,0.003f,90,0.001f);
            system.fascia=Profile("Fascia and Tendon",0.8f,0.001f,250,0.001f);
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Surgery/Prepare MainScene")]
        public static void PrepareMainScene()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Prepare the scene outside Play mode.");
            var scene=SceneManager.GetSceneByPath("Assets/Scenes/MainScene.unity");
            if(!scene.isLoaded)scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity",OpenSceneMode.Additive);
            GameObject human=null,scalpel=null,host=null;
            foreach(var root in scene.GetRootGameObjects()){if(root.name=="HumanModel")human=root;if(root.name=="Scalpel")scalpel=root;if(root.GetComponent<SurgeryCuttingSystem>())host=root;}
            if(!human||!scalpel)throw new System.InvalidOperationException("MainScene needs HumanModel and Scalpel.");
            if(!host){host=new GameObject("Surgery Cutting System");SceneManager.MoveGameObjectToScene(host,scene);Undo.RegisterCreatedObjectUndo(host,"Set up surgery cutting");}
            var system=host.GetComponent<SurgeryCuttingSystem>();if(!system)system=Undo.AddComponent<SurgeryCuttingSystem>(host);
            Undo.RecordObject(system,"Set up surgery cutting");system.humanModel=human.transform;CreateDefaults(system);
            var blood=host.GetComponent<SurgeryBloodSystem>();if(!blood)blood=Undo.AddComponent<SurgeryBloodSystem>(host);
            system.bloodEffects=blood;
            var importer=AssetImporter.GetAtPath("Assets/Assets/3D/FBX/HumanModel.fbx") as ModelImporter;
            if(importer&&!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            var cutter=scalpel.GetComponent<ScalpelCutter>();if(!cutter)cutter=Undo.AddComponent<ScalpelCutter>(scalpel);
            Undo.RecordObject(cutter,"Configure scalpel edge");cutter.cuttingSystem=system;cutter.grabbable=scalpel.GetComponent<Oculus.Interaction.Grabbable>();
            Transform Marker(string name,Vector3 local)
            {
                var existing=scalpel.transform.Find(name);if(existing)return existing;
                var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create blade marker");go.transform.SetParent(scalpel.transform,false);go.transform.localPosition=local;return go.transform;
            }
            // Calibrated to Assets/Assets/3D/FBX/Scalp.fbx (existing scale 7).
            cutter.bladeHeel=Marker("Blade Heel",ScalpelCutter.CalibratedHeel);
            cutter.bladeTip=Marker("Blade Tip",ScalpelCutter.CalibratedTip);
            cutter.bladeNormal=Vector3.forward;
            cutter.ConfigurePhysicsGrab();
            EditorUtility.SetDirty(system);EditorUtility.SetDirty(cutter);EditorSceneManager.MarkSceneDirty(scene);
            // Save only this scene. Other open scenes and their unsaved edits are untouched.
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=scalpel;
            Debug.Log("Surgery configured. Inspect the cyan blade edge gizmo; profiles are in "+Folder+". Defaults are gameplay values, not measured tissue data.");
        }
    }
}

using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Surgery.Editor
{
    public static class DclTraumaAssets
    {
        const string Folder="Assets/Resources/Dcl/";
        [MenuItem("Tools/Surgery/Prepare Phase 3 and 4 Assets")]
        public static void Prepare()
        {
            if(!AssetDatabase.IsValidFolder("Assets/Resources/Dcl"))throw new InvalidOperationException("Prepare DCL resources first.");
            var surface=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Surface.mat");
            Material Make(string name,Color color,float metallic=0)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");
                if(!material){material=new Material(surface);AssetDatabase.CreateAsset(material,Folder+name+".mat");}
                material.SetColor("_BaseColor",color);material.SetFloat("_Metallic",metallic);EditorUtility.SetDirty(material);return material;
            }
            var gauze=Make("Gauze",new Color(0.88f,0.88f,0.78f));var steel=Make("Bulldog Steel",new Color(0.6f,0.66f,0.7f),0.75f);
            var marker=Make("Pad Marker",new Color(0.1f,0.26f,0.46f));
            if(!AssetDatabase.LoadAssetAtPath<Material>(Folder+"Ghost.mat"))
            {var shader=Shader.Find("Surgery/DCL Ghost");if(!shader)throw new InvalidOperationException("Import DclGhost.shader first.");var ghost=new Material(shader){enableInstancing=true};AssetDatabase.CreateAsset(ghost,Folder+"Ghost.mat");}
            void Save(string name,Action<Transform> build)
            {
                if(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".prefab"))return;
                var go=new GameObject(name);try{build(go.transform);PrefabUtility.SaveAsPrefabAsset(go,Folder+name+".prefab");}finally{Object.DestroyImmediate(go);}
            }
            void Shape(Transform root,string name,PrimitiveType primitive,Vector3 point,Vector3 scale,Material material,Vector3 rotation=default)
            {var go=GameObject.CreatePrimitive(primitive);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=point;go.transform.localScale=scale;go.transform.localEulerAngles=rotation;go.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(go.GetComponent<Collider>());}
            Save("Laparotomy Pad",root=>
            {
                Shape(root,"Folded laparotomy pad",PrimitiveType.Cube,Vector3.zero,new Vector3(0.058f,0.012f,0.043f),gauze);
                for(int i=0;i<7;i++)Shape(root,"Fold ridge",PrimitiveType.Cube,new Vector3(0,0.0065f,-0.018f+i*0.006f),new Vector3(0.057f,0.0014f,0.002f),gauze);
                Shape(root,"Radiopaque marker representation",PrimitiveType.Cube,new Vector3(-0.019f,0.0075f,0),new Vector3(0.0025f,0.001f,0.04f),marker);
            });
            Save("Bulldog Clamp",root=>
            {
                Shape(root,"UpperJaw",PrimitiveType.Cube,new Vector3(0,0.006f,0),new Vector3(0.065f,0.004f,0.009f),steel);
                Shape(root,"LowerJaw",PrimitiveType.Cube,new Vector3(0,-0.006f,0),new Vector3(0.065f,0.004f,0.009f),steel);
                Shape(root,"Spring body",PrimitiveType.Cylinder,new Vector3(-0.038f,0,0),new Vector3(0.023f,0.004f,0.023f),steel,new Vector3(90,0,0));
                Shape(root,"Applier coupling",PrimitiveType.Cube,new Vector3(-0.035f,0,0),new Vector3(0.014f,0.011f,0.015f),steel);
            });
            Save("Bulldog Applier",root=>
            {
                Shape(root,"Grip",PrimitiveType.Capsule,Vector3.zero,new Vector3(0.026f,0.055f,0.026f),marker,new Vector3(90,0,0));
                Shape(root,"Shaft",PrimitiveType.Cylinder,new Vector3(0,0,0.17f),new Vector3(0.007f,0.15f,0.007f),steel,new Vector3(90,0,0));
                Shape(root,"Articulated coupling",PrimitiveType.Cube,new Vector3(0,0,0.32f),new Vector3(0.016f,0.016f,0.02f),steel,new Vector3(-65,0,0));
                Shape(root,"Lever",PrimitiveType.Cube,new Vector3(0.034f,0,0),new Vector3(0.018f,0.014f,0.045f),marker);
            });
            foreach(string side in new[]{"Left","Right"})Save("Assistant "+side,root=>
            {
                string suffix=side=="Left"?"L":"R";
                var model=AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Meshes/HandTracking/OculusHand_"+suffix+".fbx");
                if(!model)throw new InvalidOperationException("Meta XR hand mesh missing: "+suffix);
                var hand=(GameObject)PrefabUtility.InstantiatePrefab(model);hand.transform.SetParent(root,false);hand.transform.localScale=Vector3.one*0.72f;
                foreach(var r in hand.GetComponentsInChildren<Renderer>(true))r.sharedMaterial=gauze;
            });
            AssetDatabase.SaveAssets();Debug.Log("DCL phase 3/4 placeholder prefabs and XR assistant hand visuals prepared.");
        }
        public static void PrepareBatch(){try{Prepare();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}

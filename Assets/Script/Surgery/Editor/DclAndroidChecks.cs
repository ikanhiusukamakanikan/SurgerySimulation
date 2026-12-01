using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;
using UnityEngine.Rendering;
namespace Surgery.Editor
{
    public static class DclAndroidChecks
    {
        // Compile the shipped scripts and authored assets; this does not produce an APK.
        [MenuItem("Tools/Surgery/Check DCL Android Scripts and Assets")]
        public static void Run()
        {
            var apis=PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            bool automatic=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            try
            {
                DclUiChecks.CheckAssets();
                string output="Library/DclUiWork/Android";Directory.CreateDirectory(output);
                var result=PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings{target=BuildTarget.Android,group=BuildTargetGroup.Android,options=ScriptCompilationOptions.None},output+"/Scripts");
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception("Android player assemblies did not compile.");
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.Vulkan,GraphicsDeviceType.OpenGLES3});
                var assets=Directory.GetFiles("Assets/Resources/Dcl","*",SearchOption.AllDirectories).Where(p=>p.EndsWith(".prefab")||p.EndsWith(".asset")||p.EndsWith(".mat")).Select(p=>p.Replace('\\','/')).ToList();
                assets.Add(DclUiChecks.PrefabPath);
                var manifest=BuildPipeline.BuildAssetBundles(output,new[]{new AssetBundleBuild{assetBundleName="dcl-ui-android",assetNames=assets.ToArray()}},BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.Android);
                if(!manifest)throw new Exception("Android UI/clinical asset and shader bundle failed.");
                File.WriteAllText("Library/dcl-ui-android-checks.txt","PASS: Android player assemblies and authored UI/clinical resource bundle compiled for Vulkan/OpenGLES3. Includes prefab, sprites, supplied font, mixer, bilingual book and question assets. No APK or headset performance/tracking validation.");
                Debug.Log("DCL AUTHORED UI ANDROID PASSED");
            }
            finally{PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,apis);PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,automatic);}
        }
        public static void RunBatch(){try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}

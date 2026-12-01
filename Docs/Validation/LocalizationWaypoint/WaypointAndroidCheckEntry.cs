// Copy into the isolated validation project's Assets/Editor to run; not shipped in the game.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class WaypointVariantAudit : IPreprocessShaders
{
    public int callbackOrder=>int.MaxValue;
    public static readonly Dictionary<ShaderCompilerPlatform,int> Variants=new Dictionary<ShaderCompilerPlatform,int>();
    public void OnProcessShader(Shader shader,ShaderSnippetData snippet,IList<ShaderCompilerData> data)
    {
        if(shader.name!="Surgery/Tool Waypoint Billboard")return;
        foreach(var variant in data){Variants.TryGetValue(variant.shaderCompilerPlatform,out int count);Variants[variant.shaderCompilerPlatform]=count+1;}
    }
}
public static class WaypointAndroidCheckEntry
{
    public static void Run()
    {
        var apis=PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool automatic=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        var previousPipeline=GraphicsSettings.defaultRenderPipeline;var previousQuality=QualitySettings.renderPipeline;
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var included=settings.FindProperty("m_AlwaysIncludedShaders");int count=included.arraySize;
        try
        {
            string output="Library/WaypointAndroid";Directory.CreateDirectory(output);
            var result=PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings{target=BuildTarget.Android,group=BuildTargetGroup.Android,options=ScriptCompilationOptions.None},output+"/Scripts");
            if(result.assemblies==null||result.assemblies.Count==0)throw new Exception("Android runtime assemblies did not compile.");
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.Vulkan,GraphicsDeviceType.OpenGLES3});
            var pipeline=AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Script/Surgery/DclToolWaypoint.shader");
            included.InsertArrayElementAtIndex(count);included.GetArrayElementAtIndex(count).objectReferenceValue=shader;settings.ApplyModifiedPropertiesWithoutUndo();
            WaypointVariantAudit.Variants.Clear();
            var assets=new[]{"Assets/Resources/Dcl/Tool Waypoint.prefab","Assets/Resources/Dcl/Tool Waypoint.mat","Assets/Script/Surgery/DclToolWaypoint.shader"};
            var manifest=BuildPipeline.BuildAssetBundles(output,new[]{new AssetBundleBuild{assetBundleName="tool-waypoint-android",assetNames=assets}},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.Android);
            if(!manifest)throw new Exception("Waypoint Android asset bundle did not build.");
            WaypointVariantAudit.Variants.TryGetValue(ShaderCompilerPlatform.Vulkan,out int vulkan);
            WaypointVariantAudit.Variants.TryGetValue(ShaderCompilerPlatform.GLES3x,out int gles);
            if(vulkan==0||gles==0)throw new Exception("Waypoint shader variants were stripped: Vulkan="+vulkan+", GLES3="+gles);
            foreach(var message in ShaderUtil.GetShaderMessages(shader))if(message.severity==ShaderCompilerMessageSeverity.Error)throw new Exception(message.message);
            File.WriteAllText("Library/dcl-waypoint-android-checks.txt","PASS: Android runtime assemblies compiled. Waypoint prefab, material, supplied ArrowPointer.png and shader bundle built for Vulkan and OpenGLES3. Shader variants retained and compiled: Vulkan="+vulkan+", OpenGLES3="+gles+". No APK or physical-headset validation.");
            Debug.Log("DCL WAYPOINT ANDROID PASSED: Vulkan="+vulkan+", GLES3="+gles);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);return;}
        finally
        {
            included.arraySize=count;settings.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline=previousPipeline;QualitySettings.renderPipeline=previousQuality;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,apis);PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,automatic);
        }
        EditorApplication.Exit(0);
    }
}

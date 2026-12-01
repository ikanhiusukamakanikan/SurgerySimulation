using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class PackingRevisionEntry
{
    public static void Run()
    {
        try
        {
            Surgery.Editor.DclTraumaGeometryChecks.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(renderer);
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            new GameObject("Blood and packing revision checks").AddComponent<PackingRevisionPlayChecks>();
            EditorApplication.EnterPlaymode();
        }
        catch(Exception e){Debug.LogException(e);System.IO.File.WriteAllText("Library/packing-revision-checks.txt","FAIL: "+e);EditorApplication.Exit(1);}
    }
}

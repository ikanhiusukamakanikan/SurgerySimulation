using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Surgery.Editor
{
    /// <summary>Small task-specific queue for the already-running Unity editor.</summary>
    [InitializeOnLoad]
    public static class DclBakedAnatomyQueue
    {
        const string RequestPath="Library/dcl-baked-anatomy-request.json";
        const string ResponsePath="outputs/AnatomyBake/MainSceneBinding/editor_response.json";
        [Serializable] sealed class Request {public string command;}
        [Serializable] sealed class Response {public string command,message;public bool success,playing,dirty;public string[] scenes;}
        static double next;
        static DclBakedAnatomyQueue(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(EditorApplication.timeSinceStartup<next||EditorApplication.isCompiling||EditorApplication.isUpdating||AssetDatabase.IsAssetImportWorkerProcess()||!File.Exists(RequestPath))return;
            next=EditorApplication.timeSinceStartup+1;
            var request=JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath));
            var response=new Response{command=request.command,playing=EditorApplication.isPlaying,scenes=Enumerable.Range(0,SceneManager.sceneCount).Select(i=>SceneManager.GetSceneAt(i).path).ToArray(),dirty=Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty)};
            File.Delete(RequestPath);
            try
            {
                switch(request.command)
                {
                    case "status":break;
                    case "refresh":
                        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                        UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                        break;
                    case "apply":DclBakedAnatomySetup.ApplyToMainScene();break;
                    case "repairSkin":DclBakedAnatomySetup.RepairSkinClassification();break;
                    case "checks":
                        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop the active simulation before running scene checks.");
                        DclSetup.RunFourPhaseChecks();
                        var checks=UnityEngine.Object.FindAnyObjectByType<DclProcedurePlayChecks>();if(checks)checks.bakedAnatomyChecks=true;
                        break;
                    default:throw new InvalidOperationException("Unknown baked anatomy operation.");
                }
                response.success=true;response.message="Completed "+request.command;
            }
            catch(Exception e){response.message=e.ToString();Debug.LogException(e);}
            Directory.CreateDirectory(Path.GetDirectoryName(ResponsePath));File.WriteAllText(ResponsePath,JsonUtility.ToJson(response,true));
        }
    }
}

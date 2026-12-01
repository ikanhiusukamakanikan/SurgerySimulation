using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class DclEquipmentChecks
    {
        [Serializable] sealed class SavedScenes{public SceneSetup[] scenes;}
        const string Restore="DclEquipmentChecks.Restore";
        static DclEquipmentChecks(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode&&!Application.isBatchMode){string saved=SessionState.GetString(Restore,"");if(saved.Length>0){SessionState.EraseString(Restore);EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<SavedScenes>(saved).scenes);}}};}
        [MenuItem("Tools/Surgery/Run Scene Equipment Checks")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)return;
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!Application.isBatchMode)SessionState.SetString(Restore,JsonUtility.ToJson(new SavedScenes{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");DclSceneEquipment equipment=null;Transform patient=null;ScalpelCutter scalpel=null;
                foreach(var root in scene.GetRootGameObjects())
                {
                    if(root.GetComponent<DclSceneEquipment>())equipment=root.GetComponent<DclSceneEquipment>();
                    if(root.name=="HumanModel")patient=root.transform;if(root.GetComponent<ScalpelCutter>())scalpel=root.GetComponent<ScalpelCutter>();
                    bool keep=root.name=="SurgicalTools"||root.name.Replace(" ","")=="SuctionMachine"||root.name=="HumanModel"||root.name=="surgerytable"||root.name=="OperationRoom"||root.name=="OperationBed"||root.name=="OP_Mitte"||root.name=="Reflection Probe"||root.name=="Light Probe Group";
                    root.SetActive(keep);
                }
                if(!equipment||!patient||!scalpel)throw new InvalidOperationException("MainScene needs scene equipment, patient and the original scalpel.");
                var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                if(!pipeline)throw new InvalidOperationException("Equipment previews require the project's Mobile_RPAsset.");
                UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                var host=new GameObject("Scene equipment regression checks").AddComponent<DclEquipmentPlayChecks>();host.equipment=equipment;host.patient=patient;host.originalScalpel=scalpel;
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);throw;}
        }
    }
}

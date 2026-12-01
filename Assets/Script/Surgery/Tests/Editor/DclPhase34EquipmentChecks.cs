using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class DclPhase34EquipmentChecks
    {
        [Serializable] sealed class SavedScenes{public SceneSetup[] scenes;}
        const string Restore="DclPhase34EquipmentChecks.Restore";
        static DclPhase34EquipmentChecks(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode&&!Application.isBatchMode){string saved=SessionState.GetString(Restore,"");if(saved.Length>0){SessionState.EraseString(Restore);EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<SavedScenes>(saved).scenes);}}};}
        [MenuItem("Tools/Surgery/Run Bandage Supply and New Clamp Checks")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)return;if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!Application.isBatchMode)SessionState.SetString(Restore,JsonUtility.ToJson(new SavedScenes{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");DclScenarioController owner=null;Transform patient=null;ScalpelCutter scalpel=null;
                foreach(var root in scene.GetRootGameObjects())
                {
                    if(root.GetComponent<DclScenarioController>())owner=root.GetComponent<DclScenarioController>();if(root.name=="HumanModel")patient=root.transform;if(root.GetComponent<ScalpelCutter>())scalpel=root.GetComponent<ScalpelCutter>();
                    bool keep=root.name=="HumanModel"||root.name=="SurgicalTools"||root.name=="Suction"||root.name=="SuctionMachine"||root.name=="BandageSpawnpoint"||root.name=="Clamp"||root.name=="ClampApplier"||root.name=="surgerytable"||root.name=="OperationRoom"||root.name=="OperationBed"||root.name=="OP_Mitte"||root.name=="Reflection Probe";root.SetActive(keep);
                }
                if(!owner||!patient||!scalpel||!owner.GetComponent<DclPhase34Equipment>())throw new InvalidOperationException("MainScene needs the new phase 3/4 equipment binding.");
                var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                var checks=new GameObject("Bandage supply and new clamp checks").AddComponent<DclPhase34EquipmentPlayChecks>();checks.owner=owner;checks.patient=patient;checks.scalpel=scalpel;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);throw;}
        }
    }
}

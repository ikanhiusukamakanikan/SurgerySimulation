using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class DclSetup
    {
        [Serializable] sealed class SavedScenes {public SceneSetup[] scenes;}
        const string Restore="DclChecks.Restore";
        static DclSetup(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode&&!Application.isBatchMode){var saved=SessionState.GetString(Restore,"");if(saved.Length>0){SessionState.EraseString(Restore);EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<SavedScenes>(saved).scenes);}}};}
        [MenuItem("Tools/Surgery/Configure DCL Phases 1 and 2")]
        public static void Configure()
        {
            if(EditorApplication.isPlaying)return;
            var system=UnityEngine.Object.FindAnyObjectByType<SurgeryCuttingSystem>();if(!system)throw new InvalidOperationException("Open MainScene and prepare surgery first.");
            var scenario=system.GetComponent<DclScenarioController>();if(!scenario)scenario=Undo.AddComponent<DclScenarioController>(system.gameObject);
            Undo.RecordObject(scenario,"Configure DCL");scenario.cuttingSystem=system;scenario.scalpel=UnityEngine.Object.FindAnyObjectByType<ScalpelCutter>();scenario.profile=Resources.Load<DclScenarioProfile>("Dcl/Default Scenario");
            EditorUtility.SetDirty(scenario);EditorSceneManager.MarkSceneDirty(scenario.gameObject.scene);Selection.activeGameObject=scenario.gameObject;
            Debug.Log("DCL configured. Enter Play and use the bilingual procedure panel. Profile defaults are in Resources/Dcl.");
        }
        [MenuItem("Tools/Surgery/Configure DCL Four Phases")]
        public static void ConfigureFourPhases()
        {DclTraumaAssets.Prepare();Configure();var scenario=UnityEngine.Object.FindAnyObjectByType<DclScenarioController>();if(scenario&&scenario.profile){Undo.RecordObject(scenario.profile,"Enable four-phase case");scenario.profile.includeHemorrhageControl=true;EditorUtility.SetDirty(scenario.profile);AssetDatabase.SaveAssets();}}
        [MenuItem("Tools/Surgery/Run DCL Phase Checks")]
        public static void RunChecks()=>RunSceneChecks(false);
        [MenuItem("Tools/Surgery/Run DCL Four Phase Checks")]
        public static void RunFourPhaseChecks()=>RunSceneChecks(true);
        [MenuItem("Tools/Surgery/Run DCL Safety and Stop Checks")]
        public static void RunSafetyChecks()=>RunSceneChecks(true,true);
        static void RunSceneChecks(bool fourPhase,bool penalties=false)
        {
            if(EditorApplication.isPlaying)return;
            if(!Application.isBatchMode)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                SessionState.SetString(Restore,JsonUtility.ToJson(new SavedScenes{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            }
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");DclScenarioController scenario=null;
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.GetComponent<DclScenarioController>())scenario=root.GetComponent<DclScenarioController>();
                else if(root.name!="HumanModel"&&root.name!="Scalpel"&&root.name!="SurgicalTools"&&root.name!="Suction"&&root.name!="BandageSpawnpoint"&&root.name!="Clamp"&&root.name!="ClampApplier"&&root.name.Replace(" ","")!="SuctionMachine"&&root.name!="surgerytable"&&!root.GetComponent<DclProcedureUi>())root.SetActive(false);
            }
            if(!scenario)throw new InvalidOperationException("Configure DCL in MainScene before running checks.");
            scenario.bypassUiForChecks=true;
            scenario.profile=UnityEngine.Object.Instantiate(scenario.profile);scenario.profile.includeHemorrhageControl=fourPhase;
            if(scenario.profile.penaltyProfile)scenario.profile.penaltyProfile=UnityEngine.Object.Instantiate(scenario.profile.penaltyProfile);
            var camera=new GameObject("DCL Check Camera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";
            camera.transform.position=new Vector3(-1.08f,2.75f,-0.40f);camera.transform.LookAt(new Vector3(0,1.98f,-0.52f));
            var c=camera.GetComponent<Camera>();c.nearClipPlane=0.01f;c.farClipPlane=20;c.fieldOfView=54;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(0.025f,0.04f,0.05f);
            var light=new GameObject("DCL Check Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.4f;light.transform.rotation=Quaternion.Euler(50,-30,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.gray*0.4f;
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");if(pipeline){GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;}
            var checks=new GameObject("DCL end to end checks").AddComponent<DclProcedurePlayChecks>();checks.scenario=scenario;checks.fullSequence=fourPhase;checks.penaltyChecks=penalties;EditorApplication.isPlaying=true;
        }
        public static void RunBatch()
        {
            try{SurgeryGeometryChecks.Run();BloodEffectCheckRunner.RunGeometry();DclGeometryChecks.Run();RunChecks();}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void RunAssessmentOnlyBatch()
        {try{RunSceneChecks(true);var checks=UnityEngine.Object.FindAnyObjectByType<DclProcedurePlayChecks>();if(checks)checks.assessmentOnly=true;}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        [MenuItem("Tools/Surgery/Run Assessment Procedure Checks")]
        public static void RunAssessmentBatch()
        {try{DclPenaltyPlayChecks.CoreChecks((v,m)=>{if(!v)throw new Exception(m);});RunSceneChecks(true,true);var checks=UnityEngine.Object.FindAnyObjectByType<DclProcedurePlayChecks>();if(checks)checks.assessmentChecks=true;}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void RunFourBatch()
        {try{SurgeryGeometryChecks.Run();DclGeometryChecks.Run();DclTraumaGeometryChecks.Run();RunFourPhaseChecks();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void RunSafetyBatch()
        {try{DclPenaltyPlayChecks.CoreChecks((value,message)=>{if(!value)throw new Exception(message);});RunSafetyChecks();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}

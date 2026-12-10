using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class DclUiChecks
    {
        [Serializable] sealed class SavedScenes{public SceneSetup[] scenes;}
        const string Restore="DclUiChecks.Restore";
        static DclUiChecks(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode&&!Application.isBatchMode){string saved=SessionState.GetString(Restore,"");if(saved.Length>0){SessionState.EraseString(Restore);EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<SavedScenes>(saved).scenes);}}};}
        public const string PrefabPath="Assets/UI/Dcl/Prefabs/DCL UI.prefab";
        [MenuItem("Tools/Surgery/Check Authored UI Assets")]
        public static void CheckAssets()
        {
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Assets/Font/PlusJakartaSans-VariableFont_wght SDF.asset");
            if(!font)throw new Exception("Missing supplied Plus Jakarta Sans font.");
            string chars=new string(Enumerable.Range(32,95).Select(n=>(char)n).ToArray())+"₂×·—–°•→";
            font.isMultiAtlasTexturesEnabled=true;var fontData=new SerializedObject(font);fontData.FindProperty("m_ClearDynamicDataOnBuild").boolValue=false;fontData.ApplyModifiedPropertiesWithoutUndo();
            string needed=new string(chars.Where(c=>!font.HasCharacter(c)).ToArray());
            if(needed.Length>0){font.TryAddCharacters(needed,out string missing);if(!string.IsNullOrEmpty(missing))throw new Exception("Supplied font is missing UI glyphs: "+missing);}
            EditorUtility.SetDirty(font);AssetDatabase.SaveAssets();
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view=root.GetComponent<DclProcedureUi>();if(!view||view.screens.Length!=8||view.topRows.Length!=4)throw new Exception("Incomplete authored UI panels/bar slots.");
                foreach(var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                    if(!button.GetComponent<DclButtonFeedback>())throw new Exception("Missing DOTween feedback: "+button.name);
                foreach(var line in root.GetComponent<DclUiInput>().pointers)
                    if(!line.useWorldSpace||line.widthMultiplier<0.004f||!line.sharedMaterial||line.sharedMaterial.shader.name!="Surgery/Controller Ray")throw new Exception("Controller ray needs its bright world-space material and width.");
                int count=0;foreach(var text in root.GetComponentsInChildren<TMP_Text>(true)){if(text.font!=font)throw new Exception("Wrong font on "+text.name);count++;}
                foreach(var action in root.GetComponentsInChildren<DclUiAction>(true))if(!action.button||!action.caption)throw new Exception("Unbound button: "+action.name);
                foreach(var image in root.GetComponentsInChildren<Image>(true))if(!image.sprite)throw new Exception("Missing replaceable template sprite: "+image.name);
                if(view.learningBook.pages.Length!=9||view.quizBank.questions.Length!=10)throw new Exception("Expected nine learning pages and ten quiz questions.");
                foreach(var question in view.quizBank.questions)if(!question||!question.Valid)throw new Exception("Invalid question asset.");
                foreach(var page in view.learningBook.pages)if(!page.illustration||string.IsNullOrEmpty(page.bodyId)||string.IsNullOrEmpty(page.bodyEn))throw new Exception("Incomplete bilingual lesson.");
                for(int i=0;i<3;i++){string channel=new[]{"MasterVolume","BgmVolume","SfxVolume"}[i];if(!view.audioSettings.mixer.GetFloat(channel,out _))throw new Exception("Missing exposed audio parameter: "+channel);}
                File.WriteAllText("Library/dcl-authored-ui-assets.txt","PASS: "+root.GetComponentsInChildren<Transform>(true).Length+" saved UI objects, "+count+" Plus Jakarta Sans labels, replaceable sprites, "+view.learningBook.pages.Length+" illustrated pages, "+view.quizBank.questions.Length+" valid questions and three mixer buses.");
                Debug.Log("DCL AUTHORED UI ASSETS PASSED");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        public static void RunImportBatch()
        {try{CheckAssets();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        [MenuItem("Tools/Surgery/Run Authored UI Flow Checks")]
        public static void RunFlow()
        {
            if(EditorApplication.isPlaying)return;
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            CheckAssets();
            if(!Application.isBatchMode)SessionState.SetString(Restore,JsonUtility.ToJson(new SavedScenes{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");DclScenarioController scenario=null;
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.GetComponent<DclScenarioController>())scenario=root.GetComponent<DclScenarioController>();
                else if(root.name!="HumanModel"&&root.name!="Scalpel"&&root.name!="SurgicalTools"&&root.name!="Suction"&&root.name!="BandageSpawnpoint"&&root.name!="Clamp"&&root.name!="ClampApplier"&&root.name.Replace(" ","")!="SuctionMachine"&&root.name!="surgerytable"&&!root.GetComponent<DclProcedureUi>())root.SetActive(false);
            }
            scenario.profile=UnityEngine.Object.Instantiate(scenario.profile);scenario.profile.penaltyProfile=UnityEngine.Object.Instantiate(scenario.profile.penaltyProfile);
            var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if(pipeline){UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;}
            var camera=new GameObject("UI Check Camera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";camera.transform.position=new Vector3(-1.08f,2.75f,-0.40f);camera.transform.LookAt(new Vector3(0,1.98f,-0.52f));
            camera.GetComponent<Camera>().nearClipPlane=0.01f;camera.GetComponent<Camera>().farClipPlane=30;camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;camera.GetComponent<Camera>().backgroundColor=new Color(.025f,.03f,.03f);
            var light=new GameObject("UI Check Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.transform.rotation=Quaternion.Euler(45,-30,0);
            var check=new GameObject("Authored UI checks").AddComponent<DclUiPlayChecks>();check.scenario=scenario;EditorApplication.isPlaying=true;
        }
        public static void RunFlowBatch(){try{RunFlow();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}

using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class DclContactRetractionChecks
    {
        const string CopyPath = "Assets/__ContactRetractionCheck.unity";
        const string Restore = "DclContactRetraction.CheckScene";
        const string RequestPath = "Library/dcl-contact-retraction-request.json";
        [Serializable] sealed class Request { public string command; }
        static DclContactRetractionChecks()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Restore, false)) return;
                EditorApplication.delayCall += Cleanup;
            };
        }
        static void Cleanup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var copy = SceneManager.GetSceneByPath(CopyPath);
            if (copy.IsValid()) EditorSceneManager.CloseScene(copy, true);
            AssetDatabase.DeleteAsset(CopyPath);
            SessionState.EraseBool(Restore);
        }
        static void Poll()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&SessionState.GetBool(Restore,false))Cleanup();
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath) || AssetDatabase.IsAssetImportWorkerProcess()) return;
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath)); File.Delete(RequestPath);
            try
            {
                switch (request.command)
                {
                    case "contacts": Run(false); break;
                    case "regression": Run(true); break;
                    case "breathing": Run(false,true); break;
                    case "stop": EditorApplication.isPlaying = false; break;
                    case "android": DclAndroidChecks.Run(); break;
                    case "compileAndroid":
                        string output="Library/ContactRetraction/Android";Directory.CreateDirectory(output);
                        var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(new UnityEditor.Build.Player.ScriptCompilationSettings{target=BuildTarget.Android,group=BuildTargetGroup.Android,options=UnityEditor.Build.Player.ScriptCompilationOptions.None},output);
                        if(result.assemblies==null||result.assemblies.Count==0)throw new Exception("Android scripts did not compile.");
                        Directory.CreateDirectory("Docs/Validation/ContactRetraction");File.WriteAllText("Docs/Validation/ContactRetraction/android-checks.txt","PASS: Android player scripts compiled, including contact retraction and Meta hand joint APIs. No APK or physical headset test.\n");break;
                    case "cleanup": Cleanup(); break;
                    case "status":
                        string status="";for(int i=0;i<SceneManager.sceneCount;i++){var scene=SceneManager.GetSceneAt(i);status+=scene.path+" dirty="+scene.isDirty+"\n";}
                        File.WriteAllText("Library/dcl-contact-retraction-state.txt",status+"playing="+EditorApplication.isPlaying+" restore="+SessionState.GetBool(Restore,false));break;
                    case "breathAudit":
                        var controller=UnityEngine.Object.FindAnyObjectByType<DclScenarioController>();
                        var patient=controller.cuttingSystem.humanModel;
                        var report=new System.Text.StringBuilder();
                        foreach(var filter in patient.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var renderer=filter.GetComponent<MeshRenderer>();if(!renderer||!filter.sharedMesh)continue;
                            bool skin=false;foreach(var mat in renderer.sharedMaterials)skin|=DclArt.IsSkin(mat);
                            string n=filter.name.ToLowerInvariant();
                            if(!skin&&!n.Contains("lobe of")&&n!="diaphragm"&&n!="body of sternum"&&n!="manubrium of sternum"&&!n.Contains("xiphoid")&&!n.Contains("suprasternal"))continue;
                            report.AppendLine(filter.name+" parent="+filter.transform.parent.name+" active="+filter.gameObject.activeInHierarchy+" renderer="+renderer.enabled+" vertices="+filter.sharedMesh.vertexCount+" readable="+filter.sharedMesh.isReadable+" bounds="+renderer.bounds+" static="+GameObjectUtility.GetStaticEditorFlags(filter.gameObject));
                        }
                        File.WriteAllText("Library/dcl-breathing-audit.txt",report.ToString());break;
                    default: throw new InvalidOperationException("Unknown contact retraction check command.");
                }
                File.WriteAllText("Library/dcl-contact-retraction-response.txt", "PASS: " + request.command);
            }
            catch (Exception e) { File.WriteAllText("Library/dcl-contact-retraction-response.txt", "FAIL: " + e); Debug.LogException(e); }
        }
        [MenuItem("Tools/Surgery/Check Contact Finger Retraction")]
        public static void RunContacts() => Run(false);
        [MenuItem("Tools/Surgery/Check Retraction Four Phase Regression")]
        public static void RunRegression() => Run(true);
        [MenuItem("Tools/Surgery/Check Patient Breathing")]
        public static void RunBreathing()=>Run(false,true);
        static void Run(bool regression,bool breathing=false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Finish the active Play Mode session before running checks.");
            var source = SceneManager.GetSceneByPath("Assets/Scenes/MainScene.unity");
            if (!source.IsValid() || !source.isLoaded) throw new InvalidOperationException("Open MainScene before running contact checks.");
            if (File.Exists(CopyPath)) throw new InvalidOperationException("A previous contact check copy still exists; inspect it before retrying.");
            // saveAsCopy preserves the user's unsaved scene and its dirty state.
            if (!EditorSceneManager.SaveScene(source, CopyPath, true)) throw new IOException("Could not create the isolated check scene.");
            var copy = EditorSceneManager.OpenScene(CopyPath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(copy);
            SessionState.SetBool(Restore, true);
            DclScenarioController scenario = null;
            foreach (var root in copy.GetRootGameObjects())
            {
                if (root.TryGetComponent<DclScenarioController>(out var controller)) scenario = controller;
                else if (root.name != "HumanModel" && root.name != "Cloth" && root.name != "Scalpel" && root.name != "SurgicalTools" && root.name != "Suction"
                    && root.name != "BandageSpawnpoint" && root.name != "Clamp" && root.name != "ClampApplier"
                    && root.name.Replace(" ", "") != "SuctionMachine" && root.name != "surgerytable" && !root.GetComponent<DclProcedureUi>()) root.SetActive(false);
            }
            if (!scenario) throw new InvalidOperationException("The copied scene has no DCL controller.");
            scenario.profile = UnityEngine.Object.Instantiate(scenario.profile);
            scenario.profile.includeHemorrhageControl = true;
            if (scenario.profile.penaltyProfile) scenario.profile.penaltyProfile = UnityEngine.Object.Instantiate(scenario.profile.penaltyProfile);
            var camera = new GameObject("Contact Check Camera", typeof(Camera), typeof(AudioListener)); camera.tag = "MainCamera";
            camera.transform.position = new Vector3(-1.08f, 2.75f, -.4f); camera.transform.LookAt(new Vector3(0, 1.98f, -.52f));
            var lens = camera.GetComponent<Camera>(); lens.nearClipPlane = .01f; lens.farClipPlane = 25; lens.fieldOfView = 54;
            lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = new Color(.025f, .04f, .05f);
            var light = new GameObject("Contact Check Light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.4f; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            var checks = new GameObject("Contact Retraction Checks").AddComponent<DclContactRetractionPlayChecks>(); checks.scenario = scenario; checks.regression = regression;checks.breathingOnly=breathing;
            if (regression) { var flow = checks.gameObject.AddComponent<DclProcedurePlayChecks>(); flow.scenario = scenario; flow.fullSequence = true; flow.penaltyChecks = true; }
            EditorApplication.isPlaying = true;
        }
    }
}

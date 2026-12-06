using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Surgery.Editor
{
    /// <summary>Editor-only authoring and preview. The player only updates saved objects and trace meshes.</summary>
    [InitializeOnLoad]
    public static class DclPatientMonitorSetup
    {
        public const string PrefabPath = "Assets/UI/Dcl/Prefabs/Patient Monitor.prefab";
        const string RequestPath = "Library/dcl-patient-monitor-request.json";
        const string ResponsePath = "Library/dcl-patient-monitor-response.json";
        const string Output = "Docs/Validation/PatientMonitor";
        static readonly Color Text = new Color(.96f, .95f, .94f);
        static readonly Color Muted = new Color(.64f, .64f, .62f);
        static readonly Color Card = new Color(.085f, .078f, .078f);
        static readonly Color Green = new Color(.53f, .89f, .56f);
        static readonly Color Cyan = new Color(.29f, .79f, .95f);
        static readonly Color Amber = new Color(1, .68f, .36f);
        static readonly Color Violet = new Color(.76f, .65f, .97f);
        static Sprite panel, bar;
        static TMP_FontAsset font;
        [Serializable] sealed class Request { public string command; }
        [Serializable] sealed class Response { public bool success; public string command, message; }
        static DclPatientMonitorSetup() { EditorApplication.update += Poll; }

        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || AssetDatabase.IsAssetImportWorkerProcess() || !File.Exists(RequestPath)) return;
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath));
            File.Delete(RequestPath);
            var response = new Response { command = request.command };
            try
            {
                switch (request.command)
                {
                    case "install": Install(); break;
                    case "preview": Preview(); break;
                    case "checks": CheckAssets(); break;
                    case "flow": DclUiChecks.RunFlow(); break;
                    case "stop": EditorApplication.isPlaying = false; break;
                    default: throw new InvalidOperationException("Unknown patient monitor command.");
                }
                response.success = true;
                response.message = "Completed " + request.command;
            }
            catch (Exception e) { response.message = e.ToString(); Debug.LogException(e); }
            File.WriteAllText(ResponsePath, JsonUtility.ToJson(response, true));
        }

        static void LoadArt()
        {
            panel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Dcl/Sprites/panel.png");
            bar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Dcl/Sprites/bar.png");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Assets/Font/PlusJakartaSans-VariableFont_wght SDF.asset");
            if (!panel || !bar || !font) throw new InvalidOperationException("Missing DCL panel sprite or Plus Jakarta Sans font.");
        }

        [MenuItem("Tools/Surgery/Install Patient Monitor UI")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Install the monitor outside Play Mode.");
            LoadArt();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Patient Monitor", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, preview);
                var view = Build(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!view) throw new InvalidOperationException("Monitor was not authored.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }

            var uiRoot = PrefabUtility.LoadPrefabContents(DclUiChecks.PrefabPath);
            try
            {
                var ui = uiRoot.GetComponent<DclProcedureUi>();
                var clinical = ui.screens[(int)DclUiScreen.Clinical].transform;
                var old = clinical.Find("Patient Monitor");
                if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), clinical);
                var rect = (RectTransform)instance.transform;
                rect.anchoredPosition3D = new Vector3(1204, 0, 0);
                rect.localRotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(uiRoot, DclUiChecks.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(uiRoot); }
            AssetDatabase.SaveAssets();
            CheckAssets();
            Preview();
            Debug.Log("Patient Monitor saved beside Clinical HUD for Practice and Assessment.");
        }

        static DclPatientMonitor Build(GameObject root)
        {
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1080, 800);
            root.layer = 5;
            Background(root, new Color(.213f, .2f, .188f));
            var view = root.AddComponent<DclPatientMonitor>();
            view.title = Label(root.transform, "Title", "Patient Monitor", -210, 338, 596, 62, 44, Text, true);
            var badge = Box(root.transform, "Monitoring state", 388, 340, 240, 44, Card);
            view.state = Label(badge, "State", "MONITORING", 0, 0, 220, 38, 20, new Color(.44f, .86f, .65f), true, TextAlignmentOptions.Center);
            view.patientIdentity = Label(root.transform, "Patient identity", "Henry Parker  ·  24 yr  ·  Male", -128, 282, 760, 36, 22, Muted);
            Box(root.transform, "Header divider", 0, 254, 1016, 1, new Color(1, 1, 1, .1f), true);

            view.ecg = TraceRow(root.transform, "ECG", "ECG  ·  LEAD II", 175, Green, DclMonitorWaveform.Signal.Ecg, 72, out _);
            view.pleth = TraceRow(root.transform, "Pleth", "SpO₂  ·  PLETH", 37, Cyan, DclMonitorWaveform.Signal.Pleth, 72, out _);
            view.respiratoryWave = TraceRow(root.transform, "Respiration", "RESPIRATION", -101, Amber, DclMonitorWaveform.Signal.Respiration, 22, out view.respirationLabel);
            view.heartRate = NumberCard(root.transform, "Heart Rate", "HR", "bpm", 175, "72", Green);
            view.saturation = NumberCard(root.transform, "Oxygen Saturation", "SpO₂", "%", 37, "98", Cyan);
            view.respiration = NumberCard(root.transform, "Respiratory Rate", "RR", "/min", -101, "22", Amber);

            var bp = Box(root.transform, "Blood Pressure", -266, -258, 484, 152, Card);
            Label(bp, "Label", "NIBP", -128, 46, 180, 30, 22, Text, true);
            Label(bp, "Unit", "mmHg", 160, 46, 110, 30, 18, Muted, false, TextAlignmentOptions.Right);
            view.bloodPressure = Label(bp, "Value", "120/80", -38, -1, 360, 70, 54, Violet, true);
            view.meanPressure = Label(bp, "Mean Pressure", "MAP  93  mmHg", -28, -49, 380, 30, 19, Muted);
            var temp = Box(root.transform, "Temperature", 118, -258, 252, 152, Card);
            view.temperatureLabel = Label(temp, "Label", "TEMPERATURE", 0, 46, 212, 30, 19, Text, true);
            view.temperature = Label(temp, "Value", "36.5", -22, -16, 170, 76, 50, Text, true);
            Label(temp, "Unit", "°C", 86, -28, 45, 34, 22, Muted);
            var co2 = Box(root.transform, "End Tidal CO2", 384, -258, 248, 152, Card);
            Label(co2, "Label", "EtCO₂", 0, 46, 208, 30, 22, Text, true);
            view.endTidalCo2 = Label(co2, "Value", "35", -40, -16, 120, 76, 54, Amber, true);
            Label(co2, "Unit", "mmHg", 63, -28, 83, 34, 18, Muted);
            view.context = Label(root.transform, "Simulation context", "SIMULATION  ·  Scenario values / illustrative waveforms", 0, -366, 1016, 30, 18, Muted);
            return view;
        }

        static DclMonitorWaveform TraceRow(Transform parent, string name, string caption, float y, Color color, DclMonitorWaveform.Signal type, float rate, out TMP_Text heading)
        {
            var card = Box(parent, name + " Waveform", -151, y, 714, 126, Card);
            heading = Label(card, "Label", caption, -60, 40, 554, 30, 20, color, true);
            var rect = Rect(card, "Trace", 0, -15, 666, 72);
            var trace = rect.gameObject.AddComponent<DclMonitorWaveform>();
            trace.signal = type; trace.rate = rate; trace.color = color; trace.raycastTarget = false;
            return trace;
        }

        static TMP_Text NumberCard(Transform parent, string name, string label, string unit, float y, string value, Color color)
        {
            var card = Box(parent, name, 365, y, 286, 126, Card);
            Label(card, "Label", label, -47, 38, 152, 32, 22, color, true);
            Label(card, "Unit", unit, 92, -27, 64, 30, 18, Muted, false, TextAlignmentOptions.Right);
            return Label(card, "Value", value, -33, -17, 180, 84, 66, color, true);
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static void Background(GameObject go, Color color, bool square = false)
        {
            var image = go.AddComponent<Image>(); image.sprite = square ? bar : panel;
            image.type = square ? Image.Type.Simple : Image.Type.Sliced; image.color = color; image.raycastTarget = false;
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float width, float height, Color color, bool square = false)
        {
            var rect = Rect(parent, name, x, y, width, height); Background(rect.gameObject, color, square); return rect;
        }

        static TMP_Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size, Color color, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = size; text.color = color;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = alignment; text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        [MenuItem("Tools/Surgery/Check Patient Monitor UI")]
        public static void CheckAssets()
        {
            var root = PrefabUtility.LoadPrefabContents(DclUiChecks.PrefabPath);
            try
            {
                var ui = root.GetComponent<DclProcedureUi>();
                var monitor = ui.screens[(int)DclUiScreen.Clinical].GetComponentInChildren<DclPatientMonitor>(true);
                if (!monitor || !monitor.heartRate || !monitor.saturation || !monitor.respiration || !monitor.bloodPressure || !monitor.meanPressure || !monitor.temperature || !monitor.endTidalCo2)
                    throw new InvalidOperationException("Monitor is missing saved clinical bindings.");
                if (monitor.GetComponentsInChildren<DclMonitorWaveform>(true).Length != 3) throw new InvalidOperationException("Expected ECG, pleth and respiration traces.");
                foreach (var graphic in monitor.GetComponentsInChildren<Graphic>(true))
                    if (graphic.raycastTarget) throw new InvalidOperationException("Monitor must not intercept procedure input.");
                if (!PrefabUtility.IsPartOfPrefabInstance(monitor)) throw new InvalidOperationException("Expected a reusable nested monitor prefab.");
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/asset-checks.txt", "PASS: saved nested monitor prefab, seven parameter bindings, three procedural traces, no input blockers.\n");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem("Tools/Surgery/Preview Patient Monitor UI")]
        public static void Preview()
        {
            LoadArt(); Directory.CreateDirectory(Output);
            var scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null; Texture2D pixels = null;
            var previous = RenderTexture.active;
            try
            {
                var canvasObject = new GameObject("Monitor preview canvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvasObject.transform.localScale = Vector3.one * .001f;
                var monitor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                monitor.transform.SetParent(canvasObject.transform, false);
                var cameraObject = new GameObject("Monitor preview camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.transform.position = new Vector3(0, 0, -2);
                camera.orthographic = true; camera.orthographicSize = .48f;
                camera.nearClipPlane = .01f; camera.farClipPlane = 10;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f, .03f, .03f);
                canvasObject.GetComponent<Canvas>().worldCamera = camera;
                target = new RenderTexture(1600, 1200, 24); camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                foreach (var label in monitor.GetComponentsInChildren<TMP_Text>()) label.ForceMeshUpdate();
                camera.Render(); RenderTexture.active = target;
                pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                File.WriteAllBytes(Output + "/monitor-preview.png", pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                if (target)
                {
                    foreach (var root in scene.GetRootGameObjects())
                        if (root.TryGetComponent<Camera>(out var camera)) camera.targetTexture = null;
                    target.Release(); UnityEngine.Object.DestroyImmediate(target);
                }
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

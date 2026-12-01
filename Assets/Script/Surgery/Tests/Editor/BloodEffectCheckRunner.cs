using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Surgery.Editor
{
    [InitializeOnLoad]
    public static class BloodEffectCheckRunner
    {
        const string RestoreKey = "Surgery.BloodChecks.RestoreScenes";
        [Serializable] sealed class SceneState { public SceneSetup[] scenes; }
        static BloodEffectCheckRunner() { EditorApplication.playModeStateChanged += RestoreScenes; }
        static void RestoreScenes(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || Application.isBatchMode) return;
            string saved = SessionState.GetString(RestoreKey, "");
            if (string.IsNullOrEmpty(saved)) return;
            SessionState.EraseString(RestoreKey);
            EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<SceneState>(saved).scenes);
        }
        static void Check(bool value, string message) { if (!value) throw new Exception("Blood geometry check failed: " + message); }
        [MenuItem("Tools/Surgery/Run Blood Geometry Checks")]
        public static void RunGeometry()
        {
            var g = new TissueGeometry { materialCount = 2, closed = false };
            for (int side = 0; side < 2; side++)
            {
                int start = g.vertices.Count; float x = side*0.1f;
                foreach (var point in new[] { new Vector3(x-0.04f,0,-0.04f), new Vector3(x-0.04f,0,0.04f), new Vector3(x+0.04f,0,-0.04f) })
                    g.vertices.Add(new TissueVertex { position = point, rest = point, normal = Vector3.up });
                g.triangles.Add(new TissueTriangle(start, start+1, start+2, side));
            }
            var volume = new BladeVolume { center = new Vector3(-0.02f,0,-0.02f), x = Vector3.right, y = Vector3.up, z = Vector3.forward,
                extents = Vector3.one*0.01f, bounds = new Bounds(new Vector3(-0.02f,0,-0.02f), Vector3.one*0.02f) };
            var hits = new List<CutSurface>(); var index = new TissueSpatialIndex(g, 0);
            var result = FiniteMeshCutter.Subtract(g,index,Matrix4x4.identity,volume,m=>true,2,0.001f,5000,5000,out _,hits);
            Check(result == CutResult.Changed && hits.Count > 0, "successful cut reports removed surfaces");
            foreach (var hit in hits) Check(hit.material == 0 && volume.Contains(hit.point) && hit.worldArea > 0, "only intersected material is reported at the wound");
            hits.Clear();
            result = FiniteMeshCutter.Subtract(g,index,Matrix4x4.identity,volume,m=>false,2,0.001f,5000,5000,out _,hits);
            Check(result == CutResult.Uncuttable && hits.Count == 0, "uncuttable transaction reports no wound");
            result = FiniteMeshCutter.Subtract(g,index,Matrix4x4.identity,volume,m=>true,2,0.001f,1,1,out _,hits);
            Check(result == CutResult.GeometryLimit && hits.Count == 0, "over-budget transaction reports no wound");
            var transform = Matrix4x4.TRS(new Vector3(1,2,3), Quaternion.Euler(12,35,18), Vector3.one*2);
            var transformed = volume; transformed.center = transform.MultiplyPoint3x4(volume.center);
            transformed.x = transform.MultiplyVector(volume.x).normalized; transformed.y = transform.MultiplyVector(volume.y).normalized;
            transformed.z = transform.MultiplyVector(volume.z).normalized; transformed.extents *= 2;
            transformed.bounds = new Bounds(transformed.center, Vector3.one*0.1f);
            result = FiniteMeshCutter.Subtract(g,index,transform,transformed,m=>true,2,0.001f,5000,5000,out _,hits);
            Check(result == CutResult.Changed && hits.Count > 0 && volume.Contains(hits[0].point), "feedback retains mesh-local anchors for transformed anatomy");
            Check(SurgeryBloodSystem.ResolveFlow(BloodFlow.AutomaticVessel,"Pulmonary artery","") == BloodFlow.Arterial, "pulmonary artery is arterial");
            Check(SurgeryBloodSystem.ResolveFlow(BloodFlow.AutomaticVessel,"Pulmonary vein","arterial object") == BloodFlow.Venous, "vein material wins over object name");
            Check(SurgeryBloodSystem.ResolveFlow(BloodFlow.AutomaticVessel,"Vessel","Aorta") == BloodFlow.Arterial, "generic vessel can use object identity");
            Check(SurgeryBloodSystem.ResolveFlow(BloodFlow.None,"Artery","") == BloodFlow.None, "explicit profile opt-out is respected");
            Check(SurgeryBloodSystem.ResolveFlow(BloodFlow.Oozing,"Artery","") == BloodFlow.Oozing, "custom tissue flow override is respected");
            File.WriteAllText("Library/surgery-blood-geometry-checks.txt", "PASS: transactional material reporting, transformed anchors and flow resolution.");
            Debug.Log("SURGERY BLOOD GEOMETRY CHECKS PASSED");
        }
        [MenuItem("Tools/Surgery/Run Blood Effect Checks")]
        public static void RunPlayChecks()
        {
            if (EditorApplication.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RunGeometry();
            if (!Application.isBatchMode)
                SessionState.SetString(RestoreKey, JsonUtility.ToJson(new SceneState { scenes = EditorSceneManager.GetSceneManagerSetup() }));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            new GameObject("Blood effect regression checks").AddComponent<BloodEffectPlayChecks>();
            EditorApplication.isPlaying = true;
        }
        public static void RunBatch()
        {
            try
            {
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
                if (pipeline) { GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline; }
                SurgeryGeometryChecks.Run(); RunPlayChecks();
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}

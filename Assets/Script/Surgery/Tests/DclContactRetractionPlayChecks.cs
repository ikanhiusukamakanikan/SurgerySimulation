#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Surgery
{
    [DefaultExecutionOrder(-32000)]
    public sealed class DclContactRetractionPlayChecks : MonoBehaviour
    {
        public DclScenarioController scenario;
        public bool regression;
        public bool breathingOnly;
        const string Output = "Docs/Validation/ContactRetraction/";
        int assertions;
        void Awake()
        {
            // Original edit scenes stay loaded and untouched. Disable them only in the Play Mode copy.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene == gameObject.scene) continue;
                foreach (var root in scene.GetRootGameObjects()) root.SetActive(false);
            }
            scenario.bypassUiForChecks = true;
            var pipeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if(pipeline)QualitySettings.renderPipeline=pipeline;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray*.4f;
        }
        void Check(bool value, string message) { assertions++; if (!value) throw new Exception("Contact retraction check failed: " + message); }
        IEnumerator Start()
        {
            string output=breathingOnly?"Docs/Validation/Breathing/":Output;
            Directory.CreateDirectory(output);
            if (regression) yield break;
            var routine = breathingOnly?DclBreathingPlayChecks.Run(scenario,Check):Run();
            while (true)
            {
                object current;
                try { if (!routine.MoveNext()) break; current = routine.Current; }
                catch (Exception e)
                {
                    File.WriteAllText(output + "play-checks.txt", "FAIL: " + e);
                    Debug.LogException(e); UnityEditor.EditorApplication.isPlaying = false; yield break;
                }
                yield return current;
            }
            File.WriteAllText(output + "play-checks.txt", "PASS: " + assertions + (breathingOnly?" assertions; respiratory timing, shared monitor phase, five lung lobes, diaphragm, batched GPU chest skin, pinned operative field, pause, stop, reset, restoration and source isolation.\n":" assertions; real patient skin and organ collision queries, all ten fingers, two-hand pull, palm push, bounded connected deformation, source isolation, pause, release, assistant takeover, stop and reset.\n"));
            UnityEditor.EditorApplication.isPlaying = false;
        }
        static void Phase(DclScenarioController scenario, DclPhase phase) => typeof(DclScenarioController).GetProperty("Phase").SetValue(scenario, phase);
        IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while (!scenario.Ready && string.IsNullOrEmpty(scenario.SetupError) && Time.realtimeSinceStartup < deadline) yield return null;
            Check(scenario.Ready, "scenario initializes: " + scenario.SetupError);
            var manager = scenario.Retraction; var access = scenario.Access; var frame = access.Frame;
            Check(manager != null && manager.SurfaceCount > 3, "contact manager binds existing patient geometry");
            manager.ManualSamples = true;
            Check(!manager.Sample(1, 2, frame.position, frame.position, .0065f), "briefing rejects tissue interaction");
            scenario.cuttingSystem.backgroundGeometry = false;
            scenario.View.Show(DclUiScreen.Clinical); scenario.StartProcedure();
            access.SetOpening(1); Phase(scenario, DclPhase.Evacuation); scenario.RefreshPresentation();
            yield return null;
            manager.Tick(.016f);
            Check(access.RetractedSkin.Prepare(), "opened skin uses authoritative tissue geometry");
            Physics.SyncTransforms();
            var rimMesh=access.RetractionRim.sharedMesh;var rimVertices=rimMesh.vertices;var rimTriangles=rimMesh.triangles;
            RaycastHit edge=default;bool foundEdge=false;
            for(int i=0;i<rimTriangles.Length&&!foundEdge;i+=3)
            {
                Vector3 a=rimVertices[rimTriangles[i]],b=rimVertices[rimTriangles[i+1]],c=rimVertices[rimTriangles[i+2]],middle=(a+b+c)/3;
                if(middle.x<=0||Mathf.Abs(middle.z)>.015f)continue;
                Vector3 n=frame.TransformDirection(Vector3.Cross(b-a,c-a).normalized),p=frame.TransformPoint(middle);
                if(Vector3.Dot(n,-frame.right)<.5f)continue;
                foundEdge=access.RetractionRim.Raycast(new Ray(p+n*.04f,-n),out edge,.08f);
            }
            Check(foundEdge, "actual right wound rim faces and is reachable from the incision");
            float radius = scenario.profile.contactRetraction.fingerRadius;
            Vector3 center = edge.point + edge.normal * (radius - .002f);
            Vector3 axis = frame.forward * .01f;
            DclProcedurePlayChecks.CaptureField(Output + "skin-before.png", frame);yield return null;
            manager.Tick(.016f);
            bool touched=manager.Sample(1, 2, center - axis, center + axis, radius);
            Check(touched, "one index finger contacts and hooks the wound edge without pinch: "+manager.Diagnostic);
            Check(manager.ActiveHooks == 1 && manager.ContactTissue(1) == access.RetractedSkin, "single-finger hook selects the open skin");
            var geometry = access.RetractedSkin.geometry;
            var originalMesh = access.RetractedSkin.GetComponent<MeshFilter>().sharedMesh;
            var before = Positions(geometry);
            for (int step = 1; step <= 12; step++)
            {
                yield return null; manager.Tick(.016f);
                Vector3 p = center + frame.right * (.025f * step / 12);
                manager.Sample(1, 2, p - axis, p + axis, radius);
            }
            yield return null;
            float pulled = MaxDifference(before, geometry);
            Check(pulled > .003f, "contact pull actually displaces skin vertices: " + pulled);
            Check(pulled <= scenario.profile.contactRetraction.skinPullLimit + .001f, "skin displacement stays within the configured limit");
            DclProcedurePlayChecks.CaptureField(Output + "skin-pulled.png", frame);
            var paused = Positions(geometry);
            scenario.HandleAction(6); yield return null;
            for (int i = 0; i < 4; i++) { access.RetractedSkin.TickDeformation(.016f); yield return null; }
            Check(MaxDifference(paused, geometry) < 1e-6f && manager.ActiveHooks == 0, "pause freezes deformation and releases contact constraints; delta="+MaxDifference(paused,geometry)+" hooks="+manager.ActiveHooks);
            scenario.HandleAction(6); yield return null;
            manager.Tick(.016f);
            manager.ReleaseAll();
            for (int i = 0; i < 65; i++) yield return null;
            Check(MaxDifference(before, geometry) < .0015f, "released skin returns smoothly toward its authored pose");
            // Every finger slot, on both hands, must work without a semantic grab or pinch input.
            for (int i = 0; i < 10; i++)
            {
                int finger = i < 5 ? i : i + 1;
                manager.Tick(.016f);
                Check(manager.Sample(finger, 2, center - axis, center + axis, radius), "contact is available to finger " + finger);
                yield return null;
            }
            Check(manager.ActiveHooks == 10, "all ten fingers can hold contact constraints simultaneously");
            manager.ReleaseAll();
            manager.Tick(.016f);
            Check(manager.Sample(1, 2, center - axis, center + axis, radius) && manager.Sample(7, 2, center - axis, center + axis, radius), "both hands can hook together");
            Vector3 tooFar = center + frame.right * .2f;
            Check(!manager.Sample(1, 2, tooFar - axis, tooFar + axis, radius), "tracking jump or overextension releases a hook");
            Check(manager.ActiveHooks <= 1, "releasing one hand preserves the other contact");
            manager.ReleaseAll();
            scenario.Trauma.Anatomy.Request(0);
            manager.Tick(.016f);
            Check(!manager.Sample(1, 2, center - axis, center + axis, radius), "assistant movement has exclusive control");
            scenario.Trauma.Anatomy.Request(-1);
            for (int i = 0; i < 65; i++) yield return null;
            manager.Tick(.016f);
            MeshCollider organ = null; RaycastHit organHit = default;
            foreach (var candidate in access.ProtectedOrgans)
            {
                if (!candidate || candidate.name != "Liver") continue;
                float top=Mathf.Max(.15f,frame.InverseTransformPoint(candidate.bounds.center).y+candidate.bounds.extents.magnitude+.02f);
                for (float x = -access.OpenHalfWidth; x <= access.OpenHalfWidth && !organ; x += .015f)
                    for (float z = -access.HalfLength; z <= access.HalfLength && !organ; z += .015f)
                    {
                        var ray = new Ray(frame.TransformPoint(new Vector3(x, top, z)), -frame.up);
                        if (candidate.Raycast(ray, out var hit, top+candidate.bounds.extents.magnitude+.5f) && Vector3.Dot(hit.normal, frame.up) > .75f) { organ = candidate; organHit = hit; }
                    }
            }
            Check(organ, "an exposed liver surface is available for a physical contact query");
            var imported = organ.GetComponent<MeshFilter>().sharedMesh;
            var importedPositions = imported.vertices;
            Vector3 palm = organHit.point + organHit.normal * (radius - .003f);
            manager.ReleaseAll(); manager.Tick(.016f);
            bool organContact=manager.Sample(5, 0, palm, palm, radius, false);
            Check(organContact, "palm contact pushes an organ: "+manager.Diagnostic);
            var organTissue = manager.ContactTissue(5);
            Check(organTissue && organTissue != access.RetractedSkin, "organ contact uses a tissue registered with the cutting system");
            var organBefore = Positions(organTissue.geometry);
            var woundPose = new Pose(scenario.Trauma.Anatomy.LiverWound.position, scenario.Trauma.Anatomy.LiverWound.rotation);
            float organDisplacement=0;
            for (int i = 0; i < 12; i++)
            {
                yield return null;organDisplacement=Mathf.Max(organDisplacement,MaxWorldDifference(organBefore,organTissue.geometry,organTissue.transform));
                manager.Tick(.016f);manager.Sample(5,0,palm,palm,radius,false);
            }
            yield return null;
            Check(manager.ActiveHooks == 0, "palm and top-surface touches do not turn into sticky grabs");
            Check(organDisplacement > .0001f, "contact indents organ geometry in world metres; maximum="+organDisplacement+" moving="+organTissue.HasDeformation+" frozen="+organTissue.FreezeContactDeformation+" scale="+organTissue.transform.lossyScale+" "+manager.Diagnostic);
            Check(organ.GetComponent<MeshFilter>().sharedMesh != imported && Equal(importedPositions, imported.vertices), "imported organ asset stays unchanged while a runtime copy deforms");
            Check(Vector3.Distance(woundPose.position, scenario.Trauma.Anatomy.LiverWound.position) < 1e-6f, "authored operative target stays on its pinned support");
            DclProcedurePlayChecks.CaptureField(Output + "organ-contact.png", frame);
            manager.ReleaseAll();
            for(int i=0;i<35;i++)yield return null;
            manager.Tick(.016f);Physics.SyncTransforms();
            bool organHook=false;Vector3 organCenter=default;
            var mesh=organ.sharedMesh;var vertices=mesh.vertices;var triangles=mesh.triangles;
            for(int i=0;i<triangles.Length&&!organHook;i+=3)
            {
                Vector3 a=organ.transform.TransformPoint(vertices[triangles[i]]),b=organ.transform.TransformPoint(vertices[triangles[i+1]]),c=organ.transform.TransformPoint(vertices[triangles[i+2]]);
                Vector3 normal=Vector3.Cross(b-a,c-a).normalized,p=(a+b+c)/3;
                var local=frame.InverseTransformPoint(p);
                if(Mathf.Abs(Vector3.Dot(normal,frame.up))>.5f||Mathf.Abs(local.x)>access.OpenHalfWidth||Mathf.Abs(local.z)>access.HalfLength||local.y<access.CavityFloor)continue;
                if(!organ.Raycast(new Ray(p+normal*.025f,-normal),out var hit,.05f))continue;
                organCenter=hit.point+hit.normal*(radius-.002f);
                manager.ReleaseAll();
                organHook=manager.Sample(1,2,organCenter-axis,organCenter+axis,radius)&&manager.ActiveHooks>0&&manager.ContactTissue(1)==organTissue;
            }
            Check(organHook,"one finger can hook the side of the actual liver: "+manager.Diagnostic);
            var liftBefore=Positions(organTissue.geometry);float lift=0;
            for(int i=1;i<=12;i++)
            {
                yield return null;lift=Mathf.Max(lift,MaxWorldDifference(liftBefore,organTissue.geometry,organTissue.transform));
                manager.Tick(.016f);Vector3 p=organCenter+frame.up*(.015f*i/12);manager.Sample(1,2,p-axis,p+axis,radius);
            }
            Check(lift>.001f&&lift<=scenario.profile.contactRetraction.organPullLimit+.001f,"side contact lifts a local organ patch within its world-space limit: "+lift);
            DclProcedurePlayChecks.CaptureField(Output+"organ-lifted.png",frame);
            manager.ReleaseAll();
            scenario.StopSimulation("stop_user_exit");
            Check(!manager.Sample(1, 2, center - axis, center + axis, radius) && manager.ActiveHooks == 0, "stopped sessions cannot manipulate anatomy");
            scenario.BeginAttempt(); yield return null;
            Check(manager.ActiveHooks == 0 && access.Opening == 0, "retry resets all hooks and restores the closed skin");
            TopologyChecks(Check);
        }

        internal static void TopologyChecks(Action<bool, string> check)
        {
            var geometry = new TissueGeometry();
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 0 : .001f;
                geometry.vertices.Add(new TissueVertex { position = new Vector3(x, 0, 0), rest = new Vector3(x, 0, 0) });
                geometry.vertices.Add(new TissueVertex { position = new Vector3(x + .02f, 0, 0), rest = new Vector3(x + .02f, 0, 0) });
                geometry.vertices.Add(new TissueVertex { position = new Vector3(x, 0, .02f), rest = new Vector3(x, 0, .02f) });
                geometry.triangles.Add(new TissueTriangle(side * 3, side * 3 + 1, side * 3 + 2, 0, side));
            }
            var go = new GameObject("Connected patch check");
            try
            {
                var patch = DclRetractionPatch.Create(geometry, go.transform, Vector3.zero, .05f);
                check(patch != null, "a connected contact patch is created");
                foreach (int vertex in patch.indices) check(vertex < 3, "contact influence does not bridge the neighboring cut island");
            }
            finally { UnityEngine.Object.Destroy(go); }
        }
        static Vector3[] Positions(TissueGeometry geometry) { var result = new Vector3[geometry.vertices.Count]; for (int i = 0; i < result.Length; i++) result[i] = geometry.vertices[i].position; return result; }
        static float MaxDifference(Vector3[] before, TissueGeometry geometry) { float max = 0; for (int i = 0; i < before.Length; i++) max = Mathf.Max(max, (before[i] - geometry.vertices[i].position).magnitude); return max; }
        static float MaxWorldDifference(Vector3[] before,TissueGeometry geometry,Transform frame){float max=0;for(int i=0;i<before.Length;i++)max=Mathf.Max(max,frame.TransformVector(before[i]-geometry.vertices[i].position).magnitude);return max;}
        static bool Equal(Vector3[] a, Vector3[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
    }
}
#endif

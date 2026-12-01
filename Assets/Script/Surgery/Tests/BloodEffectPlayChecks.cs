#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Exercises committed cuts, worker results, collision marks and cleanup without XR hardware.</summary>
    public sealed class BloodEffectPlayChecks : MonoBehaviour
    {
        int assertions;
        SurgeryCuttingSystem system;
        SurgeryBloodSystem blood;
        TissueProfile skin, artery, vein, bone;
        Material surface, arterialMaterial, venousMaterial;
        void Check(bool condition, string message)
        { assertions++; if (!condition) throw new Exception("Blood effect check failed: " + message); }
        IEnumerator Start()
        {
            var routine = Run();
            while (true)
            {
                object current;
                try { if (!routine.MoveNext()) break; current = routine.Current; }
                catch (Exception e)
                {
                    File.WriteAllText("Library/surgery-blood-checks.txt", "FAIL: " + e);
                    Debug.LogException(e);
                    if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(1);
                    else UnityEditor.EditorApplication.isPlaying = false;
                    yield break;
                }
                yield return current;
            }
            File.WriteAllText("Library/surgery-blood-checks.txt", "PASS: " + assertions + " play-mode assertions; committed/mixed-material cuts, rejected cuts, async feedback, pooling, collision marks, hemostasis and cleanup.");
            Debug.Log("SURGERY BLOOD PLAY CHECKS PASSED: " + assertions);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
            else UnityEditor.EditorApplication.isPlaying = false;
        }
        TissueProfile Profile(BloodFlow flow)
        {
            var profile = ScriptableObject.CreateInstance<TissueProfile>(); profile.bloodFlow = flow;
            profile.requiredTravel = 0.0001f; profile.surfaceThickness = 0.0005f; return profile;
        }
        CuttableTissue Tissue(string label, Vector3 position, bool mixed = false, int resolution = 1)
        {
            var go = new GameObject(label); go.transform.position = position;
            var mesh = new Mesh { name = label };
            var vertices = new Vector3[(resolution+1)*(resolution+1)]; var normals = new Vector3[vertices.Length];
            var left = new System.Collections.Generic.List<int>(); var right = new System.Collections.Generic.List<int>();
            for (int z = 0; z <= resolution; z++) for (int x = 0; x <= resolution; x++)
            {
                int index = z*(resolution+1)+x;
                vertices[index] = new Vector3((x/(float)resolution-0.5f)*0.08f, 0, (z/(float)resolution-0.5f)*0.08f); normals[index] = Vector3.up;
            }
            for (int z = 0; z < resolution; z++) for (int x = 0; x < resolution; x++)
            {
                int a = z*(resolution+1)+x;
                var indices = mixed && x >= resolution/2 ? right : left;
                indices.AddRange(new[] { a, a+resolution+1, a+1, a+1, a+resolution+1, a+resolution+2 });
            }
            mesh.vertices = vertices; mesh.normals = normals; mesh.subMeshCount = mixed ? 2 : 1;
            mesh.SetTriangles(left, 0); if (mixed) mesh.SetTriangles(right, 1); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = mixed ? new[] { surface, arterialMaterial } : new[] { label.Contains("Vein") ? venousMaterial : arterialMaterial };
            var tissue = go.AddComponent<CuttableTissue>();
            tissue.submeshOverrides = mixed ? new[] { skin, artery } : new[] { label.Contains("Vein") ? vein : artery };
            tissue.Configure(system); Check(tissue.Prepare(), "test geometry prepares on main thread"); return tissue;
        }
        static BladeVolume Box(Vector3 center) => new BladeVolume
        {
            center = center, x = Vector3.right, y = Vector3.up, z = Vector3.forward,
            extents = new Vector3(0.008f, 0.004f, 0.002f), bounds = new Bounds(center, new Vector3(0.016f, 0.008f, 0.004f))
        };
        bool Stroke(CuttableTissue tissue, Vector3 point, TissueProfile contactProfile) =>
            tissue.Stroke(Box(point), point, Vector3.up, Vector3.right*0.005f, contactProfile);

        IEnumerator Run()
        {
            var host = new GameObject("Blood validation system"); host.SetActive(false);
            system = host.AddComponent<SurgeryCuttingSystem>(); system.enabled = false; system.backgroundGeometry = false;
            system.minimumFragmentArea = 0; system.maximumPiecesPerTissue = 8;
            blood = host.AddComponent<SurgeryBloodSystem>(); blood.maximumWounds = 2; blood.maximumSurfaceMarks = 8;
            blood.particlesPerWound = 32; system.bloodEffects = blood;
            skin = Profile(BloodFlow.None); artery = Profile(BloodFlow.AutomaticVessel); vein = Profile(BloodFlow.AutomaticVessel); bone = Profile(BloodFlow.None); bone.cutResistance = 1;
            system.defaultTissue = skin; system.bone = bone;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            surface = new Material(shader) { name = "Skin", color = new Color(0.48f, 0.3f, 0.24f) };
            skin.interiorMaterial = artery.interiorMaterial = vein.interiorMaterial = surface;
            arterialMaterial = new Material(shader) { name = "Artery", color = new Color(0.32f, 0.045f, 0.055f) };
            venousMaterial = new Material(shader) { name = "Vein", color = new Color(0.17f, 0.035f, 0.065f) };
            host.SetActive(true);
            Check(blood.liquidMaterial && blood.surfaceMaterial, "build-safe resource materials load");
            Check(blood.liquidMaterial.shader.isSupported, "blood shader supported by active graphics device");
            var arteryTissue = Tissue("Artery surface", new Vector3(-0.055f, 0.08f, 0));
            var veinTissue = Tissue("Vein surface", new Vector3(0.055f, 0.08f, 0));
            Check(!Stroke(arteryTissue, new Vector3(1, 1, 1), artery) && blood.ActiveWounds == 0, "remote stroke emits no blood");
            Check(!Stroke(arteryTissue, arteryTissue.transform.position, bone) && blood.ActiveWounds == 0, "blocked stroke emits no blood");
            int savedLimit = system.maximumTrianglesPerMesh; system.maximumTrianglesPerMesh = 1;
            Check(!Stroke(arteryTissue, arteryTissue.transform.position, artery) && blood.ActiveWounds == 0, "geometry rejection emits no blood");
            system.maximumTrianglesPerMesh = savedLimit;
            Check(Stroke(arteryTissue, arteryTissue.transform.position, artery), "arterial incision commits");
            Check(blood.ActiveWounds == 1, "committed arterial incision starts one merged wound");
            Check(Stroke(veinTissue, veinTissue.transform.position, vein) && blood.ActiveWounds == 2, "venous incision starts a second wound");
            var extra = Tissue("Third artery", new Vector3(0.2f, 0.08f, 0));
            Stroke(extra, extra.transform.position, artery);
            Check(blood.ActiveWounds == 2, "wound budget is enforced");
            yield return null;
            Check(blood.LiveParticles > 0 && blood.LiveParticles <= 64, "particles are alive within pool capacity");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Blood receiving surface";
            floor.transform.position = new Vector3(0, -0.004f, 0); floor.transform.localScale = new Vector3(0.5f, 0.008f, 0.4f);
            var floorMaterial = new Material(shader) { color = new Color(0.32f, 0.38f, 0.38f) }; floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var light = new GameObject("Operating light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(45, -25, 0); RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.gray*0.5f;
            var camera = new GameObject("Blood preview camera").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 0.22f, -0.26f);
            camera.transform.LookAt(new Vector3(0, 0.055f, 0)); camera.nearClipPlane = 0.005f; camera.farClipPlane = 10;
            camera.fieldOfView = 45; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.045f, 0.055f, 0.065f);
            yield return new WaitForSeconds(1.5f);
            Check(blood.ActiveSurfaceMarks > 2, "colliding droplets leave additional surface marks");
            Check(blood.ActiveSurfaceMarks <= 8, "surface marks stay within pool capacity");
            Capture(camera);
            blood.StopBleeding(arteryTissue); Check(blood.ActiveWounds == 1, "targeted hemostasis preserves the other vessel");
            blood.StopAllBleeding(); Check(blood.ActiveWounds == 0, "all wounds can be stopped");
            yield return new WaitForSeconds(1);
            Check(blood.LiveParticles == 0, "stopped wounds drain their particles");
            blood.ClearBlood(); Check(blood.ActiveSurfaceMarks == 0, "clear removes pooled surface marks");

            var mixed = Tissue("Mixed vessel and skin", new Vector3(0, 0.2f, 0.2f), true, 2);
            Check(Stroke(mixed, mixed.transform.position+Vector3.right*0.02f, skin), "mixed-material cut commits using a skin contact profile");
            Check(blood.ActiveWounds == 1, "actual vessel material triggers blood despite a different contact profile");
            blood.ClearBlood();
            Check(Stroke(mixed, mixed.transform.position-Vector3.right*0.02f, skin), "skin-only cut in a mixed mesh commits");
            Check(blood.ActiveWounds == 0, "uncut vessel submesh does not cause false bleeding");
            var asyncTissue = Tissue("Worker artery", new Vector3(0.2f, 0.2f, 0.2f), false, 18);
            system.backgroundGeometry = true;
            Check(!Stroke(asyncTissue, asyncTissue.transform.position, artery) && asyncTissue.Busy, "large incision runs on a worker");
            Check(blood.ActiveWounds == 0, "worker submission emits no premature blood");
            float deadline = Time.realtimeSinceStartup+15;
            while (asyncTissue.Busy && Time.realtimeSinceStartup < deadline) { yield return null; asyncTissue.PollJobs(); }
            Check(!asyncTissue.Busy && asyncTissue.LastCutResult == CutResult.Changed && blood.ActiveWounds == 1, "committed worker result starts bleeding");
            blood.enabled = false;
            Check(blood.ActiveWounds == 0 && blood.LiveParticles == 0 && blood.ActiveSurfaceMarks == 0, "disabling clears all effects");
            blood.enabled = true;
            Check(blood.RegisterCut(asyncTissue, new CutSurface(0, Vector3.zero, Vector3.up, 0.001f), artery, arterialMaterial), "pool is reusable after disable/enable");
            UnityEngine.Object.Destroy(asyncTissue.gameObject);
            yield return null; yield return null;
            Check(blood.ActiveWounds == 0, "destroyed source stops bleeding without stale transforms");
            blood.ClearBlood();
            UnityEngine.Object.Destroy(GameObject.Find("Blood Effects (pooled)"));
            yield return null;
            blood.ClearBlood();
            Check(blood.LiveParticles == 0, "cleanup tolerates effect roots being destroyed first during scene unload");
            UnityEngine.Object.Destroy(host);
            yield return null;
            Check(UnityEngine.Object.FindObjectsByType<BloodDropletCollision>(FindObjectsSortMode.None).Length == 0, "destroying the system leaves no pooled emitter objects");
        }
        static void Capture(Camera camera)
        {
            var target = new RenderTexture(1200, 900, 24); target.Create();
            var previous = RenderTexture.active; camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            File.WriteAllBytes("Library/surgery-blood-preview.png", image.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = previous; target.Release();
            UnityEngine.Object.Destroy(target); UnityEngine.Object.Destroy(image);
        }
    }
}
#endif

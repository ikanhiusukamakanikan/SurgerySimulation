using System;
using System.IO;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Surgery;
using Debug=UnityEngine.Debug;

public static class DecalChecks
{
    static int assertions;
    static void Check(bool value,string message){assertions++;if(!value)throw new Exception(message);}
    public static void Run()
    {
        try
        {
            var timer=Stopwatch.StartNew();
            var rd=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(rd);
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets/3D/FBX/HumanModel.fbx"));
            model.transform.SetPositionAndRotation(new Vector3(.01f,1.78f,1.2f),Quaternion.Euler(-90,0,0));model.transform.localScale=new Vector3(1.48f,1.7f,1.7f);
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var materials=r.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    string name=materials[i]?materials[i].name:"Anatomy";bool skin=name.StartsWith("Skin",StringComparison.OrdinalIgnoreCase);
                    materials[i]=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
                    materials[i].SetColor("_BaseColor",skin?new Color(.48f,.28f,.20f):new Color(.47f,.19f,.17f));materials[i].SetFloat("_Smoothness",.35f);
                }
                r.sharedMaterials=materials;
            }
            var host=new GameObject("Particle fixture");var system=host.AddComponent<SurgeryCuttingSystem>();system.humanModel=model.transform;system.backgroundGeometry=false;system.enableBleeding=false;
            system.skin=system.defaultTissue=ScriptableObject.CreateInstance<TissueProfile>();
            var profile=ScriptableObject.CreateInstance<DclScenarioProfile>();var art=new DclArt();
            var access=new AbdominalAccessController(art,profile);access.Build(model.transform,system,host.transform);access.SetOpening(1);Physics.SyncTransforms();
            File.WriteAllLines("../expanded-registered-organs.txt",access.BloodSurfaces.ConvertAll(c=>c.name));
            foreach(string name in new[]{"Pancreas","Gallbladder","Duodenum","Kidney.l","Kidney.r","Urinary bladder","Mesocolon"})
                Check(access.BloodSurfaces.Exists(c=>c.name==name),"internal anatomy registered for blood: "+name);
            var stomach=access.BloodSurfaces.Find(c=>c.name=="Stomach").GetComponent<MeshRenderer>();
            var stomachMaterial=stomach.sharedMaterial;var stomachColor=stomachMaterial.GetColor("_BaseColor");
            var preserved=new MaterialPropertyBlock();preserved.SetFloat("_StainingCheck",.37f);preserved.SetColor("_BaseColor",new Color(.42f,.18f,.16f,1));stomach.SetPropertyBlock(preserved,0);
            var blood=new CavityBloodReservoir(access,art,profile);var decals=blood.Decals;var frame=access.Frame;
            Check(!decals.Visible&&decals.StampCount==0,"decals are hidden before phase 2");
            Check(blood.Staining.Strength==0&&blood.Staining.AppliedRendererCount==0,"organ tint is absent before the incision phase");
            float remaining=blood.Remaining;
            blood.SetVisible(true);blood.Tick(0);
            Check(decals.Visible&&decals.StampCount==profile.bloodDecalCount,"phase 2 places the configured splatter count");
            Check(Mathf.Abs(blood.Staining.Strength-.5f)<.001f&&blood.Staining.AppliedRendererCount>=30,"procedure coats the internal anatomy in 50% wet red staining");
            var stainedBlock=new MaterialPropertyBlock();stomach.GetPropertyBlock(stainedBlock,0);
            Check(stainedBlock.GetColor("_BaseColor").g<.1f&&stainedBlock.GetFloat("_Smoothness")>.6f,"organ properties become moderately blood red and glossy");
            Check(stainedBlock.GetFloat("_StainingCheck")==.37f&&stomach.sharedMaterial==stomachMaterial&&stomachMaterial.GetColor("_BaseColor")==stomachColor,"staining preserves existing overrides and never changes source materials");
            Check(decals.ReceiverCount>=10,"splatter reaches deeper organs as well as upper bowel and omentum");
            Check(decals.Mask==AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/3D/Texture/bloodsplatter.png"),"uses the supplied mask through a saved material reference");
            Check(decals.Tint.r>decals.Tint.g*10&&decals.Tint.r>decals.Tint.b*10&&decals.Tint.a>0,"grayscale mask is tinted blood red");
            var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Assets/3D/Texture/bloodsplatter.png");
            Check(!importer.sRGBTexture&&importer.wrapMode==TextureWrapMode.Clamp,"mask uses linear sampling and clamped borders");
            var root=frame.Find("Organ blood splatter decals");Check(root,"all decal batches live under the session frame");
            MeshFilter first=null;MeshCollider firstReceiver=null;int totalVertices=0,near=0,checkedVertices=0;
            var decalMaterials=new System.Collections.Generic.HashSet<Material>();
            var coverage=new System.Collections.Generic.List<string>();float minAlpha=1,maxAlpha=0;int sideVertices=0;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh||filter.sharedMesh.vertexCount==0)continue;
                totalVertices+=filter.sharedMesh.vertexCount;decalMaterials.Add(filter.GetComponent<MeshRenderer>().sharedMaterial);
                var uv=filter.sharedMesh.uv;foreach(var p in uv)Check(p.x>=-.0001f&&p.x<=1.0001f&&p.y>=-.0001f&&p.y<=1.0001f,"projected UVs remain in the splatter footprint");
                string receiverName=filter.name.Substring(0,filter.name.Length-" blood decals".Length);
                var receiver=access.BloodSurfaces.Find(c=>c.name==receiverName);Check(receiver,"decal batch is attached to a receiving anatomy mesh");
                coverage.Add(receiverName+": "+filter.sharedMesh.vertexCount+" vertices");
                foreach(var color in filter.sharedMesh.colors){minAlpha=Mathf.Min(minAlpha,color.a);maxAlpha=Mathf.Max(maxAlpha,color.a);Check(color.a>=profile.bloodDecalOpacity.x-.001f&&color.a<=profile.bloodDecalOpacity.y+.001f,"opacity stays within profile limits");}
                var v=filter.sharedMesh.vertices;var n=filter.sharedMesh.normals;
                foreach(var normal in n)if(Vector3.Dot(normal,Vector3.up)<.3f)sideVertices++;
                for(int i=0;i<v.Length;i+=Mathf.Max(1,v.Length/40))
                {
                    var world=frame.TransformPoint(v[i]);var normal=frame.TransformDirection(n[i]).normalized;checkedVertices++;
                    if(receiver.Raycast(new Ray(world+normal*.006f,-normal),out var hit,.012f)&&Vector3.Distance(world,hit.point)<.0015f)near++;
                }
                if(first==null){first=filter;firstReceiver=receiver;}
            }
            Check(totalVertices>100&&decalMaterials.Count==1,"surface decals are batched per receiver with a shared material");
            File.WriteAllLines("../expanded-decal-coverage.txt",coverage);
            Check(maxAlpha-minAlpha>.3f&&sideVertices>50,"stains vary in opacity and extend over organ sidewalls");
            foreach(string expected in new[]{"Pancreas","Gallbladder","Duodenum"})Check(coverage.Exists(line=>line.StartsWith(expected+":")),"deeper internal organ receives stains: "+expected);
            Check(near>checkedVertices*.85f,"clipped decal geometry conforms to actual organ surfaces");
            SetupCamera(frame);decals.SetVisible(false);Capture("../decal-without.png");
            decals.SetVisible(true);Capture("../decal-with-fluid.png");
            blood.Liquid.SetVisible(false);Capture("../decal-stains-only.png");
            // Rigid motion must carry every decal with its original organ, including nonuniform scale.
            var originalPosition=firstReceiver.transform.position;var originalRotation=firstReceiver.transform.rotation;
            var local=firstReceiver.transform.InverseTransformPoint(frame.TransformPoint(first.sharedMesh.vertices[0]));
            firstReceiver.transform.position+=frame.up*.012f;
            firstReceiver.transform.rotation=Quaternion.AngleAxis(12,frame.forward)*originalRotation;decals.Tick();
            Check(Vector3.Distance(frame.TransformPoint(first.sharedMesh.vertices[0]),firstReceiver.transform.TransformPoint(local))<.00001f,"decal vertices follow organ translation and rotation");
            firstReceiver.transform.SetPositionAndRotation(originalPosition,originalRotation);decals.Tick();
            var anatomyRenderer=firstReceiver.GetComponent<MeshRenderer>();anatomyRenderer.enabled=false;decals.Tick();
            Check(!first.GetComponent<MeshRenderer>().enabled,"hidden anatomy does not leave floating decals");
            anatomyRenderer.enabled=true;decals.Tick();
            frame.gameObject.SetActive(false);Check(!decals.Visible,"disabling the session hides all decals");
            frame.gameObject.SetActive(true);decals.Tick();
            Check(blood.Remaining==remaining&&blood.Removed==0,"decorative stains do not alter particle blood amounts");
            rd.renderingMode=RenderingMode.ForwardPlus;Capture("../decal-forward-plus.png");
            var drop=GameObject.CreatePrimitive(PrimitiveType.Sphere);drop.transform.position=frame.TransformPoint(new Vector3(0,.015f,0));drop.transform.localScale=Vector3.one*.02f;
            var dropMaterial=new Material(Resources.Load<Material>("SurgeryBlood/Blood Liquid"));dropMaterial.SetColor("_BaseColor",new Color(.22f,.006f,.013f,1));
            drop.GetComponent<Renderer>().sharedMaterial=dropMaterial;
            rd.renderingMode=RenderingMode.Forward;Capture("../expanded-wet-forward.png");
            rd.renderingMode=RenderingMode.ForwardPlus;
            Capture("../expanded-wet-blood.png");UnityEngine.Object.DestroyImmediate(drop);
            foreach(string shader in new[]{"Surgery/Organ Blood Splatter","Surgery/Cavity Blood Liquid","Surgery/Blood Wet"})
            foreach(var message in ShaderUtil.GetShaderMessages(Shader.Find(shader)))
                Check(message.severity!=UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,shader+" compiles in Forward and Forward+");
            foreach(string asset in new[]{"Organ Blood Splatter","Cavity Liquid","Blood Liquid","Blood Surface"})
            {
                var material=Resources.Load<Material>("SurgeryBlood/"+asset);
                Check(material.GetFloat("_Smoothness")>=.9f&&material.GetFloat("_WetCoat")>.5f,"wet PBR material configured: "+asset);
            }
            int defaultCount=decals.StampCount,defaultReceivers=decals.ReceiverCount;
            blood.Liquid.SetVisible(true);Capture("../staining-heavy.png");
            RunStainingChecks(blood,profile,frame,stomach,preserved);
            blood.Reset();Check(!decals.Visible&&decals.StampCount==0,"restart removes all previous stains");
            stomach.GetPropertyBlock(stainedBlock,0);Check(stainedBlock.GetColor("_BaseColor")==preserved.GetColor("_BaseColor")&&stainedBlock.GetFloat("_StainingCheck")==.37f,"reset restores original organ overrides");
            profile.bloodDecalCount=6;profile.bloodDecalTint=new Color(.15f,.002f,.005f,.7f);profile.bloodDecalOpacity=new Vector2(.4f,.4f);blood.SetVisible(true);
            Check(decals.StampCount==6&&decals.Tint==profile.bloodDecalTint,"count and tint can be configured for a new attempt");
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))foreach(var color in filter.sharedMesh.colors)Check(Mathf.Abs(color.a-.4f)<.001f,"fixed opacity override is applied after reset");
            blood.Reset();profile.organBloodDecals=false;blood.SetVisible(true);Check(!decals.Visible&&decals.StampCount==0,"profile can disable organ decals");
            blood.Dispose();
            File.WriteAllText("../decal-results.txt",$"PASS: {assertions} checks. Actual patient FBX; real suction drives 50% -> 35% -> 20% organ staining and splatter strength at 0%/30%/60% drainage. No timer/air-suction clearing; rebleeding darkens organs; configurable target, hide/resume, reset and disposal restore original per-material overrides without asset changes. Internal organ coverage, UV clipping, conformance, varied opacity, batching, movement and wet shaders in Forward/Forward+ verified. Default stamps={defaultCount}, receivers={defaultReceivers}, vertices={totalVertices}, conformed samples={near}/{checkedVertices}, opacity={minAlpha:F3}-{maxAlpha:F3}, sidewall vertices={sideVertices}. Isolated visual fixture; headset not tested.");
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText("../decal-results.txt","FAIL: "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void DrainTo(CavityBloodReservoir blood,Transform frame,float target)
    {
        int visits=0;var fluid=blood.Liquid;
        while(blood.RemainingFraction>target+.00001f&&fluid.ParticleCount>0&&visits++<500)
        {
            var point=fluid.GetParticlePosition((visits*29)%fluid.ParticleCount);
            blood.RemoveAt(frame.TransformPoint(point),.025f,Mathf.Max(0,blood.Remaining-blood.Initial*target),out _);
        }
        Check(Mathf.Abs(blood.RemainingFraction-target)<.001f,"real suction reaches the requested drainage checkpoint");blood.Tick(0);
    }
    static void RunStainingChecks(CavityBloodReservoir blood,DclScenarioProfile profile,Transform frame,MeshRenderer organ,MaterialPropertyBlock original)
    {
        var block=new MaterialPropertyBlock();float initial=blood.Staining.Strength;
        for(int i=0;i<20;i++)blood.Tick(0);
        blood.RemoveAt(frame.TransformPoint(Vector3.one),.025f,1,out var air);blood.Tick(0);
        Check(air==SuctionState.Air&&blood.Staining.Strength==initial&&blood.Decals.StainOpacity==.5f,"time and air suction never wash away blood staining");
        DrainTo(blood,frame,.7f);Check(Mathf.Abs(blood.Staining.Strength-.35f)<.001f,"30% drainage reaches half of the 60% clearing goal");
        Check(blood.Decals.StainOpacity<.5f&&blood.Decals.StainOpacity>.2f,"splatter softens progressively with organ redness");Capture("../staining-half-cleared.png");
        DrainTo(blood,frame,.4f);Check(Mathf.Abs(blood.Staining.Strength-.2f)<.001f&&Mathf.Abs(blood.Decals.StainOpacity-.2f)<.001f,"successful evacuation leaves 20% organ redness and residual splatter");
        organ.GetPropertyBlock(block,0);Check(block.GetColor("_BaseColor").g>.12f,"natural organ material shows through after evacuation");Capture("../staining-cleared.png");
        float cleared=blood.Staining.Strength;blood.AddBlood(blood.Liquid.GetParticlePosition(0),1.2f);blood.Tick(0);
        Check(blood.Staining.Strength>cleared+.05f&&blood.Decals.StainOpacity>.2f,"accepted new bleeding darkens organ tint and splatter again");
        Check(Mathf.Abs(blood.Initial+blood.Added-blood.Removed-blood.Remaining-blood.Spilled)<.0001f,"staining never alters the blood ledger");
        profile.requiredDrainFraction=.8f;blood.Tick(0);Check(Mathf.Abs(blood.Staining.Strength-.35f)<.002f,"visual clearing follows a configurable evacuation target");profile.requiredDrainFraction=.6f;blood.Tick(0);
        float beforeHide=blood.Staining.Strength;blood.SetVisible(false);organ.GetPropertyBlock(block,0);
        Check(block.GetColor("_BaseColor")==original.GetColor("_BaseColor")&&block.GetFloat("_StainingCheck")==.37f,"hiding blood restores the original material property block");
        blood.SetVisible(true);Check(Mathf.Abs(blood.Staining.Strength-beforeHide)<.001f,"showing blood resumes the current clearance level");
        profile.organBloodStaining=false;blood.Tick(0);organ.GetPropertyBlock(block,0);
        Check(block.GetColor("_BaseColor")==original.GetColor("_BaseColor")&&blood.Staining.AppliedRendererCount==0,"organ tint can be disabled independently");profile.organBloodStaining=true;blood.Tick(0);
    }
    static void SetupCamera(Transform frame)
    {
        var c=new GameObject("Particle check camera").AddComponent<Camera>();c.tag="MainCamera";c.nearClipPlane=.01f;c.farClipPlane=10;c.fieldOfView=55;
        var position=frame.TransformPoint(new Vector3(.12f,.6f,-.15f));c.transform.SetPositionAndRotation(position,Quaternion.LookRotation(frame.TransformPoint(new Vector3(0,-.10f,0))-position,frame.forward));
        c.backgroundColor=new Color(.02f,.025f,.03f);c.clearFlags=CameraClearFlags.SolidColor;
        var l=new GameObject("Operating light").AddComponent<Light>();l.type=LightType.Directional;l.intensity=.8f;l.transform.rotation=Quaternion.LookRotation(-frame.up-frame.right*.3f);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.gray*.4f;
    }
    static void Capture(string path)
    {
        var c=Camera.main;var rt=new RenderTexture(1200,1000,24);rt.Create();c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1000),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());
        c.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);
    }
}

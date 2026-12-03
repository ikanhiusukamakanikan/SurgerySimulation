using System;
using System.IO;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Surgery;
using Debug=UnityEngine.Debug;

public static class ParticleChecks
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
            var blood=new CavityBloodReservoir(access,art,profile);blood.SetVisible(true);blood.Tick(0);var fluid=blood.Liquid;var frame=access.Frame;
            Check(fluid.ParticleCount==profile.bloodParticleCount,"all initial blood is represented by simulated particles");
            Check(Mathf.Abs(blood.Remaining-6)<.00001f,"initial particle amount matches the ledger");
            Check(fluid.SurfaceMesh.vertexCount>100,"particle positions produce a nonempty reconstructed surface");
            Check(access.BloodSurfaces.Count>=access.ProtectedOrgans.Count,"visible anatomical coverings are included in fluid contact");
            CavityBloodScatterChecks.Run(fluid,Check);
            var snapshots=new Vector3[fluid.ParticleCount];float min=float.PositiveInfinity,max=float.NegativeInfinity;
            for(int i=0;i<fluid.ParticleCount;i++){snapshots[i]=fluid.GetParticlePosition(i);min=Mathf.Min(min,snapshots[i].y);max=Mathf.Max(max,snapshots[i].y);}
            Check(max-min>.025f,"scattered particle patches follow different organ heights instead of a common waterline");
            var vertices=fluid.SurfaceMesh.vertices;var triangles=fluid.SurfaceMesh.triangles;
            for(int i=0;i<triangles.Length;i+=3)Check(Vector3.Distance(vertices[triangles[i]],vertices[triangles[i+1]])<.02f,"reconstruction has local droplet triangles, with no spanning container walls");
            SetupCamera(frame);Capture("../particle-initial.png");
            double setup=timer.Elapsed.TotalSeconds;timer.Restart();
            for(int frameIndex=0;frameIndex<30;frameIndex++)blood.Tick(1f/30);
            double simulation=timer.Elapsed.TotalSeconds;int moving=0;
            for(int i=0;i<fluid.ParticleCount;i++){var p=fluid.GetParticlePosition(i);if(Vector3.Distance(p,snapshots[i])>.001f)moving++;Check(!float.IsNaN(p.x)&&!float.IsNaN(p.y)&&!float.IsNaN(p.z),"particle integration remains finite");}
            Check(moving<fluid.ParticleCount/4,"most settled drops remain adhered instead of creeping into pools");
            Check(Mathf.Abs(blood.Remaining-6)<.0001f,"motion alone does not create or drain blood");
            var paused=fluid.GetParticlePosition(0);blood.Tick(0);Check(paused==fluid.GetParticlePosition(0),"pause freezes physical particle positions");
            for(int tick=0;tick<300;tick++)blood.Tick(.1f);
            blood.Tick(0);CavityBloodScatterChecks.Run(fluid,Check);Capture("../scattered-settled.png");
            var stationary=fluid.GetParticlePosition(0);
            for(int tick=0;tick<100;tick++)
            {blood.RemoveAt(frame.TransformPoint(stationary),profile.suctionRadius,profile.suctionRate*.1f,out _);blood.Tick(.1f);}
            Check(blood.Removed>0&&blood.Removed/blood.Initial<.2f,"ten seconds of stationary suction clears local drops without draining the scattered field");
            File.WriteAllText("../scattered-suction.txt",$"After 30 seconds settling, 10 seconds stationary suction removed {blood.Removed/blood.Initial:P2} of the initial blood.");
            blood.Tick(0);Capture("../scattered-stationary-suction.png");
            blood.Reset();blood.SetVisible(true);for(int tick=0;tick<30;tick++)blood.Tick(1f/30);
            var first=fluid.GetParticlePosition(0);int region=fluid.GetParticleRegion(0),far=(region+3)%6;float farAmount=blood.Pockets[far].remaining;
            int count=fluid.ParticleCount;float removed=blood.RemoveAt(frame.TransformPoint(first),.015f,.15f,out var state);
            if(state==SuctionState.Obstructed)
            {
                var a=(CavityBloodAnatomy)typeof(CavityBloodLiquid).GetField("anatomy",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(fluid);
                var info=new System.Text.StringBuilder($"particle={first.ToString("F6")} support={a.Sample(first.x,first.z,out var sampleNormal)} normal={sampleNormal}\n");
                var ray=new Ray(frame.TransformPoint(new Vector3(first.x,.5f,first.z)),-frame.up);
                foreach(var c in access.BloodSurfaces)
                {
                    bool front=c.Raycast(ray,out var h,1);info.Append(c.name+" front="+front+(front?" y="+frame.InverseTransformPoint(h.point).y+" normal="+frame.InverseTransformDirection(h.normal):""));
                    bool was=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;bool back=c.Raycast(ray,out h,1);Physics.queriesHitBackfaces=was;
                    info.AppendLine(" both="+back+(back?" y="+frame.InverseTransformPoint(h.point).y:""));
                }
                File.WriteAllText("../particle-contact-diagnostic.txt",info.ToString());
                var port=frame.TransformPoint(first);bool previousFaces=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
                foreach(var organ in access.ProtectedOrgans)
                {
                    if(!organ||!organ.enabled||!organ.bounds.Contains(port))continue;
                    var direction=-frame.up;float reach=organ.bounds.size.magnitude+.01f;var origin=port-direction*reach;int crossings=0;
                    info.AppendLine("Parity "+organ.name+" port="+frame.InverseTransformPoint(port));
                    while(reach>.0001f&&crossings<64&&organ.Raycast(new Ray(origin,direction),out var hit,reach-.0001f))
                    {info.AppendLine(" hit="+frame.InverseTransformPoint(hit.point)+" normal="+hit.normal+" remaining="+reach+" distance="+hit.distance);float advance=hit.distance+.00002f;origin+=direction*advance;reach-=advance;crossings++;}
                    info.AppendLine(" crossings="+crossings);
                }
                Physics.queriesHitBackfaces=previousFaces;File.WriteAllText("../particle-contact-diagnostic.txt",info.ToString());
            }
            Check(removed>0&&state==SuctionState.Fluid&&fluid.ParticleCount<count,$"actual particles disappear when collected by suction: state={state}, removed={removed}, first={first}, setup={setup}, simulation={simulation}, vertices={vertices.Length}");
            Check(Mathf.Abs(blood.Pockets[far].remaining-farAmount)<.00001f,"local suction leaves a distant blood patch untouched");
            Check(Mathf.Abs(blood.Initial+blood.Added-blood.Removed-blood.Remaining-blood.Spilled)<.0001f,"particle consumption conserves the amount of blood");
            blood.Tick(0);Capture("../particle-local-drain.png");
            var attract=Vector3.zero;bool openPort=false;
            for(int probe=0;probe<fluid.ParticleCount;probe++)
            {
                attract=fluid.GetParticlePosition(probe)+Vector3.up*.018f;
                float contact=blood.RemoveAt(frame.TransformPoint(attract),.01f,profile.suctionRate/30,out state);
                if(state==SuctionState.Fluid&&contact==0){openPort=true;break;}
            }
            Check(openPort,"an unobstructed port can reach a drop above its direct capture radius");float before=blood.Removed;
            for(int tick=0;tick<45;tick++)
            {blood.RemoveAt(frame.TransformPoint(attract),.01f,profile.suctionRate/30,out state);blood.Tick(1f/30);}
            Check(blood.Removed>before,"nearby particles flow upward into the suction ports and are then collected");
            Capture("../particle-suction.png");
            var colliderHost=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.Object.DestroyImmediate(colliderHost.GetComponent<BoxCollider>());
            var collider=colliderHost.AddComponent<MeshCollider>();collider.sharedMesh=colliderHost.GetComponent<MeshFilter>().sharedMesh;
            var inside=fluid.GetParticlePosition(0);colliderHost.transform.SetPositionAndRotation(frame.TransformPoint(inside),frame.rotation);colliderHost.transform.localScale=Vector3.one*.035f;
            access.ProtectedOrgans.Add(collider);Physics.SyncTransforms();before=blood.Removed;
            blood.RemoveAt(colliderHost.transform.position,.005f,.1f,out state);Check(state==SuctionState.Obstructed&&blood.Removed==before,"solid tissue still obstructs immersed ports");
            access.ProtectedOrgans.Remove(collider);colliderHost.SetActive(false);
            // Visit actual droplets; a point in empty space cannot remove a distant pool.
            blood.RemoveAt(frame.TransformPoint(new Vector3(1,1,1)),.015f,1,out state);Check(state==SuctionState.Air,"air cannot collect remote particle blood");
            int visits=0;
            while(blood.RemainingFraction>.38f&&fluid.ParticleCount>0&&visits++<500)
            {
                int index=(visits*29)%fluid.ParticleCount;var point=fluid.GetParticlePosition(index);
                blood.RemoveAt(frame.TransformPoint(point),.025f,Mathf.Max(0,blood.Remaining-blood.Initial*.38f),out state);
            }
            Check(profile.DrainageTargetMet(blood.RemainingFraction)&&blood.RemainingFraction>.37f,"60% goal can be reached by visiting scattered droplets, leaving residual particles");
            blood.Tick(0);Capture("../particle-residual.png");
            float sum=0;for(int i=0;i<fluid.ParticleCount;i++)sum+=fluid.GetParticleAmount(i);
            Check(Mathf.Abs(sum-blood.Remaining)<.0001f,"remaining amount is the sum of remaining physical particles");
            blood.AddBlood(fluid.GetParticlePosition(0),.03f);Check(Mathf.Abs(blood.Initial+blood.Added-blood.Removed-blood.Remaining-blood.Spilled)<.0001f,"live inflow is represented by new particle mass");
            blood.Reset();Check(fluid.ParticleCount==profile.bloodParticleCount&&blood.RemainingFraction==1&&blood.Removed==0&&blood.Added==0,"restart restores the particle distribution and ledger");
            foreach(var m in ShaderUtil.GetShaderMessages(Shader.Find("Surgery/Cavity Blood Liquid")))Check(m.severity!=UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,"particle surface shader compiles");
            blood.Reset();blood.SetVisible(true);var thickStart=new Vector3[fluid.ParticleCount];
            for(int i=0;i<thickStart.Length;i++)thickStart[i]=fluid.GetParticlePosition(i);
            var thinProfile=ScriptableObject.CreateInstance<DclScenarioProfile>();thinProfile.bloodViscosity=12;thinProfile.bloodSurfaceAdhesion=0;thinProfile.organBloodDecals=thinProfile.organBloodStaining=false;
            var thin=new CavityBloodReservoir(access,art,thinProfile);thin.SetVisible(true);var thinStart=new Vector3[thin.Liquid.ParticleCount];
            for(int i=0;i<thinStart.Length;i++)thinStart[i]=thin.Liquid.GetParticlePosition(i);
            for(int i=0;i<60;i++){blood.Tick(1f/60);thin.Tick(1f/60);}
            float thickDrift=0,thinDrift=0;
            for(int i=0;i<thickStart.Length;i++)thickDrift+=Vector3.Distance(thickStart[i],fluid.GetParticlePosition(i));
            for(int i=0;i<thinStart.Length;i++)thinDrift+=Vector3.Distance(thinStart[i],thin.Liquid.GetParticlePosition(i));
            thickDrift/=thickStart.Length;thinDrift/=thinStart.Length;
            File.WriteAllText("../thickness-comparison.txt",$"Mean particle displacement over 1 second: thick viscosity=36, adhesion=0.85: {thickDrift:F6} m; thin viscosity=12, adhesion=0: {thinDrift:F6} m. Actual patient surfaces; conserved quantities, no suction.");
            Check(thickDrift<thinDrift,"thicker adhering blood drifts less than thin blood on actual organs");
            Check(Mathf.Abs(blood.Remaining-6)<.0001f&&Mathf.Abs(thin.Remaining-6)<.0001f,"both fluid presets conserve their initial blood mass");
            thin.Dispose();blood.Dispose();fluid.Dispose();
            File.WriteAllText("../particle-results.txt",$"PASS: {assertions} checks. Actual patient FBX and anatomy; particle gravity/relaxation, local collection, distant pool retention, suction attraction, no authored container, pause, conservation, inflow, 60% completion, reset and native buffer disposal. Setup {setup:0.00}s; 1s simulation+reconstruction {simulation:0.00}s on this Editor host (not headset performance). Initial particles={profile.bloodParticleCount}; initial surface vertices={vertices.Length}; moving particles={moving}.");
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText("../particle-results.txt","FAIL: "+e);Debug.LogException(e);EditorApplication.Exit(1);}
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
        var c=Camera.main;var rt=new RenderTexture(1200,1000,24);rt.Create();c.targetTexture=rt;c.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1200,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1000),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());
        c.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);
    }
}

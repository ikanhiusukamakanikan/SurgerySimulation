#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;

namespace Surgery
{
    // Uses actual Meta select/move events, the velocity transformer, Unity physics,
    // and ScalpelCutter.LateUpdate. Direct calls to Stroke alone miss grab regressions.
    public sealed class ScalpelContactPlayChecks : MonoBehaviour
    {
        int assertions;
        void Check(bool condition,string reason){assertions++;if(!condition)throw new Exception(reason);}
        IEnumerator Start()
        {
            var tests=Run();
            while(true)
            {
                bool more;
                try{more=tests.MoveNext();}
                catch(Exception e){Debug.LogException(e);File.WriteAllText("Library/scalpel-contact-checks.txt","FAIL: "+e);if(Application.isBatchMode)EditorApplication.Exit(1);yield break;}
                if(!more)break;yield return tests.Current;
            }
            string result="PASS: "+assertions+" checks: held trigger colliders, solid restoration on release, tangent cutting, uncuttable bone, swept interior, cold-cache stroke replay and release gating.";
            File.WriteAllText("Library/scalpel-contact-checks.txt",result);Debug.Log(result);
            if(Application.isBatchMode)EditorApplication.Exit(0);
        }
        IEnumerator Run()
        {
            var profile=ScriptableObject.CreateInstance<TissueProfile>();profile.requiredTravel=0.0003f;
            profile.maximumIndentation=0.001f;profile.deformationRadius=0.008f;
            var hard=ScriptableObject.CreateInstance<TissueProfile>();hard.cutResistance=1;hard.maximumIndentation=0;
            var human=new GameObject("Contact test anatomy");
            var skin=GameObject.CreatePrimitive(PrimitiveType.Cube);skin.name="Contact skin";skin.transform.SetParent(human.transform);skin.transform.localScale=new Vector3(0.16f,0.03f,0.12f);skin.transform.position=new Vector3(0,1,0);Destroy(skin.GetComponent<BoxCollider>());
            var bone=GameObject.CreatePrimitive(PrimitiveType.Cube);bone.name="Hard test";bone.transform.SetParent(human.transform);bone.transform.localScale=new Vector3(0.16f,0.03f,0.12f);bone.transform.position=new Vector3(0.4f,1,0);Destroy(bone.GetComponent<BoxCollider>());bone.AddComponent<CuttableTissue>().profileOverride=hard;
            var manager=new GameObject("Contact test system").AddComponent<SurgeryCuttingSystem>();manager.humanModel=human.transform;manager.defaultTissue=profile;manager.bone=hard;
            manager.maximumPiecesPerSession=4;manager.maximumActivePieces=4;manager.minimumFragmentArea=0;
            var go=new GameObject("Contact test scalpel");go.SetActive(false);go.transform.position=new Vector3(-0.04f,1.055f,0);
            var rb=go.AddComponent<Rigidbody>();rb.useGravity=false;rb.mass=0.04f;
            var trigger=go.AddComponent<BoxCollider>();trigger.size=Vector3.one*0.02f;trigger.isTrigger=true;
            var grab=go.AddComponent<Grabbable>();grab.InjectOptionalRigidbody(rb);grab.InjectOptionalThrowWhenUnselected(false);
            var cutter=go.AddComponent<ScalpelCutter>();cutter.cuttingSystem=manager;cutter.grabbable=grab;
            cutter.bladeHeel=new GameObject("Heel").transform;cutter.bladeHeel.SetParent(go.transform,false);cutter.bladeHeel.localPosition=new Vector3(0,0,-0.012f);
            cutter.bladeTip=new GameObject("Tip").transform;cutter.bladeTip.SetParent(go.transform,false);cutter.bladeTip.localPosition=new Vector3(0,0,0.012f);
            go.SetActive(true);yield return null;
            Check(!rb.isKinematic&&go.GetComponent<GrabFreePhysicsTransformer>(),"grab must use dynamic physics transformer");
            Check(go.GetComponentsInChildren<Collider>().Any(c=>!c.isTrigger),"blade needs a solid collider separate from the grab trigger");
            var pose=new Pose(go.transform.position,Quaternion.identity);
            // Reproduce a selection arriving while the procedure has frozen the tool.
            rb.isKinematic=true;
            grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Hover,pose));
            grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Select,pose));
            Check(!rb.isKinematic,"selecting a frozen scalpel restores dynamic physics before movement");
            Check(go.GetComponentsInChildren<Collider>().All(c=>c.isTrigger),"held scalpel makes the blade and handle triggers");
            for(int i=0;i<60;i++)
            {
                pose.position=new Vector3(-0.04f,Mathf.Lerp(1.055f,1.005f,Mathf.Clamp01(i/30f)),0);
                grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Move,pose));yield return new WaitForFixedUpdate();
            }
            var skinTissue=skin.GetComponent<CuttableTissue>();
            Check(cutter.IsHeld&&grab.GrabPoints.Count==1,"real Meta select drives held gating");
            Check(skin.GetComponent<MeshCollider>()&&skin.GetComponent<MeshCollider>().enabled,"approaching tool prewarms body collider");
            Check(rb.position.y<1.012f,"held scalpel can pass through skin without physical blocking (y="+rb.position.y+")");
            int cuts=0;manager.onCut.AddListener(()=>cuts++);
            for(int i=0;i<100;i++)
            {
                pose.position=new Vector3(Mathf.Lerp(-0.04f,0.04f,i/99f),1.0145f,0);
                grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Move,pose));yield return new WaitForFixedUpdate();
            }
            Check(cuts>0&&skinTissue.edited,"a held trigger blade still cuts when moved along the skin surface (last="+skinTissue.LastCutResult+", y="+rb.position.y+")");
            grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Unselect,pose));yield return null;Check(!cutter.IsHeld,"release disables cutting");
            Check(!go.transform.Find("Blade Collision").GetComponent<Collider>().isTrigger&&trigger.isTrigger,"release restores the solid blade and preserves the original grab trigger");
            // Reset tool outside a separate hard surface and press against it.
            rb.position=new Vector3(0.4f,1.06f,0);rb.linearVelocity=Vector3.zero;yield return new WaitForFixedUpdate();
            pose=new Pose(rb.position,Quaternion.identity);grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Select,pose));
            for(int i=0;i<65;i++){pose.position=new Vector3(0.4f,Mathf.Lerp(1.06f,0.99f,Mathf.Clamp01(i/30f)),0);grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Move,pose));yield return new WaitForFixedUpdate();}
            Check(rb.position.y<1.013f&&!bone.GetComponent<CuttableTissue>().edited,"held blade can pass through bone while the cutting system keeps bone uncut");
            grab.ProcessPointerEvent(new PointerEvent(321,PointerEventType.Unselect,pose));
            // Triangle lies inside the swept quad, away from the current edge and both tip paths.
            var small=new Mesh();small.vertices=new[]{new Vector3(-0.002f,0,-0.002f),new Vector3(0.002f,0,-0.002f),new Vector3(0,0,0.002f)};small.triangles=new[]{0,1,2};small.RecalculateNormals();
            var target=new GameObject("Interior sweep triangle");target.AddComponent<MeshFilter>().sharedMesh=small;target.AddComponent<MeshRenderer>().sharedMaterial=skin.GetComponent<MeshRenderer>().sharedMaterial;
            var tissue=target.AddComponent<CuttableTissue>();tissue.Configure(manager);tissue.Prepare();
            var oldHeel=new Vector3(-0.03f,0,-0.02f);var oldTip=new Vector3(0.03f,0,-0.02f);var heel=new Vector3(-0.03f,0,0.02f);var tip=new Vector3(0.03f,0,0.02f);var sweep=BladeVolume.Sweep(oldHeel,oldTip,heel,tip,Vector3.up,manager.kerfWidth);
            var query=sweep.bounds;query.Expand(manager.contactRadius*2);
            Check(tissue.Contact(heel,tip,oldHeel,oldTip,query,out _,out _,out _,out _),"middle of swept blade quad must detect a small triangle");
            // Force a cold-cache delay while another topology job is reserved.
            var dense=GameObject.CreatePrimitive(PrimitiveType.Sphere);dense.transform.position=new Vector3(2,1,0);dense.transform.localScale=Vector3.one*0.05f;
            var cold=dense.AddComponent<CuttableTissue>();cold.Configure(manager);Check(manager.TryBeginJob(),"test can reserve background worker");
            var coldPoint=new Vector3(2,1.025f,0);oldHeel=coldPoint+new Vector3(-0.004f,0,-0.002f);oldTip=coldPoint+new Vector3(0.004f,0,-0.002f);heel=oldHeel+Vector3.forward*0.004f;tip=oldTip+Vector3.forward*0.004f;
            var coldBlade=BladeVolume.Sweep(oldHeel,oldTip,heel,tip,Vector3.up,0.0012f);query=coldBlade.bounds;query.Expand(0.008f);
            Check(cold.Contact(heel,tip,oldHeel,oldTip,query,out var cp,out var cn,out var pr,out _),"first contact is detected while worker is unavailable");
            cold.Stroke(coldBlade.ReachContact(cp,0.008f,0.0006f),cp,cn,Vector3.forward*0.004f,pr);manager.EndJob();
            float deadline=Time.realtimeSinceStartup+4;
            while(!cold.edited&&Time.realtimeSinceStartup<deadline){cold.Prepare();cold.PollJobs();yield return null;}
            Check(cold.edited,"first cold-cache stroke is replayed after preparation");
            // Clean up play-test objects in interactive runs.
            Destroy(go);Destroy(human);Destroy(manager.gameObject);Destroy(target);Destroy(dense);Destroy(small);Destroy(profile);Destroy(hard);
        }
    }
}
#endif

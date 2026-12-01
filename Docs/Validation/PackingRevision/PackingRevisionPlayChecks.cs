using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Surgery;
using UnityEngine;

public sealed class PackingRevisionPlayChecks:MonoBehaviour
{
    readonly System.Text.StringBuilder report=new System.Text.StringBuilder();int assertions;
    void Check(bool value,string message){assertions++;report.AppendLine((value?"PASS: ":"FAIL: ")+message);if(!value)throw new Exception(message);}
    static void Set(object target,string property,object value)=>target.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
    IEnumerator Start()
    {
        var routine=Run();
        while(true)
        {
            object current;
            try{if(!routine.MoveNext())break;current=routine.Current;}
            catch(Exception e){report.AppendLine(e.ToString());File.WriteAllText("Library/packing-revision-checks.txt",report.ToString());Debug.LogException(e);UnityEditor.EditorApplication.Exit(1);yield break;}
            yield return current;
        }
        report.AppendLine("PASS: "+assertions+" actual-patient/Meta XR checks; phase-1 blood at 50%, partial and rotated overlap, duplicate rejection, locked grabs and poses, moving organs, all quadrants, compression, pause and restart.");
        File.WriteAllText("Library/packing-revision-checks.txt",report.ToString());UnityEditor.EditorApplication.Exit(0);
    }
    void Release(DclPackingSystem packing,DclPackingPad pad,Transform anchor,Vector3 half,float coverage,Quaternion rotation,bool compression=false)
    {
        pad.gameObject.SetActive(true);pad.item.simulateHeld=false;
        pad.GetComponent<Rigidbody>().isKinematic=true;
        var start=anchor.position;
        pad.transform.SetPositionAndRotation(start,rotation);
        float low=0,high=half.x*4;
        for(int i=0;i<25;i++)
        {
            float offset=(low+high)*.5f;pad.transform.position=start+anchor.TransformVector(Vector3.right*offset);
            float overlap=DclPackingEvaluator.ContactOverlap(pad.ContactCollider,anchor,half,.006f);
            if(overlap>coverage)low=offset;else high=offset;
        }
        pad.EnteredField=pad.WasHeld=true;
        for(int i=0;i<14;i++)packing.Tick(.05f,!compression,compression,false,null);
    }
    IEnumerator Run()
    {
        var model=Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets/3D/FBX/HumanModel.fbx"));
        model.transform.SetPositionAndRotation(new Vector3(.01f,1.78f,1.2f),Quaternion.Euler(-90,0,0));model.transform.localScale=new Vector3(1.48f,1.7f,1.7f);
        var profile=Instantiate(Resources.Load<DclScenarioProfile>("Dcl/Default Scenario"));var art=new DclArt();
        var cutting=gameObject.AddComponent<SurgeryCuttingSystem>();cutting.enabled=false;cutting.humanModel=model.transform;cutting.enableBleeding=false;
        cutting.skin=cutting.defaultTissue=cutting.bone=ScriptableObject.CreateInstance<TissueProfile>();
        var access=new AbdominalAccessController(art,profile);access.Build(model.transform,cutting,transform);Physics.SyncTransforms();
        var blood=new CavityBloodReservoir(access,art,profile);
        var ownerGo=new GameObject("Inactive scenario owner");ownerGo.SetActive(false);var owner=ownerGo.AddComponent<DclScenarioController>();owner.enabled=false;owner.profile=profile;owner.cuttingSystem=cutting;owner.bypassUiForChecks=true;
        var recorder=new DclSessionRecorder();recorder.Begin(profile,DclMode.Training,DclLanguage.Indonesian);
        Set(owner,"Access",access);Set(owner,"Reservoir",blood);Set(owner,"Recorder",recorder);Set(owner,"Ready",true);
        Check(!blood.Decals.Visible&&blood.Staining.Strength==0,"briefing has no blood presentation");owner.StartProcedure();
        Check(owner.Phase==DclPhase.Incision&&blood.Decals.Visible&&blood.Liquid.SurfaceMesh.vertexCount>0,"actual StartProcedure enables liquid and splatter during phase 1");
        Check(Mathf.Abs(blood.Staining.Strength-.5f)<.001f&&Mathf.Abs(blood.Decals.StainOpacity-.5f)<.001f,"phase 1 begins with 50% redness and splatter strength");Set(owner,"Ready",false);
        Check(Mathf.Abs(CavityBloodStaining.EvaluateBloodiness(profile,.4f)-.2f)<.001f,"drainage target leaves 20% residual bloodiness");
        var anatomy=new DclTraumaAnatomy(model.transform,access,art,profile);var packing=new DclPackingSystem(access,anatomy,art,profile);
        access.SetExposureWidth(.17f);access.SetOpening(1);packing.ShowPacking();anatomy.Request(0);anatomy.Tick(1);Physics.SyncTransforms();
        var target=anatomy.PackingTargets[0];var first=packing.Pads[0];
        Release(packing,first,target.anchor,target.halfSize,.46f,Quaternion.AngleAxis(70,target.anchor.up)*target.anchor.rotation);
        Check(first.evidence.effective&&first.Locked&&first.evidence.overlap>.45f&&first.evidence.overlap<.48f,"46% overlap at 70 degrees yaw is effective and locked");
        Check(first.evidence.angleError>60&&first.evidence.positionErrorMm>5,"placement does not require the exact ghost rotation or position");
        Check(!first.item.grabbable.enabled&&!first.GetComponent<Oculus.Interaction.GrabInteractable>().enabled&&!first.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>().enabled,"effective pad disables actual hand/controller/grabbable interactions");
        var releasePosition=first.transform.position;var releaseRotation=first.transform.rotation;int placements=first.evidence.placements;
        first.item.simulateHeld=true;first.transform.position+=access.Frame.right*.1f;first.GetComponent<Rigidbody>().isKinematic=false;yield return null;
        Check(!first.item.IsHeld&&first.Locked&&Vector3.Distance(first.transform.position,releasePosition)<.0001f&&Quaternion.Angle(first.transform.rotation,releaseRotation)<.01f,"accidental grab and movement cannot displace the effective pad");
        packing.Tick(.05f,true,false,false,null);Check(first.evidence.effective&&first.evidence.placements==placements&&target.occupant==0,"locked placement remains effective and counted once");first.item.simulateHeld=false;
        var rejected=packing.Pads[1];Release(packing,rejected,anatomy.PackingTargets[1].anchor,anatomy.PackingTargets[1].halfSize,.35f,anatomy.PackingTargets[1].anchor.rotation);
        Check(!rejected.evidence.effective&&!rejected.Locked,"35% overlap remains ineffective and movable");
        var duplicate=packing.Pads[2];Release(packing,duplicate,target.anchor,target.halfSize,.8f,target.anchor.rotation);
        Check(!duplicate.evidence.effective&&target.occupant==0,"a second pad cannot replace an occupied ghost");
        packing.Suspend();yield return null;Check(!first.gameObject.activeSelf&&first.Locked,"suspending keeps accepted placement locked");packing.Resume();yield return null;
        Check(first.Locked&&Vector3.Distance(first.transform.position,releasePosition)<.001f,"resuming preserves the released pad pose");
        var localPosition=first.transform.localPosition;anatomy.Request(1);anatomy.Tick(1);packing.Tick(.05f,true,false,false,null);
        Check(first.evidence.effective&&first.transform.localPosition==localPosition,"effective pad follows its supporting organ during assistant exposure changes");
        packing.Reset();Check(!first.Locked&&first.item.grabbable.enabled&&first.GetComponent<Oculus.Interaction.GrabInteractable>().enabled&&first.GetComponent<Oculus.Interaction.HandGrab.HandGrabInteractable>().enabled,"restart unlocks the pad and restores all XR grab components");
        Check(!first.GetComponent<Rigidbody>().isKinematic&&first.GetComponent<Rigidbody>().useGravity,"restart restores movable pad physics");
        packing.ShowPacking();int index=0;
        foreach(var slot in anatomy.PackingTargets)
        {
            anatomy.Request(slot.quadrant);anatomy.Tick(1);Physics.SyncTransforms();
            var pad=packing.Pads[index++];Release(packing,pad,slot.anchor,slot.halfSize,.46f,Quaternion.AngleAxis(65,slot.anchor.up)*slot.anchor.rotation);
            Check(pad.evidence.effective&&pad.Locked,"partial rotated contact fills quadrant "+slot.quadrant+" slot "+slot.anchor.name);
        }
        Check(packing.Complete&&Array.TrueForAll(packing.Counts,c=>c==profile.padsPerQuadrant),"all quadrants complete with partial rotated overlaps");
        anatomy.Request(0,true);anatomy.Tick(1);packing.ShowCompression();var compression=packing.Pads[profile.padsPerQuadrant*4];
        Release(packing,compression,anatomy.LiverWound,new Vector3(.029f,.007f,.0215f),.46f,Quaternion.AngleAxis(65,anatomy.LiverWound.up)*anatomy.LiverWound.rotation,true);
        Check(compression.evidence.effective&&compression.evidence.compression&&compression.Locked&&packing.CompressionEffective,"partial contact also locks a spare pad used for hepatic compression");
        Check(packing.Complete,"initial effective packing survives later compression and organ movement");
        Check(!packing.AnyHeld,"locked pads never block phase completion as held instruments");
        packing.Reset();anatomy.Dispose();packing.Dispose();blood.Dispose();access.Restore(true);art.Dispose();
    }
}

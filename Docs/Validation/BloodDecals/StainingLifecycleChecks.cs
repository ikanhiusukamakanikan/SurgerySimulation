using System;
using System.Collections;
using System.IO;
using Surgery;
using UnityEngine;

public sealed class StainingLifecycleChecks:MonoBehaviour
{
    int assertions;
    void Check(bool value,string message){assertions++;if(!value)throw new Exception(message);}
    IEnumerator Start()
    {
        var routine=Run();
        while(true)
        {
            object current;
            try{if(!routine.MoveNext())break;current=routine.Current;}
            catch(Exception e){File.WriteAllText("../staining-lifecycle-results.txt","FAIL: "+e);Debug.LogException(e);UnityEditor.EditorApplication.Exit(1);yield break;}
            yield return current;
        }
        File.WriteAllText("../staining-lifecycle-results.txt","PASS: "+assertions+" play-mode assertions: per-material and renderer-wide property blocks, original alpha/material preservation, parent disable/enable, multi-material changes, configurable endpoints and disposal.");UnityEditor.EditorApplication.Exit(0);
    }
    IEnumerator Run()
    {
        var profile=ScriptableObject.CreateInstance<DclScenarioProfile>();var access=new AbdominalAccessController(null,profile);
        var organ=GameObject.CreatePrimitive(PrimitiveType.Cube);var renderer=organ.GetComponent<MeshRenderer>();
        var collider=organ.AddComponent<MeshCollider>();collider.sharedMesh=organ.GetComponent<MeshFilter>().sharedMesh;access.BloodSurfaces.Add(collider);
        var a=new Material(Shader.Find("Universal Render Pipeline/Lit"));var b=new Material(a);a.SetColor("_BaseColor",new Color(.5f,.3f,.2f,.7f));b.SetColor("_BaseColor",new Color(.4f,.2f,.1f,.6f));renderer.sharedMaterials=new[]{a,b};
        var wide=new MaterialPropertyBlock();wide.SetColor("_BaseColor",new Color(.6f,.4f,.3f,.8f));wide.SetFloat("_Extra",.66f);renderer.SetPropertyBlock(wide);
        var indexed=new MaterialPropertyBlock();indexed.SetColor("_BaseColor",new Color(.4f,.2f,.1f,.6f));indexed.SetFloat("_Extra",.37f);renderer.SetPropertyBlock(indexed,1);
        var parent=new GameObject("Session lifetime");var root=new GameObject("Runtime organ staining");root.transform.SetParent(parent.transform);
        var staining=root.AddComponent<CavityBloodStaining>();staining.Configure(access,profile);staining.SetVisible(true);staining.Tick(.7f);
        var read=new MaterialPropertyBlock();renderer.GetPropertyBlock(read,0);
        Check(Mathf.Abs(read.GetColor("_BaseColor").a-.8f)<.001f&&read.GetFloat("_Extra")==.66f,"renderer-wide overrides and alpha survive tinting");
        renderer.GetPropertyBlock(read,1);Check(read.GetColor("_BaseColor").a==.6f&&read.GetFloat("_Extra")==.37f,"indexed overrides and alpha survive tinting");
        Check(renderer.sharedMaterials[0]==a&&renderer.sharedMaterials[1]==b&&a.GetColor("_BaseColor").g==.3f,"shared anatomy materials stay unchanged");
        parent.SetActive(false);yield return null;
        renderer.GetPropertyBlock(read,0);Check(read.isEmpty,"session disable removes temporary indexed overrides");
        renderer.GetPropertyBlock(read,1);Check(read.GetColor("_BaseColor")==indexed.GetColor("_BaseColor")&&read.GetFloat("_Extra")==.37f,"session disable restores original indexed overrides");
        renderer.GetPropertyBlock(read);Check(read.GetColor("_BaseColor")==wide.GetColor("_BaseColor"),"session disable preserves renderer-wide overrides");
        parent.SetActive(true);yield return null;
        renderer.GetPropertyBlock(read,0);Check(!read.isEmpty&&Mathf.Abs(staining.Strength-.35f)<.001f,"session enable resumes current clearance level");
        renderer.sharedMaterials=new[]{a,b,a};staining.Tick(.4f);renderer.GetPropertyBlock(read,2);
        Check(read.GetColor("_BaseColor").g>.3f&&read.GetFloat("_Extra")==.66f,"new cut material slots receive staining and existing overrides");
        var interior=read.GetColor("_BaseColor");renderer.sharedMaterials=new[]{a,b};staining.Tick(.4f);
        renderer.sharedMaterials=new[]{a,b,a};staining.Tick(.4f);renderer.GetPropertyBlock(read,2);
        Check(read.GetColor("_BaseColor")==interior,"resetting and repeating a cut does not compound staining on interior material slots");
        profile.initialOrganBloodiness=.8f;profile.residualOrganBloodiness=.2f;staining.Tick(1);Check(Mathf.Abs(staining.Strength-.8f)<.001f,"initial bloodiness is configurable");
        staining.Tick(0);Check(Mathf.Abs(staining.Strength-.2f)<.001f,"residual bloodiness is configurable and bounded after full drainage");
        staining.Dispose();yield return null;
        renderer.GetPropertyBlock(read,0);Check(read.isEmpty,"disposal removes temporary indexed overrides");
        renderer.GetPropertyBlock(read,1);Check(read.GetColor("_BaseColor")==indexed.GetColor("_BaseColor"),"disposal restores original indexed material overrides");
    }
}

#if UNITY_EDITOR
public static class StainingLifecycleEntry
{
    public static void Run(){UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);new GameObject("Organ staining lifecycle checks").AddComponent<StainingLifecycleChecks>();UnityEditor.EditorApplication.isPlaying=true;}
}
#endif

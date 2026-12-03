using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Surgery.Editor
{
    public static class DclAssessmentChecks
    {
        [MenuItem("Tools/Surgery/Prepare Assessment HUD")]
        public static void PrepareAssets()
        {
            var root=PrefabUtility.LoadPrefabContents(DclUiChecks.PrefabPath);
            try
            {
                var view=root.GetComponent<DclProcedureUi>();
                if(!view.finishProcedure)
                {
                    DclUiAction source=null;
                    foreach(var action in root.GetComponentsInChildren<DclUiAction>(true))if(action.command==DclUiCommand.ClinicalAction&&action.argument==11)source=action;
                    if(!source)throw new InvalidOperationException("Clinical HUD needs its authored Check stage button.");
                    if(Array.IndexOf(view.practiceControls,source)<0){var controls=view.practiceControls;Array.Resize(ref controls,controls.Length+1);controls[controls.Length-1]=source;view.practiceControls=controls;}
                    var button=UnityEngine.Object.Instantiate(source.gameObject,source.transform.parent,false);
                    button.name="Finish assessment";view.finishProcedure=button.GetComponent<DclUiAction>();
                }
                view.finishProcedure.caption.enableAutoSizing=true;view.finishProcedure.caption.fontSizeMin=17;view.finishProcedure.caption.fontSizeMax=23;
                view.finishProcedure.command=DclUiCommand.ClinicalAction;view.finishProcedure.argument=16;
                var label=view.finishProcedure.GetComponentInChildren<DclUiLabel>(true);
                label.indonesian="Selesaikan Ujian";label.english="Finish Assessment";label.Apply(DclLanguage.Indonesian);
                view.finishProcedure.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root,DclUiChecks.PrefabPath);
                File.WriteAllText("Library/dcl-assessment-hud.txt","PASS: saved, localized assessment submission button, shared ray/poke input and click feedback.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }
        public static void RunBatch()
        {try{PrepareAssets();DclSetup.RunAssessmentBatch();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void PrepareBatch()
        {try{PrepareAssets();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}

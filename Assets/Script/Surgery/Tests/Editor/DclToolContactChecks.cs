using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Surgery.Editor
{
    public static class DclToolContactChecks
    {
        [MenuItem("Tools/Surgery/Run DCL Tool Contact Checks")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before running contact checks.");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets/3D/FBX/HumanModel.fbx");
            if(!model)throw new InvalidOperationException("Assign the authored HumanModel.fbx before running the patient contact fixture.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Contact fixture audio listener").AddComponent<AudioListener>();
            var patient=UnityEngine.Object.Instantiate(model).transform;
            patient.SetPositionAndRotation(new Vector3(0.01f,1.78f,1.2f),Quaternion.Euler(-90,0,0));patient.localScale=new Vector3(1.48f,1.7f,1.7f);
            new GameObject("DCL tool contact regression").AddComponent<DclToolContactPlayChecks>().patient=patient;
            EditorApplication.EnterPlaymode();
        }
    }
}

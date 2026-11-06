using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Surgery.Editor
{
    public static class ScalpelContactCheckRunner
    {
        [MenuItem("Tools/Surgery/Run Grab Collision Checks")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)return;
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            new GameObject("Grab collision regression checks").AddComponent<ScalpelContactPlayChecks>();
            EditorApplication.isPlaying=true;
        }
    }
}

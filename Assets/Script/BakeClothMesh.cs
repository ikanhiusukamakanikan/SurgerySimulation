#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class BakeClothMesh : EditorWindow
{
    [MenuItem("Tools/Bake Active Cloth Mesh")]
    public static void BakeMesh()
    {
        GameObject activeGO = Selection.activeGameObject;
        if (activeGO == null) return;

        SkinnedMeshRenderer smr = activeGO.GetComponent<SkinnedMeshRenderer>();
        if (smr == null) return;

        Mesh bakedMesh = new Mesh();
        smr.BakeMesh(bakedMesh);

        AssetDatabase.CreateAsset(bakedMesh, "Assets/BakedClothMesh_" + System.DateTime.Now.Ticks + ".asset");
        AssetDatabase.SaveAssets();
        Debug.Log("Cloth mesh baked and saved to Assets folder!");
    }
}
#endif

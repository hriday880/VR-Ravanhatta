using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRRavanhatta;

public static class SetupVRScene
{
    public static string Run()
    {
        const string scenePath = "Assets/Scenes/SampleScene.unity";
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != scenePath)
        {
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        if (GameObject.Find("Ravanhatta") == null)
        {
            var ravPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Prefabs/Ravanhatta.prefab");
            if (ravPrefab != null)
            {
                var inst = PrefabUtility.InstantiatePrefab(ravPrefab) as GameObject;
                if (inst == null) inst = Object.Instantiate(ravPrefab);
                inst.name = "Ravanhatta";
            }
        }

        if (GameObject.Find("Gaj_Bow") == null)
        {
            var bowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Prefabs/Gaj_Bow.prefab");
            if (bowPrefab != null)
            {
                var inst = PrefabUtility.InstantiatePrefab(bowPrefab) as GameObject;
                if (inst == null) inst = Object.Instantiate(bowPrefab);
                inst.name = "Gaj_Bow";
            }
        }

        GameObject mgr = GameObject.Find("VRStageManager");
        if (mgr == null) mgr = new GameObject("VRStageManager");
        var builder = mgr.GetComponent<RavanhattaVRSceneBuilder>();
        if (builder == null) builder = mgr.AddComponent<RavanhattaVRSceneBuilder>();
        builder.BuildSceneNow();

        bool saved = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
        return $"SetupVRScene done. saved={saved}, scene={EditorSceneManager.GetActiveScene().path}";
    }
}

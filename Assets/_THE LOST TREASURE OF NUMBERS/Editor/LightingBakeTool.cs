using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only helper: bakes the lighting of Level1 and Level2 from the Tools menu.
public static class LightingBakeTool
{
    const string Level1 = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level1.unity";
    const string Level2 = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level2.unity";

    [MenuItem("Tools/Lighting/Bake Current Scene")]
    static void BakeCurrent()
    {
        Lightmapping.Bake();
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[LightingBakeTool] Baked " + EditorSceneManager.GetActiveScene().name);
    }

    [MenuItem("Tools/Lighting/Bake Level1 and Level2")]
    static void BakeBoth()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (var path in new[] { Level1, Level2 })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Lightmapping.Bake();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[LightingBakeTool] Baked " + scene.name);
        }
    }
}

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only (nothing here runs in the game).
// Scene 9: the five quiz panels (S9_Q1_UI .. S9_Q5_UI) were children of the stone tablet, which is turned ~25 degrees
// and rises out of the ground – so the panels looked turned and could not be placed freely.
// This moves them (unchanged) under ONE holder "S9_QuizPanels" that stands straight, facing the learner, just in front
// of the raised tablet. Move / rotate / scale only "S9_QuizPanels" and all five panels follow.
// The timeline, the panels' own content and every other object are not changed.
public static class Scene9QuizPanelsStraight
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    internal const string HolderName = "S9_QuizPanels";

    [MenuItem("Tools/Scene 9/Make Quiz Panels Straight + Movable (Level3) %#&q")]   // Ctrl+Shift+Alt+Q
    static void Run()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S9_GuardianQuiz");
        Transform tablet = root != null ? root.transform.Find("S9_StoneTablet") : null;
        if (root == null || tablet == null) { Debug.LogError("[S9 Panels] S9_GuardianQuiz / S9_StoneTablet not found."); return; }
        if (root.transform.Find(HolderName) != null) { Debug.Log("[S9 Panels] Already done – move 'S9_QuizPanels' to place the panels."); return; }

        Transform[] uis = Enumerable.Range(1, 5).Select(i => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == $"S9_Q{i}_UI")).ToArray();
        if (uis.Any(u => u == null)) { Debug.LogError("[S9 Panels] Could not find all of S9_Q1_UI .. S9_Q5_UI."); return; }

        // where the panels are when the tablet has risen (its saved pose is under the ground)
        S8ActivationMotion rise = root.GetComponentsInChildren<S8ActivationMotion>(true).FirstOrDefault(m => m.target == tablet);
        Vector3 tabletUpPos = tablet.position; Quaternion tabletRot = tablet.rotation;
        if (rise != null)
        {
            Transform parent = tablet.parent;
            tabletUpPos = parent.TransformPoint(rise.startLocalPosition + rise.moveBy);
            tabletRot = parent.rotation * Quaternion.Euler(rise.startLocalEuler);
        }
        Vector3 panelUp = tabletUpPos + tabletRot * Vector3.Scale(uis[0].localPosition, tablet.lossyScale);
        Vector3 toLearner = tabletRot * Vector3.back; toLearner.y = 0f; toLearner.Normalize();

        var holder = new GameObject(HolderName).transform;
        Undo.RegisterCreatedObjectUndo(holder.gameObject, "S9 straight panels");
        holder.SetParent(root.transform, false);
        holder.position = panelUp + toLearner * 0.55f;                       // just in front of the (turned) tablet
        holder.rotation = Quaternion.Euler(0f, 180f, 0f);                    // straight: faces the learner, no tilt, no turn

        foreach (Transform ui in uis)
        {
            Vector3 scale = ui.lossyScale;
            Undo.SetTransformParent(ui, holder, "S9 straight panels");
            Undo.RecordObject(ui, "S9 straight panels");
            ui.localPosition = Vector3.zero;
            ui.localRotation = Quaternion.identity;
            ui.localScale = scale;
        }
        Selection.activeGameObject = holder.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[S9 Panels] Done. The 5 quiz panels are under '{HolderName}' at {holder.position}, straight (0, 180, 0). Move it anywhere.");
    }
}

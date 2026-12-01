using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only (nothing here runs in the game).
// Scene 9: makes the stone tablet (S9_StoneTablet, with its stars) stand straight like the quiz panels – facing the
// learner, rotation (0, 180, 0) – and puts the quiz panels flush on its face again (only if you have not moved
// S9_QuizPanels yet). The tablet's rise motion keeps working: its saved start rotation is made straight too.
// To move the whole quiz (tablet + panels + everything) move the root object S9_GuardianQuiz.
public static class Scene9TabletStraight
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    static readonly Quaternion Straight = Quaternion.Euler(0f, 180f, 0f);
    static readonly Vector3 PanelsFirstPlace = new Vector3(-1.311052f, 5.225f, 5.624648f);   // where the panel tool put them

    [MenuItem("Tools/Scene 9/Make Stone Tablet Straight (Level3) %#&w")]   // Ctrl+Shift+Alt+W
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
        Transform slab = tablet != null ? tablet.Find("Slab") : null;
        if (root == null || tablet == null || slab == null) { Debug.LogError("[S9 Tablet] S9_GuardianQuiz / S9_StoneTablet / Slab not found."); return; }
        Transform parent = tablet.parent;
        Quaternion localStraight = Quaternion.Inverse(parent.rotation) * Straight;

        // the tablet itself
        Undo.RecordObject(tablet, "S9 tablet straight");
        tablet.rotation = Straight;

        // its rise motion: start rotation straight too (position / height unchanged)
        S8ActivationMotion rise = root.GetComponentsInChildren<S8ActivationMotion>(true).FirstOrDefault(m => m.target == tablet);
        Vector3 upPos = tablet.position;
        if (rise != null)
        {
            Undo.RecordObject(rise, "S9 tablet straight");
            rise.startLocalEuler = localStraight.eulerAngles;
            upPos = parent.TransformPoint(rise.startLocalPosition + rise.moveBy);
        }

        // panels back flush on the face of the straight tablet – only if they are still where the panel tool put them
        Transform panels = root.transform.Find(Scene9QuizPanelsStraight.HolderName);
        string panelNote = "S9_QuizPanels not found";
        if (panels != null)
        {
            if ((panels.localPosition - PanelsFirstPlace).sqrMagnitude < 0.0004f)
            {
                Vector3 face = new Vector3(0f, slab.localPosition.y + 0.1f, -slab.localScale.z / 2f - 0.07f);
                Undo.RecordObject(panels, "S9 tablet straight");
                panels.position = upPos + Straight * Vector3.Scale(face, tablet.lossyScale);
                panels.rotation = Straight;
                panelNote = "panels placed flush on the tablet face";
            }
            else panelNote = "S9_QuizPanels was already moved by you – left where it is";
        }

        Selection.activeGameObject = tablet.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[S9 Tablet] Done. S9_StoneTablet is straight (0, 180, 0), rise motion updated; {panelNote}.");
    }
}

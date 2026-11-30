using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using static CentreQuestionTimelineBuilder;

// Editor-only builder (nothing here runs in the game).
// Scene 6 – "Complete the Staircase" (S6_06 / S6_07), built ON THE TIMELINE in Level3, after everything already on it.
//
//   S6_06 prompt  -> the missing step glows, question "What comes after 13?" + A. 18 / B. 20 / C. 21 (Activation Tracks)
//   end of S6_06  -> Signal Emitter pauses; learner picks C = 21 (DivisionQuestion, same as Level2 / Scene 5)
//   after click   -> 21 appears on the last step, a golden trail of light climbs the steps one by one,
//                    the upper doorway opens (bright light), stone-mechanism sound, S6_07
//
// Nothing that exists is changed or removed: where the staircase objects must stay ON longer, a new clip is ADDED
// on every Activation Track that already drives them (named "S6CS keep").
public static class Scene6CompleteStaircaseTimelineBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string PrefabPath = UiDir + "S6_After13Question_UI.prefab";
    const string GroupName = "S6 Complete Staircase";
    const string UiName = "S6_After13Question_UI", Step21Name = "S6_Step21", TrailName = "S6_GoldenTrail",
                 DoorName = "S6_DoorwayOpen", SfxName = "S6_Complete_SFX";
    const string Label6 = "S6CS S6_06_PromptAfter13", Label7 = "S6CS S6_07_StaircaseComplete", KeepLabel = "S6CS keep";
    const string Question = "What comes\nafter 13?";   // two lines
    const string Prompt = "CLICK THE CORRECT NUMBER.";
    static readonly string[] Options = { "A.  18", "B.  20", "C.  21" };
    const int Correct = 2;   // C = 21
    const double TrailStep = 0.35;

    [MenuItem("Tools/Scene 6/Build Complete the Staircase on Timeline (Level3) %#&k")]   // Ctrl+Shift+Alt+K
    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        GameObject square = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Scene5_MagicSquare");
        GameObject numbers = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_StairNumbers");
        GameObject stairLights = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_StairLights");
        GameObject drum = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_StoneDrum");
        if (director == null || square == null || numbers == null)
        {
            Debug.LogError($"[S6CS] Missing: director={director != null} Scene5_MagicSquare={square != null} S6_StairNumbers={numbers != null} " +
                           "(build the Scene 6 Staircase Intro first)");
            return;
        }
        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));
        AudioClip vo6 = Load<AudioClip>("VoiceOvers/Scene_6/S6_06_PromptAfter13.mp3");
        AudioClip vo7 = Load<AudioClip>("VoiceOvers/Scene_6/S6_07_StaircaseComplete.mp3");
        AudioClip wrong = Load<AudioClip>("bg sound/wrong.mp3");
        AudioClip right = Load<AudioClip>("bg sound/right.mp3");
        AudioClip stone = Load<AudioClip>("bg sound/rotate sound.mp3");
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(PauseSignalPath);
        SignalReceiver receiver = square.transform.Find("S5_MagicSum_Signals")?.GetComponent<SignalReceiver>();
        Transform[] steps = Enumerable.Range(0, numbers.transform.childCount).Select(i => numbers.transform.GetChild(i))
            .OrderBy(t => t.position.y).ToArray();
        Transform missing = numbers.transform.Find("Step_Missing");
        if (audioTrack == null || vo6 == null || vo7 == null || pauseSignal == null || receiver == null || missing == null || steps.Length < 2)
        {
            Debug.LogError($"[S6CS] Missing: Audio Track={audioTrack != null} S6_06={vo6 != null} S6_07={vo7 != null} pause signal={pauseSignal != null} " +
                           $"receiver={receiver != null} Step_Missing={missing != null} steps={steps.Length}");
            return;
        }

        // ---------------- rebuild? ----------------
        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName);
        if (built && !EditorUtility.DisplayDialog("Scene 6 – Complete the Staircase (Timeline)",
                "This step already exists in Level3.\n\nRebuild it? Only its own group, its S6_06/S6_07 clips, its 'S6CS keep' clips " +
                "and its own scene objects are replaced. The prefab in Level3_UI (with your edits) is kept.", "Rebuild", "Cancel"))
            return;
        RemovePrevious(scene, director, timeline, audioTrack);

        // ---------------- where everything already on the timeline ends ----------------
        double prevEnd = timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Select(c => c.end).DefaultIfEmpty(0).Max();

        // ---------------- learner position at the end of the recorded walk ----------------
        AnimationTrack playerTrack = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(t => director.GetGenericBinding(t) is Animator a && a.gameObject.name == "player (1)");
        Vector3 learner = steps[0].position + Vector3.forward * 3.8f + Vector3.up * 3.5f;
        if (playerTrack != null && playerTrack.infiniteClip != null)
        {
            float Last(string p) { var c = AnimationUtility.GetEditorCurve(playerTrack.infiniteClip, EditorCurveBinding.FloatCurve("", typeof(Transform), p)); return c != null && c.length > 0 ? c.keys.Last().value : 0f; }
            learner = playerTrack.infiniteClipOffsetPosition +
                      Quaternion.Euler(playerTrack.infiniteClipOffsetEulerAngles) * new Vector3(Last("m_LocalPosition.x"), Last("m_LocalPosition.y"), Last("m_LocalPosition.z"));
        }

        // ---------------- question UI (prefab instance), beside the staircase on the learner's right ----------------
        Sprite panelSp  = SpriteAt("S5Q_QuestionPanel.png", new Vector4(110, 110, 110, 110));
        Sprite buttonSp = SpriteAt("S5Q_OptionButton.png", new Vector4(60, 30, 60, 30));
        Sprite gemSp    = SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        Sprite smallSp  = SpriteAt("S5Q_SmallDiamond.png", Vector4.zero);
        Sprite glowSp   = SpriteAt("S6_PlaqueGlow.png", Vector4.zero);
        TMP_Text style = missing.GetComponentInChildren<TMP_Text>(true);

        GameObject ui;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) ui = (GameObject)PrefabUtility.InstantiatePrefab(existing, scene);
        else
        {
            ui = MakeUi(UiName, Question, Options, Correct, Prompt, panelSp, buttonSp, gemSp, smallSp, style, right, wrong);
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui, PrefabPath, InteractionMode.AutomatedAction);
        }
        Undo.RegisterCreatedObjectUndo(ui, "Build Complete Staircase");
        ui.name = UiName;
        Vector3 toStairs = steps[0].position - learner; toStairs.y = 0f; toStairs.Normalize();
        Vector3 learnerRight = Vector3.Cross(Vector3.up, toStairs);
        Vector3 uiPos = learner + toStairs * 2.6f + learnerRight * 1.15f;
        uiPos.y = learner.y - 0.5f;
        ui.transform.position = uiPos;
        // straight: same direction as the staircase (parallel to the wall), not turned towards the learner
        ui.transform.rotation = Quaternion.LookRotation(toStairs, Vector3.up);
        ui.transform.localScale = Vector3.one * 0.0007f;

        Transform qPanel = ui.transform.Find("QuestionPanel"), opts = ui.transform.Find("Options"), prompt = ui.transform.Find("PromptPlaque");
        var quiz = ui.GetComponent<DivisionQuestion>();
        Transform[] click = Enumerable.Range(0, 3).Select(i => ui.transform.Find($"Options/Option_{"ABC"[i]}/Click")).ToArray();
        if (qPanel == null || opts == null || quiz == null || click.Any(c => c == null))
        {
            Debug.LogError("[S6CS] The prefab is missing QuestionPanel / Options / Option_A,B,C/Click / DivisionQuestion.");
            return;
        }
        quiz.nextTimeline = director;
        PrefabUtility.RecordPrefabInstancePropertyModifications(quiz);

        // ---------------- 21 on the last step (a copy of the '?' plaque, 1 cm in front; the original is not touched) ----------------
        GameObject step21 = Object.Instantiate(missing.gameObject);
        Undo.RegisterCreatedObjectUndo(step21, "Build Complete Staircase");
        step21.name = Step21Name;
        step21.transform.SetPositionAndRotation(missing.position - toStairs * 0.012f, missing.rotation);
        foreach (TMP_Text t in step21.GetComponentsInChildren<TMP_Text>(true)) t.text = "21";
        Transform lit21 = step21.transform.Find("Lit");
        if (lit21 != null) lit21.gameObject.SetActive(true);
        step21.SetActive(false);

        // ---------------- golden trail: one glow on each tread, bottom to top ----------------
        var trailRoot = new GameObject(TrailName);
        Undo.RegisterCreatedObjectUndo(trailRoot, "Build Complete Staircase");
        var trail = new List<GameObject>();
        float rise = steps.Length > 1 ? (steps.Last().position.y - steps[0].position.y) / (steps.Length - 1) : 0.48f;
        float depth = steps.Length > 1 ? Vector3.Distance(Flat(steps.Last().position), Flat(steps[0].position)) / (steps.Length - 1) : 0.6f;
        float stairWidth = 2.2f;
        SpriteRenderer plq = steps[0].GetComponentInChildren<SpriteRenderer>(true);
        if (plq != null && plq.drawMode != SpriteDrawMode.Simple) stairWidth = plq.size.x * 2.6f;
        for (int i = 0; i < steps.Length; i++)
        {
            var go = new GameObject("Trail_" + (i + 1));
            go.transform.SetParent(trailRoot.transform, false);
            go.transform.position = steps[i].position + Vector3.up * (rise * 0.5f + 0.015f) + toStairs * (depth * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(Vector3.down, toStairs);   // lying flat on the tread
            var s = go.AddComponent<SpriteRenderer>();
            s.sprite = glowSp;
            go.transform.localScale = new Vector3(stairWidth / glowSp.bounds.size.x, depth * 1.3f / glowSp.bounds.size.y, 1f);
            go.SetActive(false);
            trail.Add(go);
        }

        // ---------------- upper doorway opens: bright light + glow in the arch at the top ----------------
        var door = new GameObject(DoorName);
        Undo.RegisterCreatedObjectUndo(door, "Build Complete Staircase");
        Vector3 top = steps.Last().position + Vector3.up * (rise * 0.5f) + toStairs * (depth * 1.6f);
        var doorGlow = new GameObject("Doorway_Glow_Sprite");
        doorGlow.transform.SetParent(door.transform, false);
        doorGlow.transform.position = top + Vector3.up * 1.4f;
        doorGlow.transform.rotation = Quaternion.LookRotation(toStairs, Vector3.up);
        var dg = doorGlow.AddComponent<SpriteRenderer>();
        dg.sprite = glowSp;
        doorGlow.transform.localScale = new Vector3(2.4f / glowSp.bounds.size.x, 3.2f / glowSp.bounds.size.y, 1f);
        var lightGo = new GameObject("Doorway_Light");
        lightGo.transform.SetParent(door.transform, false);
        lightGo.transform.position = top + Vector3.up * 1.6f - toStairs * 0.5f;
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.45f); l.intensity = 3.5f; l.range = 7f;
        l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;   // never baked
        door.SetActive(false);

        var sfxGo = new GameObject(SfxName);
        Undo.RegisterCreatedObjectUndo(sfxGo, "Build Complete Staircase");
        var sfx = sfxGo.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 0f;

        // ---------------- TIMELINE ----------------
        double a6 = prevEnd + 0.4;
        double tPause = a6 + vo6.length + 0.07;
        double t21 = tPause + 0.3;
        double a7 = tPause + 1.0;
        double tTrail = tPause + 0.8;
        double tDoor = tTrail + steps.Length * TrailStep + 0.3;
        double end = a7 + vo7.length + 0.6;

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        AddAudio(audioTrack, vo6, a6, Label6);

        // the staircase objects stay ON through this step (a clip added on each track that already drives them)
        KeepOn(timeline, director, group, numbers, prevEnd, end);
        if (stairLights != null) KeepOn(timeline, director, group, stairLights, prevEnd, end);
        if (drum != null) KeepOn(timeline, director, group, drum, prevEnd, end);

        // prompt: the incomplete step glows + question
        Transform missingLit = missing.Find("Lit");
        if (missingLit != null) KeepOn(timeline, director, group, missingLit.gameObject, a6, t21);
        Act(timeline, director, group, "S6CS Top Step Glow (hint)", trail.Last(), a6 + 0.3, tPause + 0.3);
        Act(timeline, director, group, "S6CS Question Panel", qPanel.gameObject, a6 + 0.2, tPause + 1.4);
        Act(timeline, director, group, "S6CS Options", opts.gameObject, a6 + 0.6, tPause + 1.4);
        if (prompt != null) Act(timeline, director, group, "S6CS Prompt: Click the correct number", prompt.gameObject, a6 + 0.6, tPause + 0.6);
        for (int i = 0; i < 3; i++)
            Act(timeline, director, group, $"S6CS Click {"ABC"[i]}", click[i].gameObject, tPause - 0.05, tPause + 0.6);

        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "S6CS Pause For Answer");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal; emitter.emitOnce = true; emitter.retroactive = false;

        // after the correct answer
        Final(timeline, director, group, "S6CS Step 21", step21, t21, end);
        for (int i = 0; i < trail.Count - 1; i++)
            Final(timeline, director, group, "S6CS Golden Trail " + (i + 1), trail[i], tTrail + i * TrailStep, end);
        Final(timeline, director, group, "S6CS Golden Trail " + trail.Count, trail.Last(), tTrail + (trail.Count - 1) * TrailStep, end);
        Final(timeline, director, group, "S6CS Doorway Opens", door, tDoor, end);
        var sfxTrack = timeline.CreateTrack<AudioTrack>(group, "S6CS SFX");
        director.SetGenericBinding(sfxTrack, sfx);
        if (stone != null) AddAudio(sfxTrack, stone, tDoor, "Stone mechanism");
        AddAudio(audioTrack, vo7, a7, Label7);

        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;

        Debug.Log($"[S6CS] Built after {prevEnd:F2}s. S6_06 {a6:F2}s, PAUSE {tPause:F2}s (answer C = 21), 21 at {t21:F2}s, " +
                  $"trail {tTrail:F2}-{tTrail + steps.Length * TrailStep:F2}s, doorway {tDoor:F2}s, S6_07 {a7:F2}s, end {end:F2}s. " +
                  $"Learner at {learner}, question UI at {uiPos}. Group '{GroupName}'.");
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // Adds a clip on EVERY Activation Track already bound to this object (so no track switches it off),
    // or makes a new track in this group when none drives it yet.
    static void KeepOn(TimelineAsset timeline, PlayableDirector director, TrackAsset group, GameObject go, double start, double end)
    {
        var tracks = timeline.GetOutputTracks().OfType<ActivationTrack>()
            .Where(t => !(t.parent is GroupTrack g && g.name == GroupName) && ReferenceEquals(director.GetGenericBinding(t), go)).ToList();
        if (tracks.Count == 0) { Final(timeline, director, group, "S6CS Keep " + go.name, go, start, end); return; }
        foreach (ActivationTrack t in tracks)
        {
            TimelineClip c = t.CreateDefaultClip();
            c.start = start; c.duration = System.Math.Max(0.05, end - start); c.displayName = KeepLabel;
        }
    }

    static void Final(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target, double start, double end)
    {
        Act(timeline, director, group, name, target, start, end);
        group.GetChildTracks().OfType<ActivationTrack>().Last(t => t.name == name).postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
    }

    static void RemovePrevious(Scene scene, PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.displayName == Label6 || c.displayName == Label7) timeline.DeleteClip(c);
        foreach (ActivationTrack t in timeline.GetOutputTracks().OfType<ActivationTrack>().ToList())
            foreach (TimelineClip c in t.GetClips().ToList())
                if (c.displayName == KeepLabel) timeline.DeleteClip(c);
        foreach (GameObject g in scene.GetRootGameObjects()
                     .Where(g => g.name == UiName || g.name == Step21Name || g.name == TrailName || g.name == DoorName || g.name == SfxName).ToList())
            Undo.DestroyObjectImmediate(g);
    }
}

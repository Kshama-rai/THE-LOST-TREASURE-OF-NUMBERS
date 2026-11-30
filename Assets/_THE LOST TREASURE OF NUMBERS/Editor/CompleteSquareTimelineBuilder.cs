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
// Scene 5 – "Complete the Magic Square" (S5_08 / S5_09 / S5_10), built ON THE TIMELINE in Level3,
// right after the "S5 Centre Question" clips. Everything is in the group "S5 Complete Square".
//
//   S5_08 prompt        -> last empty tile (middle row, right) glows, middle row hinted, question + A/B/C (Activation)
//   end of S5_08        -> Signal Emitter pauses; learner picks B = 7 (DivisionQuestion, same as Level2)
//   after the click     -> 7 appears, S5_09: rows, columns, diagonals light up one after another,
//                          the 15 emblem shines brightly
//   mechanism           -> mechanism + stone sounds, the stone wall behind the emblem slides aside (stairs behind it)
//   S5_10               -> "Our magic square has revealed the staircase..."
//
// The original wall 'Blocking_Wall (1)' is not changed: an Activation clip keeps it ON until the slide starts,
// then copies of it (made by this builder) are switched on one after another, each a little further aside.
// Only Activation Tracks + a Signal Emitter (pause) are used – no animation, no new runtime code.
public static class CompleteSquareTimelineBuilder
{
    const string ScenePath   = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string PrefabPath  = UiDir + "S5_MiddleRowQuestion_UI.prefab";

    const string GroupName   = "S5 Complete Square";
    const string PrevGroup   = "S5 Centre Question";
    const string UiName      = "S5_MiddleRowQuestion_UI";
    const string AnswerName  = "S5_MiddleRow_Answer7";
    const string FxName      = "S5_Complete_FX";        // board lines + glows (on the board plane)
    const string WorldFxName = "S5_Complete_WorldFX";   // emblem burst
    const string SfxName     = "S5_Complete_SFX";
    const string WallRootName = "S5_SecretWall";
    const string WallName    = "Blocking_Wall (1)";
    const string Label8 = "S5CS S5_08_PromptMiddleRow", Label9 = "S5CS S5_09_MagicSquareComplete", Label10 = "S5CS S5_10_StaircaseRevealed";
    const string EmblemClipName = "CS Emblem 15";
    const string Keep5ClipName  = "CS keep 5";

    const string Question = "Complete the missing row\n3 + 5 + <color=#B5651D>?</color> = 15";   // two lines
    const string Prompt   = "CLICK THE CORRECT NUMBER.";
    static readonly string[] Options = { "A.  6", "B.  7", "C.  8" };
    const int Correct = 1;   // B = 7

    const double SlideSeconds = 4.0;
    const int SlideSteps = 16;   // wall copies switched on one after another (Activation Tracks, no animation)

    [MenuItem("Tools/Scene 5/Build Complete the Magic Square on Timeline (Level3)")]
    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        GameObject square = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Scene5_MagicSquare");
        Transform board = square != null ? square.transform.Find("GridBoard") : null;
        Transform tiles = board != null ? board.Find("Tiles") : null;
        Transform last = tiles != null ? tiles.Find("Tile_R2C3") : null;
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        Transform wall = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == WallName);
        if (square == null || board == null || last == null || director == null)
        {
            Debug.LogError($"[CompleteSq] Missing: Scene5_MagicSquare={square != null} GridBoard={board != null} " +
                           $"Tile_R2C3={last != null} director={director != null}");
            return;
        }

        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));
        TrackAsset prevGroup = timeline.GetRootTracks().FirstOrDefault(t => t is GroupTrack && t.name == PrevGroup);
        ActivationTrack keep5Track = prevGroup?.GetChildTracks().OfType<ActivationTrack>().FirstOrDefault(t => t.name == "CQ Centre 5");

        AudioClip vo8   = Load<AudioClip>("VoiceOvers/Scene_5/S5_08_PromptMiddleRow.mp3");
        AudioClip vo9   = Load<AudioClip>("VoiceOvers/Scene_5/S5_09_MagicSquareComplete.mp3");
        AudioClip vo10  = Load<AudioClip>("VoiceOvers/Scene_5/S5_10_StaircaseRevealed.mp3");
        AudioClip wrong = Load<AudioClip>("bg sound/wrong.mp3");
        AudioClip right = Load<AudioClip>("bg sound/right.mp3");
        AudioClip mech  = Load<AudioClip>("bg sound/rotate sound.mp3");
        AudioClip stone = Load<AudioClip>("bg sound/homedoorsound.mp3");
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(PauseSignalPath);
        SignalReceiver receiver = square.transform.Find("S5_MagicSum_Signals")?.GetComponent<SignalReceiver>();

        if (audioTrack == null || prevGroup == null || vo8 == null || vo9 == null || vo10 == null || pauseSignal == null || receiver == null)
        {
            Debug.LogError($"[CompleteSq] Missing: Audio Track={audioTrack != null} '{PrevGroup}' group={prevGroup != null} " +
                           $"S5_08={vo8 != null} S5_09={vo9 != null} S5_10={vo10 != null} pause signal={pauseSignal != null} receiver={receiver != null}");
            return;
        }
        if (wall == null) Debug.LogWarning($"[CompleteSq] '{WallName}' not found – the wall slide is skipped.");

        // ---------------- rebuild? (only this builder's own things are removed) ----------------
        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName) || square.transform.Find(UiName) != null;
        if (built && !EditorUtility.DisplayDialog("Complete the Magic Square (Timeline)",
                "This step already exists in Level3.\n\nRebuild it? Only its own group, its S5_08/09/10 clips and its own scene " +
                "objects are replaced. The prefab in Level3_UI (with your edits) is kept.", "Rebuild", "Cancel"))
            return;
        RemovePrevious(scene, director, timeline, audioTrack, keep5Track, square.transform, board, tiles);

        // ---------------- UI (prefab instance) ----------------
        Sprite panelSp  = SpriteAt("S5Q_QuestionPanel.png", new Vector4(110, 110, 110, 110));
        Sprite buttonSp = SpriteAt("S5Q_OptionButton.png", new Vector4(60, 30, 60, 30));
        Sprite gemSp    = SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        Sprite smallSp  = SpriteAt("S5Q_SmallDiamond.png", Vector4.zero);
        TMP_Text tileText = last.GetComponentInChildren<TMP_Text>(true);

        GameObject ui;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) ui = (GameObject)PrefabUtility.InstantiatePrefab(existing, scene);
        else
        {
            ui = MakeUi(UiName, Question, Options, Correct, Prompt, panelSp, buttonSp, gemSp, smallSp, tileText, right, wrong);
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui, PrefabPath, InteractionMode.AutomatedAction);
        }
        Undo.RegisterCreatedObjectUndo(ui, "Build Complete Square");
        ui.name = UiName;
        PlaceUi(ui.transform, square.transform, board);

        Transform qPanel = ui.transform.Find("QuestionPanel");
        Transform opts   = ui.transform.Find("Options");
        Transform prompt = ui.transform.Find("PromptPlaque");
        var quiz = ui.GetComponent<DivisionQuestion>();
        Transform[] click = Enumerable.Range(0, 3).Select(i => ui.transform.Find($"Options/Option_{"ABC"[i]}/Click")).ToArray();
        if (qPanel == null || opts == null || quiz == null || click.Any(c => c == null))
        {
            Debug.LogError("[CompleteSq] The prefab is missing QuestionPanel / Options / Option_A,B,C/Click / DivisionQuestion.");
            return;
        }
        quiz.nextTimeline = director;
        PrefabUtility.RecordPrefabInstancePropertyModifications(quiz);

        // ---------------- 7 on the last tile (copy in front; the original '?' tile is not touched) ----------------
        GameObject answer = MakeAnswerTile(last, tiles, AnswerName, "7");

        // ---------------- board lines + glows ----------------
        string[,] grid = { { "Tile_R1C1", "Tile_R1C2", "Tile_R1C3" }, { "Tile_R2C1", "Tile_R2C2", "Tile_R2C3" }, { "Tile_R3C1", "Tile_R3C2", "Tile_R3C3" } };
        Transform T(int r, int c) => tiles.Find(grid[r, c]);
        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++)
            if (T(r, c) == null) { Debug.LogError("[CompleteSq] Missing " + grid[r, c]); return; }

        string MatPath(string n) => Root + "scene3/Scene5/UI/" + n + ".mat";
        Material frameMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_FrameMat"));
        Material hintMat  = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_FrameHintMat"));
        Material glowMat  = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_TileGlowMat"));
        Material burstMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_EmblemBurstMat"));

        var fx = new GameObject(FxName).transform;
        Undo.RegisterCreatedObjectUndo(fx.gameObject, "Build Complete Square");
        fx.SetParent(board, false);
        fx.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Transform stoneT = T(0, 0).GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(m => m.GetComponent<TMP_Text>() == null)?.transform;
        float tileFront = board.InverseTransformPoint(T(0, 0).position).z + (stoneT != null ? stoneT.localScale.z * 0.5f : 0.08f);
        float zGlow  = -(tileFront + 0.042f);   // in front of the 5 / 7 copies (3 cm forward)
        float zFrame = -(tileFront + 0.05f);
        Vector3 P(Transform t) => fx.InverseTransformPoint(t.position);
        float rowLen = Vector3.Distance(P(T(0, 0)), P(T(0, 2)));

        GameObject Line(string n, Transform a, Transform b, Material m, bool diagonal)
        {
            Vector3 pa = P(a), pb = P(b);
            float ang = Mathf.Atan2(pb.y - pa.y, pb.x - pa.x) * Mathf.Rad2Deg;
            float len = 3.8667f * Vector2.Distance(pa, pb) / rowLen * (diagonal ? 0.86f : 1f);
            return Quad(n, fx, new Vector3((pa.x + pb.x) * 0.5f, (pa.y + pb.y) * 0.5f, zFrame), new Vector2(len, diagonal ? 1.28f : 1.6f), ang, m);
        }
        GameObject Glow(string n, Transform t) => Quad(n, fx, new Vector3(P(t).x, P(t).y, zGlow), new Vector2(1.4267f, 1.4267f), 0f, glowMat);

        GameObject hintTile = Glow("LastTile_Glow", last);
        GameObject hintRow  = Line("MiddleRow_Hint", T(1, 0), T(1, 2), hintMat, false);
        var rows = new GameObject[3]; var cols = new GameObject[3]; var glows = new List<GameObject>();
        for (int i = 0; i < 3; i++)
        {
            rows[i] = Line("Row_" + (i + 1), T(i, 0), T(i, 2), frameMat, false);
            cols[i] = Line("Column_" + (i + 1), T(0, i), T(2, i), frameMat, false);
        }
        GameObject diagA = Line("Diagonal_8_5_2", T(0, 0), T(2, 2), frameMat, true);
        GameObject diagB = Line("Diagonal_6_5_4", T(0, 2), T(2, 0), frameMat, true);
        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) glows.Add(Glow($"TileGlow_R{r + 1}C{c + 1}", T(r, c)));

        // Emblem burst (brighter + bigger than the Magic Sum one)
        var worldFx = new GameObject(WorldFxName).transform;
        Undo.RegisterCreatedObjectUndo(worldFx.gameObject, "Build Complete Square");
        worldFx.SetParent(square.transform, false);
        GameObject burst = null;
        Transform emblem = square.transform.Find("Emblem_15");
        if (emblem != null && burstMat != null)
        {
            burst = Quad("Emblem15_BigBurst", worldFx, worldFx.InverseTransformPoint(emblem.TransformPoint(0f, 0f, 0.1f)), new Vector2(6f, 6f), 0f, burstMat);
            burst.transform.localRotation = Quaternion.Inverse(worldFx.rotation) * emblem.rotation * Quaternion.Euler(0f, 180f, 0f);
        }

        // SFX source
        var sfxGo = new GameObject(SfxName);
        Undo.RegisterCreatedObjectUndo(sfxGo, "Build Complete Square");
        sfxGo.transform.SetParent(square.transform, false);
        var sfxSource = sfxGo.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        // ---------------- secret wall: copies of the original, one per slide step (Activation Tracks only) ----------------
        var wallSteps = new List<GameObject>();
        if (wall != null)
        {
            var wr = new GameObject(WallRootName);
            Undo.RegisterCreatedObjectUndo(wr, "Build Complete Square");
            SceneManager.MoveGameObjectToScene(wr, scene);
            wr.transform.position = wall.position;
            wr.transform.rotation = wall.rotation;

            Bounds b = new Bounds(wall.position, Vector3.zero);
            foreach (Renderer rd in wall.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(rd.bounds);
            Vector3 toLearner = board.forward; toLearner.y = 0f; toLearner.Normalize();
            Vector3 learnerLeft = Vector3.Cross(-toLearner, Vector3.up);
            float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(learnerLeft.x), 0f, Mathf.Abs(learnerLeft.z))));
            Vector3 slideLocal = Quaternion.Inverse(wr.transform.rotation) * (learnerLeft * (width + 0.2f));

            // Step 1..N: each copy a little further aside (eased). The last one is the open wall.
            for (int i = 1; i <= SlideSteps; i++)
            {
                float k = Mathf.SmoothStep(0f, 1f, i / (float)SlideSteps);
                GameObject step = Object.Instantiate(wall.gameObject, wr.transform);
                step.name = i == SlideSteps ? "Wall_Open" : $"Wall_Step_{i:00}";
                step.transform.localPosition = slideLocal * k;
                step.transform.localRotation = Quaternion.identity;
                step.transform.localScale = wall.lossyScale;
                step.SetActive(false);
                wallSteps.Add(step);
            }
            Debug.Log($"[CompleteSq] Wall bounds {b.size}, slides {width + 0.2f:F2} m to the learner's left in {SlideSteps} steps.");
        }

        // ---------------- TIMELINE ----------------
        double prevEnd = prevGroup.GetChildTracks().SelectMany(t => t.GetClips()).Select(c => c.end).DefaultIfEmpty(0).Max();
        prevEnd = System.Math.Max(prevEnd, audioTrack.GetClips().Where(c => c.start < prevEnd + 0.01).Select(c => c.end).DefaultIfEmpty(0).Max());

        double a8     = prevEnd + 0.5;
        double tPause = a8 + vo8.length + 0.07;
        double t7     = tPause + 0.3;
        double a9     = tPause + 1.0;
        List<double[]> ph = Phrases(vo9);   // [Incredible!] [Every row, column and main diagonal ... fifteen.] [We've restored the magic square!]
        double p2s = ph.Count >= 3 ? ph[1][0] : 1.3, p2len = ph.Count >= 3 ? ph[1][1] - ph[1][0] : 4.2, p3s = ph.Count >= 3 ? ph[2][0] : 6.0;
        double cRows = a9 + p2s;                          // "Every row"
        double cCols = a9 + p2s + p2len * 3.0 / 18.0;     // "column"
        double cDiag = a9 + p2s + p2len * 7.0 / 18.0;     // "main diagonal"
        double cDone = a9 + p3s;                          // "We've restored the magic square!"
        double tMech  = a9 + vo9.length + 0.4;
        double tSlide = tMech + 0.8;
        double a10    = tSlide + SlideSeconds + 0.3;
        double end    = a10 + vo10.length + 1.0;

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        AddAudio(audioTrack, vo8, a8, Label8);

        // Prompt: last tile glows, middle row hinted, question + options
        Act(timeline, director, group, "CS Last Tile Glow (hint)", hintTile, a8, tPause + 0.3);
        Act(timeline, director, group, "CS Middle Row (hint)", hintRow, a8 + 0.3, tPause + 0.3);
        Act(timeline, director, group, "CS Question Panel", qPanel.gameObject, a8 + 0.2, tPause + 1.4);
        Act(timeline, director, group, "CS Options", opts.gameObject, a8 + 0.6, tPause + 1.4);
        if (prompt != null) Act(timeline, director, group, "CS Prompt: Click the correct number", prompt.gameObject, a8 + 0.6, tPause + 0.6);
        for (int i = 0; i < 3; i++)
            Act(timeline, director, group, $"CS Click {"ABC"[i]}", click[i].gameObject, tPause - 0.05, tPause + 0.6);

        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "CS Pause For Answer");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal;
        emitter.emitOnce = true;
        emitter.retroactive = false;

        // After the correct answer (these stay ON when the timeline ends)
        Final(timeline, director, group, "CS Tile 7", answer.transform.Find("Tile7").gameObject, t7, end);
        Act(timeline, director, group, "CS Tile 7 Golden Glow", answer.transform.Find("Glow").gameObject, t7, cRows);
        AddAudio(audioTrack, vo9, a9, Label9);
        for (int i = 0; i < 3; i++) Final(timeline, director, group, "CS Row " + (i + 1), rows[i], cRows + i * 0.2, end);
        for (int i = 0; i < 3; i++) Final(timeline, director, group, "CS Column " + (i + 1), cols[i], cCols + i * 0.2, end);
        Final(timeline, director, group, "CS Diagonal 8-5-2", diagA, cDiag, end);
        Final(timeline, director, group, "CS Diagonal 6-5-4", diagB, cDiag + 0.25, end);
        for (int i = 0; i < glows.Count; i++) Act(timeline, director, group, "CS Glow " + glows[i].name.Replace("TileGlow_", ""), glows[i], cDone + i * 0.06, end);
        if (burst != null) Act(timeline, director, group, "CS 15 Shines Brightly", burst, cDone, end);
        ActivationTrack emblemTrack = timeline.GetOutputTracks().OfType<ActivationTrack>()
            .FirstOrDefault(t => !(t.parent is GroupTrack) && director.GetGenericBinding(t) is GameObject g && g.name == "Emblem_Glow");
        if (emblemTrack != null)
        {
            TimelineClip ec = emblemTrack.CreateDefaultClip();
            ec.start = cDone; ec.duration = end - cDone; ec.displayName = EmblemClipName;
        }

        // The 5 from the Centre Question stays on the board (extra clip on that step's own track)
        if (keep5Track != null)
        {
            TimelineClip k = keep5Track.CreateDefaultClip();
            k.start = prevEnd; k.duration = end - prevEnd; k.displayName = Keep5ClipName;
            keep5Track.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
        }
        else Debug.LogWarning("[CompleteSq] 'CQ Centre 5' track not found – the 5 is not kept on the board.");

        // Mechanism + stone wall slide
        var sfxTrack = timeline.CreateTrack<AudioTrack>(group, "CS SFX");
        director.SetGenericBinding(sfxTrack, sfxSource);
        if (mech != null)  AddAudio(sfxTrack, mech, tMech, "Mechanism");
        if (stone != null) AddAudio(sfxTrack, stone, tSlide, "Stone wall");
        if (wall != null)
        {
            var orig = timeline.CreateTrack<ActivationTrack>(group, "CS Original Wall (ON until the slide)");
            orig.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
            TimelineClip oc = orig.CreateDefaultClip(); oc.start = 0; oc.duration = tSlide; oc.displayName = "Active";
            director.SetGenericBinding(orig, wall.gameObject);

            // One Activation Track per step, all inside the sub-group "CS Wall Slide"
            var slideGroup = timeline.CreateTrack<GroupTrack>(group, "CS Wall Slide");
            double stepLen = SlideSeconds / SlideSteps;
            for (int i = 0; i < wallSteps.Count; i++)
            {
                double s = tSlide + i * stepLen;
                if (i == wallSteps.Count - 1) Final(timeline, director, slideGroup, "CS Wall Open", wallSteps[i], s, end);
                else Act(timeline, director, slideGroup, "CS " + wallSteps[i].name, wallSteps[i], s, s + stepLen);
            }
        }
        AddAudio(audioTrack, vo10, a10, Label10);

        // ---------------- save ----------------
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;

        Debug.Log($"[CompleteSq] Built. S5_08 {a8:F2}s, PAUSE {tPause:F2}s (answer B = 7), S5_09 {a9:F2}s " +
                  $"(rows {cRows:F2}, columns {cCols:F2}, diagonals {cDiag:F2}, emblem {cDone:F2}), mechanism {tMech:F2}s, " +
                  $"wall slide {tSlide:F2}-{tSlide + SlideSeconds:F2}s, S5_10 {a10:F2}s, end {end:F2}s. Group '{GroupName}'.");
    }

    // ======================================================================
    static void RemovePrevious(Scene scene, PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack,
        ActivationTrack keep5Track, Transform square, Transform board, Transform tiles)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.displayName == Label8 || c.displayName == Label9 || c.displayName == Label10) timeline.DeleteClip(c);
        foreach (ActivationTrack t in timeline.GetOutputTracks().OfType<ActivationTrack>().ToList())
            foreach (TimelineClip c in t.GetClips().ToList())
                if (c.displayName == EmblemClipName || c.displayName == Keep5ClipName) timeline.DeleteClip(c);

        var old = new List<Transform> { square.Find(UiName), tiles.Find(AnswerName), board.Find(FxName), square.Find(WorldFxName), square.Find(SfxName) };
        old.AddRange(scene.GetRootGameObjects().Where(g => g.name == WallRootName).Select(g => g.transform));
        foreach (Transform t in old) if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    // Activation clip whose object STAYS ON after the timeline ends (final state of the puzzle).
    static void Final(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target, double start, double end)
    {
        Act(timeline, director, group, name, target, start, end);
        var track = group.GetChildTracks().OfType<ActivationTrack>().Last(t => t.name == name);
        track.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
    }


    // Speech phrases of a voice-over clip: [start, end] in seconds, split at pauses >= 0.22 s.
    static List<double[]> Phrases(AudioClip clip)
    {
        var list = new List<double[]>();
        try
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int ch = clip.channels, n = clip.samples;
            var data = new float[n * ch];
            if (!clip.GetData(data, 0)) return list;
            const float win = 0.02f;
            int step = Mathf.Max(1, (int)(clip.frequency * win)), frames = n / step;
            var rms = new float[frames]; float peak = 0f;
            for (int f = 0; f < frames; f++)
            {
                double s = 0;
                for (int i = f * step * ch; i < (f + 1) * step * ch; i++) s += data[i] * data[i];
                rms[f] = (float)System.Math.Sqrt(s / (step * ch));
                peak = Mathf.Max(peak, rms[f]);
            }
            float thr = peak * 0.06f; int quiet = 999, lastVoiced = -1; bool inSpeech = false;
            for (int f = 0; f < frames; f++)
            {
                if (rms[f] > thr)
                {
                    if (!inSpeech && quiet * win >= 0.22f)
                    {
                        if (list.Count > 0) list[list.Count - 1][1] = (lastVoiced + 1) * win;
                        list.Add(new double[] { f * win, 0 });
                    }
                    inSpeech = true; quiet = 0; lastVoiced = f;
                }
                else { quiet++; if (quiet * win >= 0.22f) inSpeech = false; }
            }
            if (list.Count > 0) list[list.Count - 1][1] = (lastVoiced + 1) * win;
        }
        catch { list.Clear(); }
        return list;
    }
}

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

// Editor-only builder (nothing here runs in the game).
// Scene 5 – "Which number belongs at the centre?" (S5_06 / S5_07), built ON THE TIMELINE in Level3,
// right after the "S5 Magic Sum" clips.
//
//   S5_06 prompt (Audio Track)   -> Question panel + A/B/C options (Activation Tracks)
//   end of S5_06                 -> Signal Emitter pauses the timeline, the 3 click areas switch ON
//   learner clicks an option     -> EventTrigger -> DivisionQuestion (the same script Level2 uses):
//                                     wrong = red + wrong sound, correct = green + right sound + timeline.Play()
//   after the pause              -> the centre tile shows 5, S5_07 plays (Audio Track)
//
// The UI is a world-space Canvas with sliced Images + TextMeshPro texts, saved as a prefab in Level3_UI.
// Edit the prefab freely (size, position, font, colours) – running the menu again keeps the prefab.
// Nothing that already exists in the scene or on the timeline is changed.
public static class CentreQuestionTimelineBuilder
{
    const string ScenePath  = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    internal const string Root       = "Assets/_THE LOST TREASURE OF NUMBERS/";
    internal const string UiDir      = Root + "Level3_UI/";
    const string PrefabPath = UiDir + "S5_CentreQuestion_UI.prefab";
    internal const string PauseSignalPath = Root + "scene3/Timeline/S5_PauseForClick.signal";

    const string GroupName      = "S5 Centre Question";
    const string MagicGroupName = "S5 Magic Sum";
    const string UiName         = "S5_CentreQuestion_UI";
    const string AnswerName     = "S5_Centre_Answer5";
    const string SignalsName    = "S5_MagicSum_Signals";   // existing receiver (Pause) – only used, not changed
    const string Clip6Label     = "S5C S5_06_PromptCentre";
    const string Clip7Label     = "S5C S5_07_CentreCorrect";

    const string FxName         = "S5_Centre_FX";
    const string Question = "Which number\nbelongs at the centre?";   // always two lines
    const string Prompt   = "CLICK THE MISSING NUMBER.";
    static readonly string[] Options = { "A.  4", "B.  5", "C.  6" };
    const int Correct = 1;   // B

    [MenuItem("Tools/Scene 5/Build Centre Question on Timeline (Level3)")]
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
        Transform centre = tiles != null ? tiles.Find("Tile_R2C2") : null;
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        if (square == null || board == null || centre == null || director == null)
        {
            Debug.LogError($"[CentreQ] Missing: Scene5_MagicSquare={square != null} GridBoard={board != null} " +
                           $"Tile_R2C2={centre != null} director={director != null}");
            return;
        }

        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));
        TrackAsset magicGroup = timeline.GetRootTracks().FirstOrDefault(t => t is GroupTrack && t.name == MagicGroupName);

        AudioClip vo6   = Load<AudioClip>("VoiceOvers/Scene_5/S5_06_PromptCentre.mp3");
        AudioClip vo7   = Load<AudioClip>("VoiceOvers/Scene_5/S5_07_CentreCorrect.mp3");
        AudioClip wrong = Load<AudioClip>("bg sound/wrong.mp3");
        AudioClip right = Load<AudioClip>("bg sound/right.mp3");
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(PauseSignalPath);
        SignalReceiver receiver = square.transform.Find(SignalsName)?.GetComponent<SignalReceiver>();

        if (audioTrack == null || magicGroup == null || vo6 == null || vo7 == null || pauseSignal == null || receiver == null)
        {
            Debug.LogError($"[CentreQ] Missing: Audio Track={audioTrack != null} '{MagicGroupName}' group={magicGroup != null} " +
                           $"S5_06={vo6 != null} S5_07={vo7 != null} pause signal={pauseSignal != null} {SignalsName} receiver={receiver != null}");
            return;
        }

        // ---------------- rebuild? (only this builder's own things are removed) ----------------
        // a half-made UI left at the scene root by an interrupted run of this builder
        foreach (GameObject stray in scene.GetRootGameObjects().Where(g => g.name == UiName && g.GetComponent<DivisionQuestion>() != null))
            Undo.DestroyObjectImmediate(stray);

        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName) ||
                     board.Find(UiName) != null || square.transform.Find(UiName) != null;
        if (built && !EditorUtility.DisplayDialog("Centre Question (Timeline)",
                "The Centre Question build already exists in Level3.\n\nRebuild it? Only its own group, its S5_06/S5_07 clips " +
                "and its scene objects are replaced. The prefab in Level3_UI (with your edits) is kept.", "Rebuild", "Cancel"))
            return;
        RemovePrevious(director, timeline, audioTrack, board, tiles);
        Transform oldUi = square.transform.Find(UiName);
        if (oldUi != null) Undo.DestroyObjectImmediate(oldUi.gameObject);

        // ---------------- sprites ----------------
        Sprite panelSp  = SpriteAt("S5Q_QuestionPanel.png", new Vector4(110, 110, 110, 110));
        Sprite buttonSp = SpriteAt("S5Q_OptionButton.png", new Vector4(60, 30, 60, 30));
        Sprite gemSp    = SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        Sprite smallSp  = SpriteAt("S5Q_SmallDiamond.png", Vector4.zero);
        if (panelSp == null || buttonSp == null || gemSp == null || smallSp == null)
        {
            Debug.LogError("[CentreQ] Sprites not found in " + UiDir + " (click into Unity so it imports them, then run again).");
            return;
        }

        TMP_Text tileText = centre.GetComponentInChildren<TMP_Text>(true);

        // ---------------- UI (prefab instance) ----------------
        GameObject ui;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            ui = (GameObject)PrefabUtility.InstantiatePrefab(existing, scene);
        }
        else
        {
            ui = MakeUi(UiName, Question, Options, Correct, Prompt, panelSp, buttonSp, gemSp, smallSp, tileText, right, wrong);
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui, PrefabPath, InteractionMode.AutomatedAction);   // ui stays the scene instance
        }
        Undo.RegisterCreatedObjectUndo(ui, "Build Centre Question");
        ui.name = UiName;
        PlaceUi(ui.transform, square.transform, board);

        Transform qPanel = ui.transform.Find("QuestionPanel");
        Transform opts   = ui.transform.Find("Options");
        Transform prompt = ui.transform.Find("PromptPlaque");
        var quiz = ui.GetComponent<DivisionQuestion>();
        Transform[] click = Enumerable.Range(0, 3).Select(i => ui.transform.Find($"Options/Option_{"ABC"[i]}/Click")).ToArray();
        if (qPanel == null || opts == null || quiz == null || click.Any(c => c == null))
        {
            Debug.LogError("[CentreQ] The prefab is missing QuestionPanel / Options / Option_A,B,C/Click / DivisionQuestion. " +
                           "Rename them back, or delete the prefab to let the builder make a fresh one.");
            return;
        }
        quiz.nextTimeline = director;   // scene reference -> kept as an override on this instance
        PrefabUtility.RecordPrefabInstancePropertyModifications(quiz);

        // ---------------- centre tile shows 5 (a copy in front – the original '?' tile is not touched) ----------------
        GameObject answer = MakeAnswerTile(centre, tiles, AnswerName, "5");

        // ---------------- board highlights (glows + diagonal frames), same art as the Magic Sum step ----------------
        Transform[] d852 = FindTiles(tiles, "Tile_R1C1", "Tile_R2C2", "Tile_R3C3");   // 8, ?, 2
        Transform[] d654 = FindTiles(tiles, "Tile_R1C3", "Tile_R2C2", "Tile_R3C1");   // 6, ?, 4
        Transform[] row  = FindTiles(tiles, "Tile_R1C1", "Tile_R1C2", "Tile_R1C3");
        if (d852.Length != 3 || d654.Length != 3 || row.Length != 3)
        {
            Debug.LogError("[CentreQ] Could not find the Tile_RxCy objects under GridBoard/Tiles.");
            return;
        }
        string MatPath(string n) => Root + "scene3/Scene5/UI/" + n + ".mat";
        Material frameMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_FrameMat"));
        Material hintMat  = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_FrameHintMat"));
        Material glowMat  = AssetDatabase.LoadAssetAtPath<Material>(MatPath("S5_TileGlowMat"));

        var fx = new GameObject(FxName).transform;
        Undo.RegisterCreatedObjectUndo(fx.gameObject, "Build Centre Question");
        fx.SetParent(board, false);
        fx.localRotation = Quaternion.Euler(0f, 180f, 0f);   // +x = learner's right, -z = towards the learner
        Transform stoneT = row[0].GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.GetComponent<TMP_Text>() == null)?.transform;
        float tileFront = board.InverseTransformPoint(row[0].position).z + (stoneT != null ? stoneT.localScale.z * 0.5f : 0.08f);
        float zGlow  = -(tileFront + 0.012f);
        float zFrame = -(tileFront + 0.045f);   // in front of the "5" copy (3 cm forward)
        Vector3 P(Transform t) => fx.InverseTransformPoint(t.position);
        float rowLen = Vector3.Distance(P(row[0]), P(row[2]));

        GameObject Glow(string n, Transform t) => Quad(n, fx, new Vector3(P(t).x, P(t).y, zGlow), new Vector2(1.4267f, 1.4267f), 0f, glowMat);
        GameObject Diag(string n, Transform[] t, Material m)
        {
            Vector3 a = P(t[0]), b = P(t[2]);
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            float len = 3.8667f * Vector2.Distance(a, b) / rowLen * 0.86f;   // S5_RowFrame along the diagonal, kept inside the board
            return Quad(n, fx, new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, zFrame), new Vector2(len, 1.6f * 0.8f), ang, m);
        }

        GameObject centreHint = Glow("CentreTile_Glow", d852[1]);
        GameObject diagHint   = Diag("Diagonal_8_2_Hint", d852, hintMat);
        GameObject glow8      = Glow("TileGlow_8", d852[0]);
        GameObject glow2      = Glow("TileGlow_2", d852[2]);
        GameObject glow6      = Glow("TileGlow_6", d654[0]);
        GameObject glow4      = Glow("TileGlow_4", d654[2]);
        GameObject diag852    = Diag("Diagonal_8_5_2", d852, frameMat);
        GameObject diag654    = Diag("Diagonal_6_5_4", d654, frameMat);

        // ---------------- TIMELINE ----------------
        double magicEnd = magicGroup.GetChildTracks().SelectMany(t => t.GetClips()).Select(c => c.end).DefaultIfEmpty(0).Max();
        magicEnd = System.Math.Max(magicEnd, audioTrack.GetClips().Where(c => c.start < magicEnd + 0.01).Select(c => c.end).DefaultIfEmpty(0).Max());

        double a6     = magicEnd + 0.5;
        double tPause = a6 + vo6.length + 0.07;
        double a7     = tPause + 1.0;              // bright chime (correct answer) first, then S5_07
        double end    = a7 + vo7.length + 0.6;

        // Cues inside S5_07, read from its pauses: "Correct!" | "Eight plus five plus two equals fifteen." |
        // "And the other diagonal does too!" | "In a magic square ..."
        double[] cue = Cues7(vo7);   // 8, 5, 2, equals, other diagonal
        double c8 = a7 + cue[0], c5 = a7 + cue[1], c2 = a7 + cue[2], cEq = a7 + cue[3], cOther = a7 + cue[4];

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        AddAudio(audioTrack, vo6, a6, Clip6Label);

        // While the question is asked: centre tile glows + the 8–2 diagonal is highlighted
        Act(timeline, director, group, "CQ Centre Tile Glow (hint)", centreHint, a6, tPause + 0.3);
        Act(timeline, director, group, "CQ Diagonal 8-2 (hint)", diagHint, a6 + 0.3, tPause + 0.3);

        Act(timeline, director, group, "CQ Question Panel", qPanel.gameObject, a6 + 0.2, tPause + 1.4);
        Act(timeline, director, group, "CQ Options", opts.gameObject, a6 + 0.6, tPause + 1.4);
        if (prompt != null) Act(timeline, director, group, "CQ Prompt: Click the missing number", prompt.gameObject, a6 + 0.6, tPause + 0.6);
        for (int i = 0; i < 3; i++)
            Act(timeline, director, group, $"CQ Click {"ABC"[i]}", click[i].gameObject, tPause - 0.05, tPause + 0.6);

        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "CQ Pause For Answer");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal;
        emitter.emitOnce = true;
        emitter.retroactive = false;

        AddAudio(audioTrack, vo7, a7, Clip7Label);
        // After the correct answer: 5 appears, golden glow on the centre, diagonals light up one by one
        Act(timeline, director, group, "CQ Centre 5", answer.transform.Find("Tile5").gameObject, tPause + 0.3, end);
        Act(timeline, director, group, "CQ Centre Golden Glow", answer.transform.Find("Glow").gameObject, c5, end);
        Act(timeline, director, group, "CQ Glow 8", glow8, c8, end);
        Act(timeline, director, group, "CQ Glow 2", glow2, c2, end);
        Act(timeline, director, group, "CQ Diagonal 8+5+2", diag852, cEq, end);
        Act(timeline, director, group, "CQ Diagonal 6+5+4", diag654, cOther, end);
        Act(timeline, director, group, "CQ Glow 6", glow6, cOther, end);
        Act(timeline, director, group, "CQ Glow 4", glow4, cOther + 0.35, end);
        Debug.Log($"[CentreQ] S5_07 cues (s into the clip): 8={cue[0]:F2} 5={cue[1]:F2} 2={cue[2]:F2} equals={cue[3]:F2} other={cue[4]:F2} (c5={c5:F2})");

        // ---------------- save ----------------
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;

        Debug.Log($"[CentreQ] Built. S5_06 {a6:F2}s, PAUSE {tPause:F2}s (answer B = 5), S5_07 {a7:F2}s, end {end:F2}s. " +
                  $"Group '{GroupName}'. UI prefab: {PrefabPath}");
    }

    // ======================================================================
    static void RemovePrevious(PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack, Transform board, Transform tiles)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.displayName == Clip6Label || c.displayName == Clip7Label) timeline.DeleteClip(c);
        foreach (Transform t in new[] { board.Find(UiName), tiles.Find(AnswerName), board.Find(FxName) })
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    // ======================================================================
    // UI: world-space canvas, 1 canvas unit = 1 mm. Everything is a normal UI object you can edit.
    // ======================================================================
    // Upright (not tilted with the board), beside the board on the learner's right, turned to face the learner.
    // Change Position / Rotation / Scale on the UI object in the Inspector any time.
    internal const float UiScale = 0.0012f;
    internal static void PlaceUi(Transform ui, Transform square, Transform board)
    {
        Transform panelSum = board.Find("S5_MagicSum_UI/Panel_Sum");
        Vector3 pos = panelSum != null ? panelSum.position : board.TransformPoint(new Vector3(-2.72f, 0.55f, 0.32f));
        Vector3 toLearner = board.forward; toLearner.y = 0f; toLearner.Normalize();   // tiles face the board's +z
        Vector3 learnerRight = Vector3.Cross(Vector3.up, -toLearner);
        pos += learnerRight * 0.3f;                                                  // a little further out (it is bigger now)

        Camera cam = Camera.main != null ? Camera.main : Object.FindObjectsOfType<Camera>().FirstOrDefault(c => c.gameObject.scene == board.gameObject.scene);
        Vector3 look = cam != null ? pos - cam.transform.position : -toLearner;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f) look = -toLearner;

        ui.SetParent(square, true);
        ui.position = pos;
        ui.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);         // straight up, text faces the learner
        ui.localScale = Vector3.one * UiScale;
    }

    internal static GameObject MakeUi(string uiName, string question, string[] options, int correct, string prompt,
        Sprite panelSp, Sprite buttonSp, Sprite gemSp, Sprite smallSp, TMP_Text style, AudioClip right, AudioClip wrong)
    {
        var root = new GameObject(uiName, typeof(RectTransform));
        var rt = (RectTransform)root.transform;
        rt.sizeDelta = new Vector2(2000f, 2000f);
        rt.localScale = Vector3.one * 0.001f;
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        // Question panel
        Image panel = Img("QuestionPanel", root.transform, panelSp, new Vector2(0f, 560f), new Vector2(1900f, 600f), true);
        Img("GemOrnament", panel.transform, gemSp, new Vector2(0f, 300f), new Vector2(620f, 223f), false);
        Img("SmallDiamond", panel.transform, smallSp, new Vector2(0f, -300f), new Vector2(160f, 80f), false);
        Txt("QuestionText", panel.transform, Vector2.zero, new Vector2(1700f, 440f), question, 150f,
            new Color32(0x3B, 0x1F, 0x0C, 0xFF), style);

        // Options
        var opts = new GameObject("Options", typeof(RectTransform));
        opts.transform.SetParent(root.transform, false);
        ((RectTransform)opts.transform).sizeDelta = new Vector2(1200f, 1000f);

        var quiz = root.AddComponent<DivisionQuestion>();
        var src = root.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;

        var images = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            Image b = Img("Option_" + "ABC"[i], opts.transform, buttonSp, new Vector2(0f, 40f - i * 330f), new Vector2(1150f, 300f), true);
            Txt("Text", b.transform, Vector2.zero, new Vector2(1000f, 260f), options[i], 160f,
                new Color32(0xFF, 0xE7, 0xA6, 0xFF), style);
            images[i] = b;

            // Click area: ON only while the timeline waits (Activation Track). Same set-up as the Level2 options.
            var c = new GameObject("Click", typeof(RectTransform));
            c.transform.SetParent(b.transform, false);
            ((RectTransform)c.transform).sizeDelta = new Vector2(1150f, 300f);
            var box = c.AddComponent<BoxCollider>();
            box.size = new Vector3(1150f, 300f, 40f);
            var trigger = c.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            var setEnabled = (UnityAction<bool>)System.Delegate.CreateDelegate(typeof(UnityAction<bool>), box,
                typeof(Collider).GetProperty("enabled").GetSetMethod());
            UnityEventTools.AddBoolPersistentListener(entry.callback, setEnabled, false);   // one click per option
            UnityAction select = i == 0 ? quiz.SelectOption1 : i == 1 ? (UnityAction)quiz.SelectOption2 : quiz.SelectOption3;
            UnityEventTools.AddVoidPersistentListener(entry.callback, select);
            trigger.triggers.Add(entry);
            c.SetActive(false);
        }

        // Prompt plaque under the options (e.g. "CLICK THE MISSING NUMBER.")
        Image plaque = Img("PromptPlaque", root.transform, panelSp, new Vector2(0f, -950f), new Vector2(1500f, 230f), true);
        Txt("Text", plaque.transform, Vector2.zero, new Vector2(1300f, 180f), prompt, 95f,
            new Color32(0x3B, 0x1F, 0x0C, 0xFF), style);
        plaque.gameObject.SetActive(false);

        quiz.option1 = images[0];
        quiz.option2 = images[1];
        quiz.option3 = images[2];
        quiz.correctAnswer = correct;
        quiz.wrongColor = new Color(1f, 0.42f, 0.42f, 1f);
        quiz.correctColor = new Color(0.45f, 1f, 0.5f, 1f);
        quiz.audioSource = src;
        quiz.wrongAudio = wrong;
        quiz.correctAudio = right;

        panel.gameObject.SetActive(false);
        opts.SetActive(false);
        return root;
    }

    internal static Image Img(string name, Transform parent, Sprite sp, Vector2 pos, Vector2 size, bool sliced)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = sp;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = !sliced;
        img.raycastTarget = false;
        return img;
    }

    internal static TextMeshProUGUI Txt(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize,
        Color color, TMP_Text style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (style != null && style.font != null) tmp.font = style.font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = false;
        tmp.enableWordWrapping = false;          // lines break only where the text has a line break
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    // ======================================================================
    // Answer number on a '?' tile: a copy of the tile's stone + number, 3 cm in front of the original.
    // Children: "Tile<number>" (stone + number) and "Glow".
    // ======================================================================
    internal static GameObject MakeAnswerTile(Transform centre, Transform tiles, string rootName, string number)
    {
        TMP_Text num = centre.GetComponentInChildren<TMP_Text>(true);
        MeshRenderer stone = centre.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.GetComponent<TMP_Text>() == null);

        var root = new GameObject(rootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Scene 5 step");
        root.transform.SetParent(tiles, false);
        root.transform.position = centre.position;
        root.transform.rotation = centre.rotation;
        root.transform.localScale = centre.localScale;

        var tile5 = new GameObject("Tile" + number);
        tile5.transform.SetParent(root.transform, false);
        const float forward = 0.03f;
        float stoneFront = 0.08f;

        if (stone != null)
        {
            GameObject s = Object.Instantiate(stone.gameObject, tile5.transform);
            s.name = "Stone";
            s.transform.localPosition = stone.transform.localPosition + new Vector3(0f, 0f, forward);
            s.transform.localRotation = stone.transform.localRotation;
            s.transform.localScale = stone.transform.localScale;
            foreach (Transform child in s.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);
            stoneFront = stone.transform.localPosition.z + stone.transform.localScale.z * 0.5f;
        }
        if (num != null)
        {
            GameObject n = Object.Instantiate(num.gameObject, tile5.transform);
            n.name = "Number";
            n.transform.localPosition = num.transform.localPosition + new Vector3(0f, 0f, forward);
            n.transform.localRotation = num.transform.localRotation;
            n.transform.localScale = num.transform.localScale;
            var t5 = n.GetComponent<TMP_Text>();
            t5.text = number;
            // the '?' is orange: take the colour/material of a solved tile (8) instead
            TMP_Text solved = tiles.Find("Tile_R1C1")?.GetComponentInChildren<TMP_Text>(true);
            if (solved != null)
            {
                t5.fontSharedMaterial = solved.fontSharedMaterial;
                t5.color = solved.color;
                t5.fontStyle = solved.fontStyle;
            }
        }
        tile5.SetActive(false);

        var glowMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/UI/S5_TileGlowMat.mat");
        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "Glow";
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0f, stoneFront + forward + 0.012f);
        glow.transform.localScale = new Vector3(1.4267f, 1.4267f, 1f);
        var mr = glow.GetComponent<MeshRenderer>();
        mr.sharedMaterial = glowMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        glow.SetActive(false);
        return root;
    }

    // ======================================================================
    // S5_07 cue times (seconds into the clip). Speech phrases are found from the pauses in the waveform:
    //   [Correct!] [Eight plus five plus two equals fifteen.] [And the other diagonal does too!] [In a magic square ...]
    // If the audio data cannot be read, fixed estimates are used. Either way the clips can be dragged afterwards.
    // ======================================================================
    static double[] Cues7(AudioClip clip)
    {
        double[] fallback = { 1.0, 1.5, 2.0, 2.6, 4.3 };
        try
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int ch = clip.channels, n = clip.samples;
            var data = new float[n * ch];
            if (!clip.GetData(data, 0)) return fallback;

            const float win = 0.02f;
            int step = Mathf.Max(1, (int)(clip.frequency * win));
            int frames = n / step;
            var rms = new float[frames];
            float peak = 0f;
            for (int f = 0; f < frames; f++)
            {
                double s = 0;
                for (int i = f * step * ch; i < (f + 1) * step * ch; i++) s += data[i] * data[i];
                rms[f] = (float)System.Math.Sqrt(s / (step * ch));
                peak = Mathf.Max(peak, rms[f]);
            }
            float thr = peak * 0.06f;

            // phrase starts = speech after >= 0.22 s of silence
            var starts = new System.Collections.Generic.List<double>();
            var ends = new System.Collections.Generic.List<double>();
            int quiet = 999; bool inSpeech = false; int lastVoiced = 0;
            for (int f = 0; f < frames; f++)
            {
                bool voiced = rms[f] > thr;
                if (voiced)
                {
                    if (!inSpeech && quiet * win >= 0.22f) { starts.Add(f * win); if (starts.Count > 1) ends.Add((lastVoiced + 1) * win); }
                    inSpeech = true; quiet = 0; lastVoiced = f;
                }
                else { quiet++; if (quiet * win >= 0.22f) inSpeech = false; }
            }
            ends.Add((lastVoiced + 1) * win);
            if (starts.Count < 3) return fallback;

            double p2s = starts[1], p2e = ends[1], len = p2e - p2s;           // "Eight plus five plus two equals fifteen."
            // syllables: Eight | plus | five | plus | two | e-quals | fif-teen  (9)
            return new[] { p2s, p2s + len * 2.0 / 9.0, p2s + len * 4.0 / 9.0, p2s + len * 5.0 / 9.0, starts[2] + 0.35 };
        }
        catch { return fallback; }
    }

    internal static Transform[] FindTiles(Transform tiles, params string[] names)
    {
        return names.Select(n => tiles.Find(n)).Where(t => t != null).ToArray();
    }

    internal static GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size, float rotZ, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        go.SetActive(false);
        return go;
    }

    // ======================================================================
    internal static void Act(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target,
        double start, double endTime)
    {
        var track = timeline.CreateTrack<ActivationTrack>(group, name);
        track.postPlaybackState = ActivationTrack.PostPlaybackState.Inactive;
        TimelineClip clip = track.CreateDefaultClip();
        clip.start = start;
        clip.duration = System.Math.Max(0.05, endTime - start);
        clip.displayName = "Active";
        director.SetGenericBinding(track, target);
    }

    internal static void AddAudio(AudioTrack track, AudioClip audio, double start, string label)
    {
        TimelineClip clip = track.CreateClip(audio);
        clip.start = start;
        clip.duration = audio.length;
        clip.displayName = label;
    }

    internal static T Load<T>(string relPath) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(Root + relPath);
    }

    internal static Sprite SpriteAt(string file, Vector4 border)
    {
        string path = UiDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        var st = new TextureImporterSettings();
        imp.ReadTextureSettings(st);
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteBorder != border || imp.spritePixelsPerUnit != 100f ||
            st.spriteMeshType != SpriteMeshType.FullRect)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.spriteBorder = border;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;   // needed for sliced SpriteRenderers (resizable plaques)
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}

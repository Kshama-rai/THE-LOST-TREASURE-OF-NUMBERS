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
// Scene 7 – "The Final Cipher" (S7_01 .. S7_07), built ON THE TIMELINE in Level3, after everything already on it
// (after the learner's own fade/teleport in front of the round vault).
//
//   S7_01 / S7_02 -> the player walks slowly up to the vault (keys appended after the player's recording)
//   S7_03         -> the three T tiles light together, then U T; the caption "T + T + T = UT" appears
//   S7_04         -> question + A/B/C codes (Activation) ; Signal Emitter pauses; B = (T 5, U 1) resumes (DivisionQuestion)
//   S7_05         -> letters become digits 5 / 5 / +5 / 15, calculation glows, clicks + rumble
//   door          -> the existing 'Vault' door rolls aside (copies switched on one after another; the original is not changed)
//   S7_06 / S7_07 -> the stone tablet inside; the player steps closer, then pulls back at the end
//
// Existing objects used: the 'Vault' door, its stone base, the corridor torches. Everything else is new and inactive
// until the timeline switches it on. Warm point lights are short-range and realtime (no baking anywhere).
public static class Scene7FinalCipherTimelineBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string PrefabPath = UiDir + "S7_VaultCode_UI.prefab";
    const string GroupName = "S7 Final Cipher";
    const string UiName = "S7_VaultCode_UI", OldUiName = "S7_CodeQuestion_UI", InscrName = "S7_VaultInscription", CaptionName = "S7_Caption",
                 PlatesName = "S7_CodePanel", TabletName = "S7_StoneTablet", LightsName = "S7_VaultLights",
                 DoorName = "S7_VaultDoorOpening", SfxName = "S7_SFX";
    const string LabelPrefix = "S7FC ";
    const string Question = "Which digits make\nthe calculation correct?";   // two lines
    const string Prompt = "CLICK THE CORRECT CODE.";
    static readonly string[] Options = { "A.  T = 2,  U = 1", "B.  T = 5,  U = 1", "C.  T = 3,  U = 1" };
    static readonly string[] PlateText = { "T = 2\nU = 1", "T = 5\nU = 1", "T = 3\nU = 1" };
    const int Correct = 1;   // B
    const int DoorSteps = 18;
    const double DoorSeconds = 5.0;
    static readonly Color Engrave = new Color32(0x3B, 0x24, 0x0E, 0xFF);

    [MenuItem("Tools/Scene 7/Build Final Cipher on Timeline (Level3) %#&l")]   // Ctrl+Shift+Alt+L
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
        Transform vault = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Vault" && t.parent != null && t.parent.name == "Stone_Base");
        if (director == null || square == null || vault == null)
        {
            Debug.LogError($"[S7] Missing: director={director != null} Scene5_MagicSquare={square != null} Stone_Base/Vault={vault != null}");
            return;
        }
        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));
        AnimationTrack playerTrack = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(t => director.GetGenericBinding(t) is Animator a && a.gameObject.name == "player (1)");
        AnimationClip playerClip = playerTrack != null ? playerTrack.infiniteClip : null;
        var vo = new AudioClip[8];
        string[] voFiles = { null, "S7_01_FinalVault", "S7_02_LettersDigits", "S7_03_AddingThreeTimes", "S7_04_PromptCode",
                             "S7_05_CryptarithmSolved", "S7_06_NoTreasure", "S7_07_ReturnBegin" };
        for (int i = 1; i <= 7; i++) vo[i] = Load<AudioClip>("VoiceOvers/Scene_7/" + voFiles[i] + ".mp3");
        AudioClip wrong = Load<AudioClip>("bg sound/wrong.mp3"), right = Load<AudioClip>("bg sound/right.mp3");
        AudioClip clicks = Load<AudioClip>("bg sound/rotate sound.mp3"), rumble = Load<AudioClip>("bg sound/homedoorsound.mp3");
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(PauseSignalPath);
        SignalReceiver receiver = square.transform.Find("S5_MagicSum_Signals")?.GetComponent<SignalReceiver>();
        if (audioTrack == null || playerClip == null || vo.Skip(1).Any(v => v == null) || pauseSignal == null || receiver == null)
        {
            Debug.LogError($"[S7] Missing: Audio Track={audioTrack != null} player clip={playerClip != null} " +
                           $"VOs={string.Join(",", vo.Skip(1).Select(v => v != null ? "ok" : "MISSING"))} pause={pauseSignal != null} receiver={receiver != null}");
            return;
        }
        var px = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.x");
        var py = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y");
        var pz = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.z");

        // ---------------- times (start after everything that is already there) ----------------
        AnimationCurve cz0 = AnimationUtility.GetEditorCurve(playerClip, pz);
        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName);
        bool Mine(TrackAsset t) { for (var p = t.parent as TrackAsset; p != null; p = p.parent as TrackAsset) if (p.name == GroupName) return true; return false; }
        double prevEnd = timeline.GetOutputTracks().Where(t => !Mine(t))
            .SelectMany(t => t.GetClips()).Where(c => !c.displayName.StartsWith(LabelPrefix)).Select(c => c.end).DefaultIfEmpty(0).Max();
        // the start of a previous build is remembered (EditorPrefs) so a rebuild removes exactly its own player keys
        double s7Start;
        if (built && EditorPrefs.HasKey("S7FC_Start")) s7Start = EditorPrefs.GetFloat("S7FC_Start");
        else s7Start = System.Math.Round(System.Math.Max(prevEnd, cz0.keys.Last().time) + 0.3, 2);

        if (built && !EditorUtility.DisplayDialog("Scene 7 – Final Cipher (Timeline)",
                "This step already exists in Level3.\n\nRebuild it? Only its own group, its S7 voice clips, its scene objects and the " +
                "player keys it added are replaced. The prefab in Level3_UI (with your edits) is kept.", "Rebuild", "Cancel"))
            return;
        Undo.RecordObject(playerClip, "Build Scene 7");
        RemovePrevious(scene, director, timeline, audioTrack, playerClip, new[] { px, py, pz }, s7Start);
        EditorPrefs.SetFloat("S7FC_Start", (float)s7Start);

        // ---------------- vault geometry ----------------
        Bounds b = new Bounds(vault.position, Vector3.zero); bool any = false;
        foreach (Renderer r in vault.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
        AnimationCurve cx = AnimationUtility.GetEditorCurve(playerClip, px), cy = AnimationUtility.GetEditorCurve(playerClip, py),
                       cz = AnimationUtility.GetEditorCurve(playerClip, pz);
        Vector3 offPos = playerTrack.infiniteClipOffsetPosition; Quaternion offRot = Quaternion.Euler(playerTrack.infiniteClipOffsetEulerAngles);
        Vector3 learner = offPos + offRot * new Vector3(cx.keys.Last().value, cy.keys.Last().value, cz.keys.Last().value);
        Vector3 toVault = b.center - learner; toVault.y = 0f; toVault.Normalize();
        Vector3 toLearner = -toVault, sideR = Vector3.Cross(Vector3.up, toVault);
        float radius = Mathf.Max(Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(sideR.x), 0f, Mathf.Abs(sideR.z)))), b.size.y) * 0.5f;
        float depthHalf = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(toVault.x), 0f, Mathf.Abs(toVault.z))));
        Vector3 front = b.center + toLearner * (depthHalf + 0.03f);
        Quaternion facing = Quaternion.LookRotation(toVault, Vector3.up);   // text readable from the learner, straight (not turned)

        // ---------------- sprites / style ----------------
        Sprite tileSp  = SpriteAt("S7_StoneTile.png", new Vector4(40, 40, 40, 40));
        Sprite glowSp  = SpriteAt("S6_PlaqueGlow.png", Vector4.zero);
        Sprite plaqueSp = SpriteAt("S6_StepPlaque.png", new Vector4(44, 44, 44, 44));
        Sprite panelSp = SpriteAt("S5Q_QuestionPanel.png", new Vector4(110, 110, 110, 110));
        Sprite buttonSp = SpriteAt("S5Q_OptionButton.png", new Vector4(60, 30, 60, 30));
        Sprite gemSp = SpriteAt("S5Q_GemOrnament.png", Vector4.zero), smallSp = SpriteAt("S5Q_SmallDiamond.png", Vector4.zero);
        TMP_Text style = square.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.text.Trim() == "8");

        // ---------------- inscription on the vault: T / T / +T / UT, and the digit version ----------------
        float s = radius * 0.24f;   // tile size
        var inscr = new GameObject(InscrName);
        Undo.RegisterCreatedObjectUndo(inscr, "Build Scene 7");
        inscr.transform.SetPositionAndRotation(front, facing);
        float cU = -0.56f * s, cT = 0.56f * s;
        float[] rowY = { 1.75f * s, 0.62f * s, -0.51f * s, -1.95f * s };
        GameObject letters = Child(inscr.transform, "Letters"), lettersT = Child(inscr.transform, "Lit_T"), lettersUT = Child(inscr.transform, "Lit_UT");
        GameObject digits = Child(inscr.transform, "Digits");
        for (int r = 0; r < 3; r++)
        {
            Tile(letters.transform, "T" + (r + 1), "T", new Vector2(cT, rowY[r]), s, style, glowSp, tileSp, false);
            Glow(lettersT.transform, "Glow_T" + (r + 1), new Vector2(cT, rowY[r]), s * 1.9f, s * 1.9f, glowSp);
            Tile(digits.transform, "Five" + (r + 1), "5", new Vector2(cT, rowY[r]), s, style, glowSp, tileSp, true);
        }
        Text(letters.transform, "Plus", "+", new Vector2(cU, rowY[2]), new Vector2(s, s), style, Engrave, -0.006f);
        Text(digits.transform, "Plus", "+", new Vector2(cU, rowY[2]), new Vector2(s, s), style, new Color32(0x6B, 0x3A, 0x05, 0xFF), -0.006f);
        Bar(letters.transform, "Line", new Vector2(0f, -1.22f * s), new Vector2(2.4f * s, 0.09f * s), tileSp, Engrave);
        Bar(digits.transform, "Line", new Vector2(0f, -1.22f * s), new Vector2(2.4f * s, 0.09f * s), tileSp, new Color32(0x6B, 0x3A, 0x05, 0xFF));
        Tile(letters.transform, "U", "U", new Vector2(cU, rowY[3]), s, style, glowSp, tileSp, false);
        Tile(letters.transform, "T_result", "T", new Vector2(cT, rowY[3]), s, style, glowSp, tileSp, false);
        Glow(lettersUT.transform, "Glow_U", new Vector2(cU, rowY[3]), s * 1.9f, s * 1.9f, glowSp);
        Glow(lettersUT.transform, "Glow_T", new Vector2(cT, rowY[3]), s * 1.9f, s * 1.9f, glowSp);
        Tile(digits.transform, "One", "1", new Vector2(cU, rowY[3]), s, style, glowSp, tileSp, true);
        Tile(digits.transform, "Five_result", "5", new Vector2(cT, rowY[3]), s, style, glowSp, tileSp, true);
        letters.SetActive(false); lettersT.SetActive(false); lettersUT.SetActive(false); digits.SetActive(false);

        // ---------------- caption "T + T + T = UT": a carved stone plate left of the inscription ----------------
        var caption = new GameObject(CaptionName);
        Undo.RegisterCreatedObjectUndo(caption, "Build Scene 7");
        caption.transform.SetPositionAndRotation(front - sideR * (radius * 0.62f) + Vector3.up * (radius * 0.42f) + toLearner * 0.25f, facing);
        var cs = Child(caption.transform, "Stone").AddComponent<SpriteRenderer>();
        cs.sprite = tileSp; cs.transform.localScale = new Vector3(2.2f / tileSp.bounds.size.x, 0.8f / tileSp.bounds.size.y, 1f);   // simple scale: clean border
        Text(caption.transform, "Text", "T + T + T = UT", Vector2.zero, new Vector2(1.75f, 0.42f), style, Engrave, -0.01f);
        caption.SetActive(false);

        // ---------------- vault UI (prefab): carved question on the top ring, three gold code plates beneath the
        // inscription (the learner clicks the plate itself), small carved prompt under them ----------------
        GameObject ui;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) ui = (GameObject)PrefabUtility.InstantiatePrefab(existing, scene);
        else
        {
            ui = MakeVaultUi(tileSp, plaqueSp, glowSp, style, right, wrong, radius);
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui, PrefabPath, InteractionMode.AutomatedAction);
        }
        Undo.RegisterCreatedObjectUndo(ui, "Build Scene 7");
        ui.name = UiName;
        ui.transform.SetPositionAndRotation(front + toLearner * 0.06f, facing);   // on the vault face, straight
        ui.transform.localScale = Vector3.one * 0.001f;                           // 1 canvas unit = 1 mm
        Transform qPanel = ui.transform.Find("QuestionBanner"), opts = ui.transform.Find("Codes"), prompt = ui.transform.Find("PromptPlaque");
        GameObject plateLitB = ui.transform.Find("Codes/Code_B/Lit")?.gameObject;
        var quiz = ui.GetComponent<DivisionQuestion>();
        Transform[] click = Enumerable.Range(0, 3).Select(i => ui.transform.Find($"Codes/Code_{"ABC"[i]}/Click")).ToArray();
        if (qPanel == null || opts == null || quiz == null || plateLitB == null || click.Any(c => c == null))
        { Debug.LogError("[S7] The vault UI prefab is incomplete (QuestionBanner / Codes / Code_A,B,C/Click / Code_B/Lit)."); return; }
        quiz.nextTimeline = director;
        PrefabUtility.RecordPrefabInstancePropertyModifications(quiz);

        // ---------------- stone tablet inside the vault ----------------
        var tablet = new GameObject(TabletName);
        Undo.RegisterCreatedObjectUndo(tablet, "Build Scene 7");
        Vector3 tabletPos = b.center + toVault * (depthHalf + 0.9f);
        tabletPos.y = b.min.y;
        tablet.transform.SetPositionAndRotation(tabletPos, facing);
        Material stoneMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/S5_SandstoneBlock.mat");
        Prim(tablet.transform, PrimitiveType.Cube, "Pedestal", new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 0.7f), stoneMat);
        Prim(tablet.transform, PrimitiveType.Cube, "Tablet", new Vector3(0f, 1.65f, 0f), new Vector3(3.0f, 1.5f, 0.2f), stoneMat);
        Text(tablet.transform, "Carving", "RETURN TO WHERE YOUR JOURNEY BEGAN.\nTHE TREASURE HAS ALWAYS BEEN BEFORE YOUR EYES.",
             new Vector2(0f, 1.65f), new Vector2(2.8f, 1.2f), style, Engrave, -0.11f);
        tablet.SetActive(false);

        // ---------------- warm lights (short range, realtime) ----------------
        var lights = new GameObject(LightsName);
        Undo.RegisterCreatedObjectUndo(lights, "Build Scene 7");
        PointLight(lights.transform, "Vault_Left", front - sideR * (radius + 0.8f) + Vector3.up * (radius * 0.6f) + toLearner * 1.0f, 1.8f, 7f);
        PointLight(lights.transform, "Vault_Right", front + sideR * (radius + 0.8f) + Vector3.up * (radius * 0.6f) + toLearner * 1.0f, 1.8f, 7f);
        PointLight(lights.transform, "Tablet_Light", tabletPos + Vector3.up * 2.4f + toLearner * 0.6f, 2.2f, 5f);
        Transform tabletLight = lights.transform.Find("Tablet_Light");
        tabletLight.gameObject.SetActive(false);
        lights.SetActive(false);

        // ---------------- door rolling aside: copies of the original, one per step ----------------
        var doorRoot = new GameObject(DoorName);
        Undo.RegisterCreatedObjectUndo(doorRoot, "Build Scene 7");
        var doorSteps = new List<GameObject>();
        float slide = radius * 2f + 0.3f;
        for (int i = 1; i <= DoorSteps; i++)
        {
            float k = Mathf.SmoothStep(0f, 1f, i / (float)DoorSteps);
            float dist = slide * k;
            Quaternion roll = Quaternion.AngleAxis(-dist / radius * Mathf.Rad2Deg, toLearner);   // rolling like a stone wheel
            GameObject c = Object.Instantiate(vault.gameObject, doorRoot.transform);
            c.name = i == DoorSteps ? "Vault_Open" : $"Vault_Step_{i:00}";
            c.transform.position = b.center - sideR * dist + roll * (vault.position - b.center);
            c.transform.rotation = roll * vault.rotation;
            c.transform.localScale = vault.lossyScale;
            c.SetActive(false);
            doorSteps.Add(c);
        }

        var sfxGo = new GameObject(SfxName);
        Undo.RegisterCreatedObjectUndo(sfxGo, "Build Scene 7");
        var sfx = sfxGo.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f;

        // ---------------- TIMELINE ----------------
        double L(int i) => vo[i].length;
        double a1 = s7Start, a2 = a1 + L(1) + 0.4, a3 = a2 + L(2) + 0.4;
        List<double[]> ph3 = Phrases(vo[3], 0.22f);
        double cUT = a3 + (ph3.Count >= 2 ? ph3[1][0] : L(3) * 0.45);   // "The answer has two digits..."
        double a4 = a3 + L(3) + 0.4;
        double v4 = a4 + 0.5;
        double tPause = v4 + L(4) + 0.07;
        double t5 = tPause + 0.3, a5 = tPause + 1.0;
        double tOpen = a5 + L(5) + 0.3, opened = tOpen + DoorSeconds;
        double a6 = opened + 0.3, a7 = a6 + L(6) + 0.6;
        double end = a7 + L(7) + 3.5;

        // player: walk in during S7_01, closer during S7_02 (focus on the inscription), a step towards the tablet during S7_06,
        // pull away at the end
        Vector3 Local(Vector3 world) => Quaternion.Inverse(offRot) * (world - offPos);
        Vector3 stopNear = front + toLearner * 8.0f, stopMid = Vector3.Lerp(learner, stopNear, 0.55f);   // whole vault + panels in view
        Vector3 stopTablet = front + toLearner * 2.5f, pullBack = front + toLearner * 10.5f;
        cx = AnimationUtility.GetEditorCurve(playerClip, px); cy = AnimationUtility.GetEditorCurve(playerClip, py); cz = AnimationUtility.GetEditorCurve(playerClip, pz);
        float y0 = cy.keys.Last().value;
        Vector3 l0 = Local(learner), l1 = Local(stopMid), l2 = Local(stopNear), l3 = Local(stopTablet), l4 = Local(pullBack);
        FlattenLast(cx); FlattenLast(cy); FlattenLast(cz);
        void K(double t, Vector3 l) { cx.AddKey(new Keyframe((float)t, l.x, 0f, 0f)); cy.AddKey(new Keyframe((float)t, y0, 0f, 0f)); cz.AddKey(new Keyframe((float)t, l.z, 0f, 0f)); }
        K(a1, l0); K(a1 + L(1), l1); K(a2, l1); K(a2 + L(2), l2);
        K(a6, l2); K(a6 + L(6) + 0.4, l3); K(a7 + L(7), l3); K(end, l4);
        AnimationUtility.SetEditorCurve(playerClip, px, cx); AnimationUtility.SetEditorCurve(playerClip, py, cy); AnimationUtility.SetEditorCurve(playerClip, pz, cz);
        EditorUtility.SetDirty(playerClip);

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        AddAudio(audioTrack, vo[1], a1, LabelPrefix + voFiles[1]);
        AddAudio(audioTrack, vo[2], a2, LabelPrefix + voFiles[2]);
        AddAudio(audioTrack, vo[3], a3, LabelPrefix + voFiles[3]);
        AddAudio(audioTrack, vo[4], v4, LabelPrefix + voFiles[4]);
        AddAudio(audioTrack, vo[5], a5, LabelPrefix + voFiles[5]);
        AddAudio(audioTrack, vo[6], a6, LabelPrefix + voFiles[6]);
        AddAudio(audioTrack, vo[7], a7, LabelPrefix + voFiles[7]);

        Final(timeline, director, group, "S7 Vault Lights", lights, a1, end);
        Final(timeline, director, group, "S7 Inscription Root", inscr, a1, end);
        Act(timeline, director, group, "S7 Letters T T +T UT", letters, a1, t5);
        Act(timeline, director, group, "S7 Three T glow together", lettersT, a3 + 0.2, t5);
        Act(timeline, director, group, "S7 UT glows", lettersUT, cUT, t5);
        Act(timeline, director, group, "S7 Caption T+T+T=UT", caption, a3 + 0.9, tOpen);
        Act(timeline, director, group, "S7 Code Plates", opts.gameObject, a1, tOpen);
        Act(timeline, director, group, "S7 Question (carved banner)", qPanel.gameObject, a4, tOpen);
        if (prompt != null) Act(timeline, director, group, "S7 Prompt: Click the correct code", prompt.gameObject, a4 + 0.5, tPause + 0.6);
        for (int i = 0; i < 3; i++) Act(timeline, director, group, $"S7 Click {"ABC"[i]}", click[i].gameObject, tPause - 0.05, tPause + 0.6);
        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "S7 Pause For Code");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal; emitter.emitOnce = true; emitter.retroactive = false;

        Act(timeline, director, group, "S7 Digits 5 5 +5 15 (glowing)", digits, t5, tOpen);
        Act(timeline, director, group, "S7 Code B glows", plateLitB, t5, tOpen);
        var sfxTrack = timeline.CreateTrack<AudioTrack>(group, "S7 SFX");
        director.SetGenericBinding(sfxTrack, sfx);
        if (clicks != null) AddAudio(sfxTrack, clicks, a5 + 2.0, "Metallic clicks");
        if (rumble != null) AddAudio(sfxTrack, rumble, tOpen, "Stone rumble – vault opens");

        // the original door: ON until it starts to open (it is not changed), then the rolling copies take over
        var orig = timeline.CreateTrack<ActivationTrack>(group, "S7 Original Vault Door (ON until it opens)");
        orig.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
        TimelineClip oc = orig.CreateDefaultClip(); oc.start = 0; oc.duration = tOpen; oc.displayName = "Active";
        director.SetGenericBinding(orig, vault.gameObject);
        var doorGroup = timeline.CreateTrack<GroupTrack>(group, "S7 Vault Door Rolling");
        double stepLen = DoorSeconds / DoorSteps;
        for (int i = 0; i < doorSteps.Count; i++)
        {
            double st = tOpen + i * stepLen;
            if (i == doorSteps.Count - 1) Final(timeline, director, doorGroup, "S7 Vault Open", doorSteps[i], st, end);
            else Act(timeline, director, doorGroup, "S7 " + doorSteps[i].name, doorSteps[i], st, st + stepLen);
        }
        Final(timeline, director, group, "S7 Stone Tablet", tablet, tOpen, end);
        Final(timeline, director, group, "S7 Tablet Light", tabletLight.gameObject, tOpen + 1.0, end);

        EditorUtility.SetDirty(timeline); EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;
        Debug.Log($"[S7] Built after {prevEnd:F2}s. Vault centre {b.center} radius {radius:F2}. S7_01 {a1:F2}, S7_02 {a2:F2}, S7_03 {a3:F2} (UT {cUT:F2}), " +
                  $"question {a4:F2}, PAUSE {tPause:F2} (B: T=5 U=1), digits {t5:F2}, S7_05 {a5:F2}, door {tOpen:F2}-{opened:F2}, " +
                  $"S7_06 {a6:F2}, S7_07 {a7:F2}, end {end:F2}. Group '{GroupName}'.");
    }


    // World-space canvas on the vault face (1 unit = 1 mm). Everything is a normal UI object: move / resize / change font freely.
    static GameObject MakeVaultUi(Sprite stoneSp, Sprite plaqueSp, Sprite glowSp, TMP_Text style, AudioClip right, AudioClip wrong, float radius)
    {
        var root = new GameObject(UiName, typeof(RectTransform));
        ((RectTransform)root.transform).sizeDelta = new Vector2(radius * 2000f, radius * 2000f);
        root.transform.localScale = Vector3.one * 0.001f;
        root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        float r = radius * 1000f;
        Color32 engrave = new Color32(0x3B, 0x24, 0x0E, 0xFF);

        // carved question on the top ring (two lines)
        UnityEngine.UI.Image banner = Img("QuestionBanner", root.transform, stoneSp, new Vector2(0f, r * 0.84f), new Vector2(r * 1.0f, r * 0.24f), true);
        Txt("QuestionText", banner.transform, Vector2.zero, new Vector2(r * 0.9f, r * 0.2f), Question, r * 0.06f, engrave, style);
        banner.gameObject.SetActive(false);

        // three gold code plates beneath the inscription
        var codes = new GameObject("Codes", typeof(RectTransform));
        codes.transform.SetParent(root.transform, false);
        var quiz = root.AddComponent<DivisionQuestion>();
        var src = root.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f;
        var plates = new UnityEngine.UI.Image[3];
        Vector2 size = new Vector2(r * 0.4f, r * 0.23f);
        for (int i = 0; i < 3; i++)
        {
            var holder = new GameObject("Code_" + "ABC"[i], typeof(RectTransform));
            holder.transform.SetParent(codes.transform, false);
            ((RectTransform)holder.transform).anchoredPosition = new Vector2((i - 1) * r * 0.45f, -r * 0.72f);
            ((RectTransform)holder.transform).sizeDelta = size;
            if (i == Correct)
            {
                UnityEngine.UI.Image glow = Img("Lit", holder.transform, glowSp, Vector2.zero, new Vector2(size.x * 1.6f, size.y * 2.2f), false);
                glow.preserveAspect = false;
                glow.gameObject.SetActive(false);
            }
            plates[i] = Img("Plate", holder.transform, plaqueSp, Vector2.zero, size, true);
            Txt("Letter", holder.transform, new Vector2(0f, size.y * 0.5f + r * 0.045f), new Vector2(size.x, r * 0.08f), "ABC"[i].ToString(), r * 0.065f,
                new Color32(0x4A, 0x26, 0x05, 0xFF), style);
            Txt("Code", plates[i].transform, Vector2.zero, new Vector2(size.x * 0.85f, size.y * 0.85f), PlateText[i], r * 0.08f, engrave, style);

            var c = new GameObject("Click", typeof(RectTransform));
            c.transform.SetParent(holder.transform, false);
            ((RectTransform)c.transform).sizeDelta = size;
            var box = c.AddComponent<BoxCollider>(); box.size = new Vector3(size.x, size.y, 40f);
            var trigger = c.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
            var setEnabled = (UnityEngine.Events.UnityAction<bool>)System.Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction<bool>), box,
                typeof(Collider).GetProperty("enabled").GetSetMethod());
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(entry.callback, setEnabled, false);
            UnityEngine.Events.UnityAction select = i == 0 ? quiz.SelectOption1 : i == 1 ? (UnityEngine.Events.UnityAction)quiz.SelectOption2 : quiz.SelectOption3;
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(entry.callback, select);
            trigger.triggers.Add(entry);
            c.SetActive(false);
        }
        codes.SetActive(false);

        // carved prompt under the plates
        UnityEngine.UI.Image prompt = Img("PromptPlaque", root.transform, stoneSp, new Vector2(0f, -r * 0.93f), new Vector2(r * 0.7f, r * 0.1f), true);
        Txt("Text", prompt.transform, Vector2.zero, new Vector2(r * 0.64f, r * 0.08f), Prompt, r * 0.04f, engrave, style);
        prompt.gameObject.SetActive(false);

        quiz.option1 = plates[0]; quiz.option2 = plates[1]; quiz.option3 = plates[2];
        quiz.correctAnswer = Correct;
        quiz.wrongColor = new Color(1f, 0.42f, 0.42f, 1f);
        quiz.correctColor = new Color(0.55f, 1f, 0.55f, 1f);
        quiz.audioSource = src; quiz.wrongAudio = wrong; quiz.correctAudio = right;
        return root;
    }

    // ======================================================================
    static GameObject Child(Transform parent, string name)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); return go;
    }

    static void Tile(Transform parent, string name, string letter, Vector2 pos, float s, TMP_Text style, Sprite glowSp, Sprite tileSp, bool lit)
    {
        var t = Child(parent, name);
        t.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        if (lit) Glow(t.transform, "Glow", Vector2.zero, s * 1.9f, s * 1.9f, glowSp).transform.localPosition = new Vector3(0f, 0f, 0.004f);
        var st = Child(t.transform, "Stone");
        var sr = st.AddComponent<SpriteRenderer>(); sr.sprite = tileSp; sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(s, s);
        sr.color = lit ? new Color(1f, 0.93f, 0.7f) : Color.white;
        Text(t.transform, "Letter", letter, Vector2.zero, new Vector2(s * 0.8f, s * 0.8f), style, lit ? new Color32(0x6B, 0x3A, 0x05, 0xFF) : (Color32)Engrave, -0.008f);
    }

    static GameObject Glow(Transform parent, string name, Vector2 pos, float w, float h, Sprite glowSp)
    {
        var g = Child(parent, name);
        g.transform.localPosition = new Vector3(pos.x, pos.y, 0.002f);
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = glowSp;
        g.transform.localScale = new Vector3(w / glowSp.bounds.size.x, h / glowSp.bounds.size.y, 1f);
        return g;
    }

    static void Bar(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sp, Color c)
    {
        var g = Child(parent, name);
        g.transform.localPosition = new Vector3(pos.x, pos.y, -0.004f);
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.drawMode = SpriteDrawMode.Sliced; sr.size = size; sr.color = c;
    }

    static TextMeshPro Text(Transform parent, string name, string text, Vector2 pos, Vector2 size, TMP_Text style, Color color, float z)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, z);
        var tmp = go.AddComponent<TextMeshPro>();
        if (style != null) tmp.font = style.font;
        ((RectTransform)go.transform).sizeDelta = size;
        tmp.text = text;
        tmp.enableAutoSizing = true; tmp.fontSizeMin = 0.05f; tmp.fontSizeMax = 200f;
        tmp.enableWordWrapping = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        return tmp;
    }

    static void Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        if (m != null) g.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    static void PointLight(Transform parent, string name, Vector3 pos, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;   // never baked
    }

    static void FlattenLast(AnimationCurve c)
    {
        Keyframe last = c.keys[c.length - 1]; last.outTangent = 0f; c.MoveKey(c.length - 1, last);
    }

    static void Final(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target, double start, double end)
    {
        Act(timeline, director, group, name, target, start, end);
        group.GetChildTracks().OfType<ActivationTrack>().Last(t => t.name == name).postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
    }

    static void RemovePrevious(Scene scene, PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack,
        AnimationClip playerClip, EditorCurveBinding[] binds, double s7Start)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.displayName.StartsWith(LabelPrefix)) timeline.DeleteClip(c);
        string[] mine = { UiName, OldUiName, InscrName, CaptionName, PlatesName, TabletName, LightsName, DoorName, SfxName };
        foreach (GameObject g in scene.GetRootGameObjects().Where(g => mine.Contains(g.name)).ToList())
            Undo.DestroyObjectImmediate(g);
        foreach (var bind in binds)   // only the player keys this builder added (at/after the Scene 7 start)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(playerClip, bind);
            if (c == null) continue;
            for (int i = c.length - 1; i >= 0; i--) if (c.keys[i].time >= s7Start - 0.01) c.RemoveKey(i);
            AnimationUtility.SetEditorCurve(playerClip, bind, c);
        }
    }

    static List<double[]> Phrases(AudioClip clip, float gap)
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
                double sum = 0;
                for (int i = f * step * ch; i < (f + 1) * step * ch; i++) sum += data[i] * data[i];
                rms[f] = (float)System.Math.Sqrt(sum / (step * ch)); peak = Mathf.Max(peak, rms[f]);
            }
            float thr = peak * 0.06f; int quiet = 999, lastVoiced = -1; bool inSpeech = false;
            for (int f = 0; f < frames; f++)
            {
                if (rms[f] > thr)
                {
                    if (!inSpeech && quiet * win >= gap)
                    {
                        if (list.Count > 0) list[list.Count - 1][1] = (lastVoiced + 1) * win;
                        list.Add(new double[] { f * win, 0 });
                    }
                    inSpeech = true; quiet = 0; lastVoiced = f;
                }
                else { quiet++; if (quiet * win >= gap) inSpeech = false; }
            }
            if (list.Count > 0) list[list.Count - 1][1] = (lastVoiced + 1) * win;
        }
        catch { list.Clear(); }
        return list;
    }
}

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

// Editor-only: builds "Scene 4 – Solve the Exit Clue" inside Level2 and APPENDS it to the
// existing Timeline2 after the last existing clip. Existing clips/tracks are not modified.
public static class ExitClueBuilder
{
    const string ScenePath   = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level2.unity";
    const string Root        = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string SourceQ     = "WHICH RESULT WILL ALWAYS BE EVEN?";
    const string NewQ        = "WHICH EXPRESSION IS ALWAYS ODD?";
    const string ChamberName = "Scene5_MagicSquareChamber";

    static readonly Color Gold  = new Color(1f, 0.86f, 0.4f, 1f);
    static readonly Color Brown = new Color(0.29f, 0.13f, 0.02f, 1f);

    [MenuItem("Tools/Scene 4/Build Exit Clue (Level2)")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        if (FindRoot(scene, NewQ) != null)
        {
            EditorUtility.DisplayDialog("Exit Clue", "The Exit Clue is already built in Level2.", "OK");
            return;
        }

        GameObject src = FindRoot(scene, SourceQ);
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.playableAsset != null && d.playableAsset.name == "Timeline2");
        GameObject signalsRoot = FindRoot(scene, "script And signal");
        GameObject turnel = scene.GetRootGameObjects().FirstOrDefault(g => g.name.Trim() == "Turnel");
        Transform passage = turnel != null ? turnel.transform.Find("font_gate/Gate_Grp/Gate1/group10/Wood_Door 3") : null;

        if (src == null || director == null || signalsRoot == null || passage == null)
        {
            Debug.LogError($"[ExitClue] Missing: question={src != null} director={director != null} signals={signalsRoot != null} passage={passage != null}");
            return;
        }

        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track");
        AudioClip voPrompt  = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "VoiceOvers/Scene_4/S4_07_PromptExpression.mp3");
        AudioClip voCorrect = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "VoiceOvers/Scene_4/S4_08_ExpressionCorrect.mp3");
        if (audioTrack == null || voPrompt == null || voCorrect == null)
        {
            Debug.LogError($"[ExitClue] Missing audio track or VO clips. track={audioTrack != null} prompt={voPrompt != null} correct={voCorrect != null}");
            return;
        }

        // ------------------------------------------------------------------
        // 1. QUESTION CANVAS (copy of the existing Scene 4 question panel)
        // ------------------------------------------------------------------
        GameObject canvas = Object.Instantiate(src);
        canvas.name = NewQ;
        canvas.SetActive(false);
        canvas.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
        Transform c = canvas.transform;

        SetText(c, "Title/Title_Text", "WHICH EXPRESSION IS ALWAYS ODD\nFOR WHOLE-NUMBER VALUES OF n?", 0.1f);
        SetText(c, "Option_A/Option_A_Text", "A.  4n", 0.15f);
        SetText(c, "Option_B/Option_B_Text", "B.  2n + 1", 0.15f);
        SetText(c, "Option_C/Option_C_Text", "C.  6n + 2", 0.15f);
        SetText(c, "Prompt/Prompt_Text", "CLICK THE CORRECT EXPRESSION.", -1f);

        var question = canvas.GetComponent<DivisionQuestion>();
        if (question != null) question.correctAnswer = 1; // B

        TMP_Text refText = c.Find("Option_A/Option_A_Text").GetComponent<TMP_Text>();
        Transform multiply = c.Find("Result_Multiply");
        Transform plateSrc = multiply.Find("Equation");

        // Result group: B illumination + machine demonstration
        var result = NewRect("Result_OddProof", c, Vector2.zero, new Vector2(4.4f, 2.6f));
        multiply.Find("B_Highlight").SetParent(result, false);

        var demo = NewRect("Machine_Demo", result, new Vector2(0.85f, -0.2f), new Vector2(2.5f, 2.0f));
        GameObject header = NewText("Demo_Header", demo, new Vector2(0f, 0.72f), new Vector2(2.4f, 0.3f), refText,
            "THE MACHINE TESTS  n = 1, 2, 3", 0.1f, Gold);
        GameObject row1 = NewRow("Demo_n1", demo, 0.3f,  plateSrc, refText, 1);
        GameObject row2 = NewRow("Demo_n2", demo, -0.12f, plateSrc, refText, 2);
        GameObject row3 = NewRow("Demo_n3", demo, -0.54f, plateSrc, refText, 3);
        GameObject rule = NewText("Demo_Rule", demo, new Vector2(0f, -0.92f), new Vector2(2.45f, 0.3f), refText,
            "DOUBLE → ALWAYS EVEN    +1 → ALWAYS ODD", 0.095f, Gold);
        foreach (var go in new[] { header, row1, row2, row3, rule }) go.SetActive(false);
        result.gameObject.SetActive(false);

        foreach (string old in new[] { "Result_Multiply", "Result_Pairs", "Result_Subtraction" })
        {
            Transform t = c.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        Transform clickZones = c.Find("ClickZones");

        // ------------------------------------------------------------------
        // 2. MAGIC SQUARE CHAMBER (revealed beyond the passage)
        // ------------------------------------------------------------------
        GameObject chamber = BuildChamber(scene, out Light centreLight);
        chamber.SetActive(false);

        // ------------------------------------------------------------------
        // 3. SIGNALS + PASSAGE RELEASE
        // ------------------------------------------------------------------
        foreach (Transform t in passage.GetComponentsInChildren<Transform>(true))
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
        }

        var signalsGO = new GameObject("ExitClue_Signals");
        signalsGO.transform.SetParent(signalsRoot.transform, false);
        var receiver = signalsGO.AddComponent<SignalReceiver>();
        var release = signalsGO.AddComponent<PassageRelease>();
        release.passage = passage;
        release.openOffset = new Vector3(0f, -6.6f, 0f);
        release.openingDuration = 3f;
        release.revealObjects = new[] { chamber };
        release.revealLights = new[] { centreLight };
        release.audioSource = signalsGO.AddComponent<AudioSource>();
        release.audioSource.playOnAwake = false;
        string doorSfx = AssetDatabase.FindAssets("door t:AudioClip").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        if (doorSfx != null) release.openingAudio = AssetDatabase.LoadAssetAtPath<AudioClip>(doorSfx);

        SignalAsset pauseSignal = CreateSignal(Root + "secene 2/signal/tp8.signal");
        SignalAsset openSignal  = CreateSignal(Root + "secene 2/signal/exit passage open.signal");

        var pauseEvent = new UnityEvent();
        UnityEventTools.AddPersistentListener(pauseEvent, director.Pause);
        receiver.AddReaction(pauseSignal, pauseEvent);

        var openEvent = new UnityEvent();
        UnityEventTools.AddPersistentListener(openEvent, release.Open);
        receiver.AddReaction(openSignal, openEvent);

        // ------------------------------------------------------------------
        // 4. TIMELINE (appended after the last existing clip)
        // ------------------------------------------------------------------
        double end = timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Max(cl => cl.end);
        double tCanvas = end + 0.3;
        double tPrompt = tCanvas + 0.2;
        double tPause  = tPrompt + voPrompt.length + 0.1;
        double tResult = tPause + 0.3;
        double tCorrect = tPause + 0.5;
        double tDoor   = tCorrect + voCorrect.length - 2.2;
        double tEnd    = tDoor + 4.0;

        AddAudio(audioTrack, voPrompt, tPrompt, "S4_07_PromptExpression");
        AddAudio(audioTrack, voCorrect, tCorrect, "S4_08_ExpressionCorrect");

        AddActivation(timeline, director, "X_Canvas", canvas, tCanvas, tDoor);
        AddActivation(timeline, director, "X_ClickZones", clickZones.gameObject, tPause - 0.05, tPause + 0.5);
        AddActivation(timeline, director, "X_Result", result.gameObject, tResult, tDoor);
        AddActivation(timeline, director, "X_Demo_Header", header, tResult, tDoor);
        AddActivation(timeline, director, "X_Demo_n1", row1, tPause + 1.2, tDoor);
        AddActivation(timeline, director, "X_Demo_n2", row2, tPause + 2.2, tDoor);
        AddActivation(timeline, director, "X_Demo_n3", row3, tPause + 3.2, tDoor);
        AddActivation(timeline, director, "X_Demo_Rule", rule, tPause + 4.6, tDoor);
        var chamberTrack = AddActivation(timeline, director, "X_Chamber", chamber, tDoor, tEnd);
        chamberTrack.postPlaybackState = ActivationTrack.PostPlaybackState.Active;

        var signalTrack = timeline.CreateTrack<SignalTrack>(null, "ExitClue Signal Track");
        director.SetGenericBinding(signalTrack, receiver);
        AddSignal(signalTrack, pauseSignal, tPause);
        AddSignal(signalTrack, openSignal, tDoor);

        // ------------------------------------------------------------------
        // SAVE
        // ------------------------------------------------------------------
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[ExitClue] Built. Canvas {tCanvas:F2}s, prompt VO {tPrompt:F2}s, pause {tPause:F2}s, " +
                  $"correct VO {tCorrect:F2}s, passage opens {tDoor:F2}s, end {tEnd:F2}s");
    }

    // ======================================================================
    // CHAMBER
    // ======================================================================
    static GameObject BuildChamber(Scene scene, out Light centreLight)
    {
        Material tileMat  = AssetDatabase.LoadAssetAtPath<Material>(Root + "secene 2/Scene4/PlaqueDarkStone.mat");
        Material wallMat  = AssetDatabase.LoadAssetAtPath<Material>(Root + "Model/Materials/Turnel-Stone_Vault_01.mat");
        Material haloMat  = AssetDatabase.LoadAssetAtPath<Material>(Root + "secene 2/Scene4/SunHalo.mat");

        var chamber = new GameObject(ChamberName);
        SceneManager.MoveGameObjectToScene(chamber, scene);
        chamber.transform.position = new Vector3(-0.4f, 0f, -127f);

        var back = Primitive(PrimitiveType.Cube, "Tile_Backing", chamber.transform,
            new Vector3(0f, 4.0f, -0.3f), new Vector3(4.9f, 4.9f, 0.3f), wallMat != null ? wallMat : tileMat);

        // Magic square 8 1 6 / 3 _ _ / 4 9 2  (centre and one middle-row tile still missing)
        string[,] values = { { "8", "1", "6" }, { "3", "", "" }, { "4", "9", "2" } };
        const float step = 1.45f;
        for (int r = 0; r < 3; r++)
        for (int col = 0; col < 3; col++)
        {
            // learner looks towards -Z, so their left is +X
            var tile = new GameObject($"Tile_R{r + 1}C{col + 1}");
            tile.transform.SetParent(chamber.transform, false);
            tile.transform.localPosition = new Vector3((1 - col) * step, 4.0f + (1 - r) * step, 0f);

            Primitive(PrimitiveType.Cube, "Stone", tile.transform, Vector3.zero, new Vector3(1.3f, 1.3f, 0.3f), tileMat);

            if (values[r, col].Length > 0)
            {
                var num = new GameObject("Number");
                num.transform.SetParent(tile.transform, false);
                num.transform.localPosition = new Vector3(0f, 0f, 0.17f);
                num.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var tmp = num.AddComponent<TextMeshPro>();
                tmp.rectTransform.sizeDelta = new Vector2(1.1f, 1.1f);
                tmp.text = values[r, col];
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1f;
                tmp.fontSizeMax = 9f;
                tmp.color = new Color(1f, 0.82f, 0.35f, 1f);
                tmp.fontStyle = FontStyles.Bold;
            }
        }

        if (haloMat != null)
        {
            var halo = Primitive(PrimitiveType.Quad, "Centre_Glow", chamber.transform,
                new Vector3(0f, 4.0f, 0.2f), new Vector3(2.4f, 2.4f, 1f), haloMat);
            halo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        var lightGO = new GameObject("Chamber_CentreLight");
        lightGO.transform.SetParent(chamber.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 4.0f, 2.6f);
        centreLight = lightGO.AddComponent<Light>();
        centreLight.type = LightType.Point;
        centreLight.color = new Color(1f, 0.8f, 0.5f);
        centreLight.intensity = 2.2f;
        centreLight.range = 9f;
        centreLight.shadows = LightShadows.None;
        centreLight.lightmapBakeType = LightmapBakeType.Realtime;
        return chamber;
    }

    // ======================================================================
    // HELPERS
    // ======================================================================
    static GameObject FindRoot(Scene scene, string name) =>
        scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);

    static void SetText(Transform root, string path, string text, float size)
    {
        Transform t = root.Find(path);
        if (t == null) { Debug.LogWarning("[ExitClue] Text not found: " + path); return; }
        var tmp = t.GetComponent<TMP_Text>();
        tmp.text = text;
        if (size > 0f) tmp.fontSize = size;
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
        return rt;
    }

    static GameObject NewText(string name, Transform parent, Vector2 pos, Vector2 size, TMP_Text style,
        string text, float fontSize, Color color)
    {
        var rt = NewRect(name, parent, pos, size);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font = style.font;
        tmp.fontSharedMaterial = style.fontSharedMaterial;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.richText = true;
        tmp.enableWordWrapping = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.text = text;
        return rt.gameObject;
    }

    static GameObject NewRow(string name, Transform parent, float y, Transform plateSrc, TMP_Text style, int n)
    {
        GameObject row;
        if (plateSrc != null)
        {
            row = Object.Instantiate(plateSrc.gameObject, parent, false);
            row.name = name;
            for (int i = row.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(row.transform.GetChild(i).gameObject);
            var rt = (RectTransform)row.transform;
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(2.45f, 0.36f);
        }
        else row = NewRect(name, parent, new Vector2(0f, y), new Vector2(2.45f, 0.36f)).gameObject;

        string even = $"{2 * n}";
        string odd = $"{2 * n + 1}";
        NewText("Text", row.transform, Vector2.zero, new Vector2(2.4f, 0.34f), style,
            $"n = {n}:   2×{n} = {even} <color=#1E8C2A>(Even)</color>   →   {even} + 1 = {odd} <color=#B3261E>(Odd)</color>",
            0.085f, Brown);
        return row;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static SignalAsset CreateSignal(string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<SignalAsset>(path);
        if (existing != null) return existing;
        var s = ScriptableObject.CreateInstance<SignalAsset>();
        AssetDatabase.CreateAsset(s, path);
        return s;
    }

    static void AddAudio(AudioTrack track, AudioClip clip, double start, string label)
    {
        TimelineClip tc = track.CreateClip(clip);
        tc.start = start;
        tc.displayName = label;
    }

    static ActivationTrack AddActivation(TimelineAsset tl, PlayableDirector dir, string name, GameObject target,
        double start, double end)
    {
        var track = tl.CreateTrack<ActivationTrack>(null, name);
        TimelineClip clip = track.CreateDefaultClip();
        clip.start = start;
        clip.duration = end - start;
        clip.displayName = "Active";
        dir.SetGenericBinding(track, target);
        return track;
    }

    static void AddSignal(SignalTrack track, SignalAsset signal, double time)
    {
        var emitter = track.CreateMarker<SignalEmitter>(time);
        emitter.asset = signal;
        emitter.emitOnce = true;
        emitter.retroactive = false;
    }
}

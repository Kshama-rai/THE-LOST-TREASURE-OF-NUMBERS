using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

// Editor-only builder. Level 3 / Scene 9 "The Treasure Guardian's Quiz", built ON THE TIMELINE after Scene 8.
// Only Activation Tracks + Signal Emitters for the scene (no Animation Tracks), audio on the main tracks:
//   voice-overs -> "Audio Track", sound effects -> "Audio Track (1)", completion music -> the existing music lane,
//   the only fade = the main "fifo" on the top "Animation Track", the player moves only on its existing camera track.
//
//   start   : quiz chime, "THE TREASURE GUARDIAN'S QUIZ" banner, a carved stone tablet rises in front of the learner
//             (to the right of the open chest, which stays visible in the doorway)
//   Q1..Q5  : question + A/B/C on the tablet (same quiz script as Scene 5/6: wrong = red + soft wrong sound, try again;
//             right = green + right sound + the timeline continues), a Signal Emitter pauses for the answer,
//             each right answer lights one golden star on the tablet border
//   end     : "MASTER EXPLORER OF NUMBERS" emblem, celebration chime + uplifting music, congratulations VO,
//             wide shot of the temple entrance, "TREASURE HUNT COMPLETE!", fade out (main fifo, held on black)
//
// Scene 8 is only touched where it must be: its end-pause marker moves to the end of Scene 9 and the chest / sun /
// lights that stay on screen get their existing Activation clips lengthened to the end of Scene 9.
public static class Scene9GuardianQuizBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string S9Dir = Root + "Scene9_GuardianQuiz/";
    const string UiDir = Root + "Level3_UI/";
    const string GroupName = "S9 The Treasure Guardian's Quiz";
    const string RootName = "S9_GuardianQuiz";

    static readonly Vector3 QuizView = new Vector3(-0.2f, 5.6f, 8.0f);     // learner stays at the entrance
    static readonly Vector3 WideView = new Vector3(-0.2f, 6.4f, 14.0f);    // final wide shot

    struct Q { public string text; public string[] options; public int correct; public string vo; }
    static readonly Q[] Questions =
    {
        new Q { text = "A guardian has two taller guardians standing before it. What number should it display?", options = new[] { "A.  0", "B.  2", "C.  3" }, correct = 1, vo = "S9_01_QuizQ1" },
        new Q { text = "What is the sum of\ntwo odd numbers always?", options = new[] { "A.  Odd", "B.  Even", "C.  Sometimes odd,\nsometimes even" }, correct = 1, vo = "S9_02_QuizQ2" },
        new Q { text = "What is the magic sum of a 3 × 3 magic square using the numbers 1 to 9?", options = new[] { "A.  9", "B.  12", "C.  15" }, correct = 2, vo = "S9_03_QuizQ3" },
        new Q { text = "Find the next number:\n2, 3, 5, 8, 13, ?", options = new[] { "A.  18", "B.  21", "C.  26" }, correct = 1, vo = "S9_04_QuizQ4" },
        new Q { text = "If A + A = 8, which digit\ndoes A represent?", options = new[] { "A.  2", "B.  4", "C.  6" }, correct = 1, vo = "S9_05_QuizQ5" },
    };

    [MenuItem("Tools/Scene 9/Build The Treasure Guardian's Quiz on Timeline (Level3)")]
    internal static void Build()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        GameObject s8 = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S8_SecretOfTheSun");
        if (director == null || s8 == null) { Debug.LogError($"[S9] Missing: director={director != null} S8_SecretOfTheSun={s8 != null}"); return; }
        var timeline = (TimelineAsset)director.playableAsset;
        TrackAsset s8Group = timeline.GetRootTracks().FirstOrDefault(t => t is GroupTrack && t.name == "S8 The Secret of the Sun");
        AudioTrack vo = timeline.GetRootTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track");
        AudioTrack sfx = timeline.GetRootTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track (1)");
        AnimationTrack fadeTrack = timeline.GetRootTracks().OfType<AnimationTrack>().FirstOrDefault(t => t.name == "Animation Track");
        AudioTrack music = s8Group?.GetChildTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name.Contains("Music"));
        SignalReceiver receiver = s8.transform.Find("S8_SignalReceiver")?.GetComponent<SignalReceiver>();
        SignalAsset pause = AssetDatabase.LoadAssetAtPath<SignalAsset>(Root + "Scene8_SecretOfTheSun/S8_PauseForSun.signal");
        SignalAsset endPause = AssetDatabase.LoadAssetAtPath<SignalAsset>(Root + "Scene8_SecretOfTheSun/S8_EndPause.signal");
        AnimationClip fifo = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "animation/fifo.anim");
        AudioClip Clip(string p) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + p);
        AudioClip appear = Clip("bg sound/12appear sound.mp3"), chimeSoft = Clip("Scene8_SecretOfTheSun/Audio/S8_SoftAppear.wav"),
                  rumble = Clip("bg sound/homedoorsound.mp3"), celebrate = Clip("Scene8_SecretOfTheSun/Audio/S8_TreasureChime.wav"),
                  uplift = Clip("Scene8_SecretOfTheSun/Audio/S8_UpliftingTheme.wav"), right = Clip("bg sound/right.mp3"), wrong = Clip("bg sound/wrong.mp3");
        AudioClip[] qvo = Questions.Select(q => Clip("VoiceOvers/Scene_9/" + q.vo + ".mp3")).ToArray();
        AudioClip congrats = Clip("VoiceOvers/Scene_9/S9_06_Congratulations.mp3");
        var mainSrc = vo != null ? director.GetGenericBinding(vo) as AudioSource : null;
        if (s8Group == null || vo == null || sfx == null || fadeTrack == null || music == null || receiver == null || pause == null || endPause == null ||
            fifo == null || mainSrc == null || qvo.Any(c => c == null) || congrats == null || appear == null || uplift == null)
        {
            Debug.LogError($"[S9] Missing: S8 group={s8Group != null} Audio Track={vo != null} Audio Track (1)={sfx != null} fade track={fadeTrack != null} " +
                           $"music lane={music != null} S8_SignalReceiver={receiver != null} pause/end signals={pause != null}/{endPause != null} fifo={fifo != null} " +
                           $"Audio Source={mainSrc != null} VOs={qvo.Count(c => c != null)}/5 congrats={congrats != null} appear={appear != null}");
            return;
        }
        if (!AssetDatabase.IsValidFolder(S9Dir.TrimEnd('/'))) AssetDatabase.CreateFolder(Root.TrimEnd('/'), "Scene9_GuardianQuiz");
        var log = new List<string>();

        // ---------------- rebuild: remove only this builder's own things ----------------
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset c in g.GetChildTracks()) director.ClearGenericBinding(c);
            timeline.DeleteTrack(g);
        }
        foreach (AudioTrack t in new[] { vo, sfx, music })
            foreach (TimelineClip c in t.GetClips().Where(c => c.displayName.StartsWith("S9 ")).ToList()) timeline.DeleteClip(c);
        foreach (TimelineClip c in fadeTrack.GetClips().Where(c => c.start > 268.0).ToList()) timeline.DeleteClip(c);
        GameObject oldRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        // Scene 8's end pause is no longer the end of the module
        foreach (TrackAsset t in s8Group.GetChildTracks().OfType<SignalTrack>())
            foreach (IMarker m in t.GetMarkers().ToList())
                if (m is SignalEmitter se && se.asset == endPause) t.DeleteMarker(m);
        double s8End = s8Group.GetChildTracks().SelectMany(t => t.GetClips()).Where(c => !(c.asset is AudioPlayableAsset)).Select(c => c.end)
            .Where(e => e < 268.5).DefaultIfEmpty(267.82).Max();

        // ---------------- timing ----------------
        double t0 = System.Math.Round(s8End + 0.5, 2);
        double tTitle = t0 + 0.7, tTitleEnd = t0 + 4.2, tRise = tTitleEnd, riseDur = 2.4;   // title first, then the tablet rises
        var qStart = new double[5]; var qPause = new double[5];
        double cursor = tRise + riseDur + 0.4;
        for (int i = 0; i < 5; i++)
        {
            qStart[i] = cursor;
            qPause[i] = cursor + 0.3 + qvo[i].length + 0.15;
            cursor = qPause[i] + 1.6;
        }
        double tFinal = cursor, tCongrats = tFinal + 1.0, tWide = tCongrats + congrats.length + 0.4;
        double tComplete = tWide + 2.2, tFade = tComplete + 3.6, tEnd = tFade + 0.9, tBlack = tFade + 0.49;

        // ---------------- the stage ----------------
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "S9");
        SceneManager.MoveGameObjectToScene(root, scene);

        Vector3 tabletPos = new Vector3(QuizView.x - 1.45f, 0f, QuizView.z - 3.1f);   // ~25 deg right of the open chest
        float ground = GroundY(scene, tabletPos, root.transform, s8.transform);
        tabletPos.y = ground;
        Vector3 toTablet = tabletPos - QuizView; toTablet.y = 0f;
        Quaternion facing = Quaternion.Euler(0f, 180f, 0f);   // straight, like the quiz panels (not turned towards the learner)

        Material stone = AssetDatabase.LoadAssetAtPath<Material>(Root + "Scene8_SecretOfTheSun/S8_Sandstone.mat");
        Material goldTrim = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/S5_GoldTrim.mat");
        Material starDim = AssetDatabase.LoadAssetAtPath<Material>(Root + "Scene8_SecretOfTheSun/S8_AgedGold.mat");
        Material starLit = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/S5_GoldDot.mat");
        Material halo = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/UI/S5_TorchHaloMat.mat");
        Mesh star = StarMesh();

        // tablet: its saved pose is UNDER the ground; the "rise" trigger lifts it (Activation Track + S8ActivationMotion)
        var tablet = new GameObject("S9_StoneTablet").transform;
        tablet.SetParent(root.transform, false);
        tablet.position = tabletPos;
        tablet.rotation = facing;
        float slabBottom = QuizView.y - 2.05f, slabH = 3.15f, slabW = 2.45f, depth = 0.36f;
        float pedH = Mathf.Max(0.3f, slabBottom - ground);
        float slabCY = pedH + slabH / 2f;
        Part(tablet, "Pedestal", PrimitiveType.Cube, stone, new Vector3(0f, pedH / 2f, 0f), new Vector3(slabW + 0.45f, pedH, depth + 0.5f));
        Part(tablet, "Slab", PrimitiveType.Cube, stone, new Vector3(0f, slabCY, 0f), new Vector3(slabW, slabH, depth));
        Part(tablet, "Cap", PrimitiveType.Cube, stone, new Vector3(0f, pedH + slabH + 0.1f, 0f), new Vector3(slabW + 0.25f, 0.2f, depth + 0.12f));
        float fz = -depth / 2f - 0.02f;
        Part(tablet, "Gold_Top", PrimitiveType.Cube, goldTrim, new Vector3(0f, pedH + slabH - 0.06f, fz), new Vector3(slabW - 0.06f, 0.07f, 0.04f));
        Part(tablet, "Gold_Bottom", PrimitiveType.Cube, goldTrim, new Vector3(0f, pedH + 0.06f, fz), new Vector3(slabW - 0.06f, 0.07f, 0.04f));
        Part(tablet, "Gold_Left", PrimitiveType.Cube, goldTrim, new Vector3(-slabW / 2f + 0.06f, slabCY, fz), new Vector3(0.07f, slabH - 0.06f, 0.04f));
        Part(tablet, "Gold_Right", PrimitiveType.Cube, goldTrim, new Vector3(slabW / 2f - 0.06f, slabCY, fz), new Vector3(0.07f, slabH - 0.06f, 0.04f));

        // five carved stars along the top border: dim until the matching answer is right
        var starLitObjs = new GameObject[5];
        for (int i = 0; i < 5; i++)
        {
            var s = new GameObject("Star_" + (i + 1)).transform;
            s.SetParent(tablet, false);
            s.localPosition = new Vector3((i - 2) * 0.46f, pedH + slabH - 0.24f, fz - 0.03f);
            MeshPart(s, "Carved", star, starDim, Vector3.zero, 1f);
            var lit = new GameObject("Lit").transform;
            lit.SetParent(s, false);
            MeshPart(lit, "Gold", star, starLit, new Vector3(0f, 0f, -0.012f), 1.06f);
            if (halo != null) Glow(lit, halo, 0.55f);
            lit.gameObject.SetActive(false);
            starLitObjs[i] = lit.gameObject;
        }

        // question UIs (one prefab each, same look as the Scene 5/6 questions), placed on the tablet face
        // all five panels sit in ONE straight holder in front of the tablet (not on the turned tablet): move only the holder
        var panels = new GameObject(Scene9QuizPanelsStraight.HolderName).transform;
        panels.SetParent(root.transform, false);
        Vector3 toLearnerFlat = QuizView - tabletPos; toLearnerFlat.y = 0f; toLearnerFlat.Normalize();
        panels.position = tablet.TransformPoint(new Vector3(0f, slabCY + 0.1f, fz - 0.05f));   // flush on the (straight) tablet face
        panels.rotation = Quaternion.Euler(0f, 180f, 0f);   // straight, faces the learner
        var uis = new GameObject[5];
        for (int i = 0; i < 5; i++)
        {
            uis[i] = QuestionUi(i, Questions[i], right, wrong, director, mainSrc);
            if (uis[i] == null) { Debug.LogError("[S9] Could not build the question UI " + (i + 1)); return; }
            uis[i].transform.SetParent(panels, false);
            uis[i].transform.localPosition = Vector3.zero;
            uis[i].transform.localRotation = Quaternion.identity;
            uis[i].transform.localScale = Vector3.one * 0.00108f;
        }

        // the rise: saved pose under the ground, trigger lifts it by riseH
        float riseH = pedH + slabH + 0.6f;
        tablet.position = tabletPos - Vector3.up * riseH;
        var motions = new GameObject("S9_Motions").transform;
        motions.SetParent(root.transform, false);
        var riseGo = new GameObject("S9 Tablet rises");
        riseGo.transform.SetParent(motions, false);
        var rise = riseGo.AddComponent<S8ActivationMotion>();
        rise.target = tablet;
        rise.startLocalPosition = tablet.localPosition;
        rise.startLocalEuler = tablet.localEulerAngles;
        rise.moveBy = Vector3.up * riseH;
        rise.duration = (float)riseDur;
        riseGo.SetActive(false);
        tablet.gameObject.SetActive(false);

        // banners: title, emblem, "complete" (world-space canvases, existing art)
        Sprite header = CentreQuestionTimelineBuilder.SpriteAt("S6_PatternHeader.png", Vector4.zero);
        Sprite pill = CentreQuestionTimelineBuilder.SpriteAt("S5Q_PromptPill.png", new Vector4(124, 0, 124, 0));
        Sprite gem = CentreQuestionTimelineBuilder.SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        GameObject title = Banner(root.transform, "S9_QuizTitle", header, null, "THE TREASURE GUARDIAN'S QUIZ", 110f, new Color(1f, 0.98f, 0.92f),
            new Vector2(1650f, 308f), new Vector3(-0.2f, QuizView.y + 0.75f, 3.6f), QuizView, 0.0013f);
        const float emblemScale = 0.00072f;   // in front of the tablet, centred
        GameObject emblem = Banner(root.transform, "S9_MasterExplorerEmblem", pill, gem, "MASTER EXPLORER\nOF NUMBERS", 175f, new Color(1f, 0.84f, 0.38f),
            new Vector2(2500f, 560f), new Vector3(-0.2f, QuizView.y + 0.05f, QuizView.z - 2.1f), QuizView, emblemScale);
        for (int i = 0; i < 5; i++)
        {
            var s = new GameObject("EmblemStar_" + (i + 1)).transform;
            s.SetParent(emblem.transform, false);
            float a = (i - 2) * 0.32f;
            s.localPosition = new Vector3(Mathf.Sin(a) * 820f, 480f + Mathf.Cos(a) * 150f, -30f);
            s.localRotation = Quaternion.identity;
            MeshPart(s, "Gold", star, starLit, Vector3.zero, 1f / emblemScale * 0.75f);
            if (halo != null) Glow(s, halo, 0.42f / emblemScale);
        }
        GameObject complete = Banner(root.transform, "S9_TreasureHuntComplete", header, null, "TREASURE HUNT COMPLETE!", 112f, new Color(1f, 0.98f, 0.92f),
            new Vector2(1650f, 308f), new Vector3(-0.2f, WideView.y - 0.15f, WideView.z - 3.6f), WideView, 0.0018f);
        foreach (GameObject g in new[] { title, emblem, complete }) g.SetActive(false);

        // ---------------- TIMELINE ----------------
        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        void A(string name, GameObject target, double from, double to) => Act(timeline, director, group, name, target, from, to);
        void Sfx(AudioClip c, double at, float vol, string label) { if (c != null) AddAudio(sfx, c, at, vol, "S9 " + label); }

        Sfx(chimeSoft, t0, 0.5f, "Quiz activation chime");
        A("S9 Title: The Treasure Guardian's Quiz", title, tTitle, tTitleEnd);
        Sfx(appear, tTitle, 0.7f, "Title appear");
        A("S9 Stone tablet", tablet.gameObject, tRise, tEnd);
        A("S9 Tablet rises", riseGo, tRise, tEnd);
        Sfx(rumble, tRise, 0.4f, "Tablet rises (stone rumble)");

        var signals = timeline.CreateTrack<SignalTrack>(group, "S9 Quiz Signals");
        director.SetGenericBinding(signals, receiver);
        for (int i = 0; i < 5; i++)
        {
            Transform ui = uis[i].transform;
            double end = qPause[i] + 1.3;
            A($"S9 Q{i + 1} panel", ui.Find("QuestionPanel").gameObject, qStart[i] + 0.2, end);
            A($"S9 Q{i + 1} options", ui.Find("Options").gameObject, qStart[i] + 0.6, end);
            Transform prompt = ui.Find("PromptPlaque");
            if (prompt != null) A($"S9 Q{i + 1} prompt", prompt.gameObject, qStart[i] + 0.6, qPause[i] + 0.6);
            for (int k = 0; k < 3; k++)
                A($"S9 Q{i + 1} click {"ABC"[k]}", ui.Find($"Options/Option_{"ABC"[k]}/Click").gameObject, qPause[i] - 0.05, qPause[i] + 0.6);
            Sfx(appear, qStart[i] + 0.2, 0.7f, $"Q{i + 1} appear");
            AddAudio(vo, qvo[i], qStart[i] + 0.3, 1f, $"S9 Q{i + 1} {qvo[i].name}");
            var em = signals.CreateMarker<SignalEmitter>(qPause[i]);
            em.asset = pause; em.emitOnce = true; em.retroactive = false;
            A($"S9 Star {i + 1} lights", starLitObjs[i], qPause[i] + 0.35, tEnd);
        }

        A("S9 Master Explorer emblem", emblem, tFinal, tWide + 0.6);
        Sfx(celebrate, tFinal, 0.6f, "Celebration chime");
        AddAudio(music, uplift, tFinal, 0.18f, "S9 Completion music", System.Math.Min(uplift.length, tEnd - tFinal));
        AddAudio(vo, congrats, tCongrats, 1f, "S9 S9_06 Congratulations");
        A("S9 Treasure hunt complete", complete, tComplete, tEnd);
        Sfx(appear, tComplete, 0.7f, "Treasure hunt complete appear");

        TimelineClip fade = fadeTrack.CreateClip(fifo);
        fade.start = tFade;
        fade.displayName = "fifo";
        var endEm = signals.CreateMarker<SignalEmitter>(tBlack);
        endEm.asset = endPause; endEm.emitOnce = true; endEm.retroactive = false;

        // Scene 8 things that stay on screen (open chest, its glow, the sun, the warm light): lengthen their own clips
        int kept = 0;
        foreach (ActivationTrack at in s8Group.GetChildTracks().OfType<ActivationTrack>())
        {
            if (at.name.Contains("inscription") || at.name.Contains("title") || at.name.Contains("prompt") || at.name.Contains("Click")) continue;
            foreach (TimelineClip c in at.GetClips())
                if (c.end > s8End - 0.05 && c.end < tEnd) { c.duration = tEnd - c.start; kept++; }
        }

        log.Add(PlayerPath(timeline, director, t0, tWide));
        log.Add($"S9 {t0:F2}-{tEnd:F2}s: title {tTitle:F2}, tablet rises {tRise:F2}, Q1..Q5 at {string.Join(" / ", qStart.Select(x => x.ToString("F2")))} " +
                $"(pauses {string.Join(" / ", qPause.Select(x => x.ToString("F2")))}), emblem {tFinal:F2}, wide shot {tWide:F2}, complete {tComplete:F2}, fade {tFade:F2}, held black {tBlack:F2}");
        log.Add($"Scene 8: end pause moved to the end of Scene 9, {kept} chest/sun/light clips lengthened; tablet on ground y {ground:F2}");

        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        UnityEditor.Timeline.TimelineEditor.Refresh(UnityEditor.Timeline.RefreshReason.ContentsAddedOrRemoved);
        Debug.Log("[S9] Done.\n- " + string.Join("\n- ", log));
    }

    // ======================================================================
    static GameObject QuestionUi(int i, Q q, AudioClip right, AudioClip wrong, PlayableDirector director, AudioSource mainSrc)
    {
        Sprite panelSp = CentreQuestionTimelineBuilder.SpriteAt("S5Q_QuestionPanel.png", new Vector4(110, 110, 110, 110));
        Sprite buttonSp = CentreQuestionTimelineBuilder.SpriteAt("S5Q_OptionButton.png", new Vector4(60, 30, 60, 30));
        Sprite gemSp = CentreQuestionTimelineBuilder.SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        Sprite smallSp = CentreQuestionTimelineBuilder.SpriteAt("S5Q_SmallDiamond.png", Vector4.zero);
        Sprite pill = CentreQuestionTimelineBuilder.SpriteAt("S5Q_PromptPill.png", new Vector4(124, 0, 124, 0));
        string path = UiDir + $"S9_Q{i + 1}_UI.prefab";
        GameObject ui = CentreQuestionTimelineBuilder.MakeUi($"S9_Q{i + 1}_UI", q.text, q.options, q.correct, "CLICK THE CORRECT ANSWER.",
            panelSp, buttonSp, gemSp, smallSp, null, right, wrong);
        Object.DestroyImmediate(ui.GetComponent<AudioSource>());                  // uses the main Audio Source instead
        PrefabUtility.SaveAsPrefabAssetAndConnect(ui, path, InteractionMode.AutomatedAction);
        Scene5RestyleAndPerformance.RestyleQuestionUi(path);                       // purple prompt pill + hand, cream options

        // fit long texts + "Q1".."Q5" badge
        GameObject p = PrefabUtility.LoadPrefabContents(path);
        try
        {
            TMP_Text qt = p.transform.Find("QuestionPanel/QuestionText")?.GetComponent<TMP_Text>();
            if (qt != null)
            {
                qt.enableAutoSizing = true; qt.fontSizeMax = 128f; qt.fontSizeMin = 60f; qt.enableWordWrapping = true;
                ((RectTransform)qt.transform).sizeDelta = new Vector2(1720f, 470f);
            }
            foreach (TMP_Text ot in p.GetComponentsInChildren<TMP_Text>(true).Where(x => x.transform.parent != null && x.transform.parent.name.StartsWith("Option_")))
            {
                ot.enableAutoSizing = true; ot.fontSizeMax = 160f; ot.fontSizeMin = 56f; ot.enableWordWrapping = true;
                ((RectTransform)ot.transform).sizeDelta = new Vector2(1020f, 270f);
            }
            Transform panel = p.transform.Find("QuestionPanel");
            if (panel != null && pill != null)
            {
                var badge = new GameObject("Badge", typeof(RectTransform));
                badge.transform.SetParent(panel, false);
                var bi = badge.AddComponent<Image>();
                bi.sprite = pill; bi.type = Image.Type.Sliced; bi.raycastTarget = false;
                var brt = (RectTransform)badge.transform;
                brt.anchoredPosition = new Vector2(-760f, 250f);
                brt.sizeDelta = new Vector2(330f, 150f);
                var bt = new GameObject("Text", typeof(RectTransform));
                bt.transform.SetParent(badge.transform, false);
                var tmp = bt.AddComponent<TextMeshProUGUI>();
                tmp.text = "Q" + (i + 1); tmp.fontSize = 96f; tmp.fontStyle = FontStyles.Bold; tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.96f, 0.86f); tmp.raycastTarget = false;
                ((RectTransform)bt.transform).sizeDelta = new Vector2(300f, 140f);
                bt.transform.localPosition = new Vector3(0f, 0f, -2f);
            }
            PrefabUtility.SaveAsPrefabAsset(p, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(p); }

        var quiz = ui.GetComponent<DivisionQuestion>();
        quiz.nextTimeline = director;
        quiz.audioSource = mainSrc;
        PrefabUtility.RecordPrefabInstancePropertyModifications(quiz);
        return ui;
    }

    // ======================================================================
    static GameObject Banner(Transform parent, string name, Sprite bg, Sprite gem, string text, float size, Color color,
        Vector2 bgSize, Vector3 worldPos, Vector3 viewer, float scale)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = bgSize;
        go.transform.position = worldPos;
        Vector3 d = worldPos - viewer; d.y = 0f;
        go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        go.transform.localScale = Vector3.one * scale;
        if (bg != null)
        {
            var b = new GameObject("Background", typeof(RectTransform));
            b.transform.SetParent(go.transform, false);
            var im = b.AddComponent<Image>();
            im.sprite = bg; im.type = bg.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple; im.raycastTarget = false;
            ((RectTransform)b.transform).sizeDelta = bgSize;
        }
        if (gem != null)
        {
            var g = new GameObject("Gem", typeof(RectTransform));
            g.transform.SetParent(go.transform, false);
            var im = g.AddComponent<Image>();
            im.sprite = gem; im.preserveAspect = true; im.raycastTarget = false;
            ((RectTransform)g.transform).anchoredPosition = new Vector2(0f, bgSize.y / 2f + 40f);
            ((RectTransform)g.transform).sizeDelta = new Vector2(760f, 273f);
        }
        var tgo = new GameObject("Text", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        var tmp = tgo.AddComponent<TextMeshProUGUI>();
        tmp.text = text; tmp.fontSize = size; tmp.fontStyle = FontStyles.Bold; tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color; tmp.enableWordWrapping = true; tmp.raycastTarget = false; tmp.characterSpacing = 3f;
        ((RectTransform)tgo.transform).sizeDelta = new Vector2(bgSize.x * 0.82f, bgSize.y * 0.85f);
        tgo.transform.localPosition = new Vector3(0f, 0f, -2f);
        Material outline = Scene5RestyleAndPerformance.OutlineMaterial(tmp);
        if (outline != null) tmp.fontSharedMaterial = outline;
        return go;
    }

    // ======================================================================
    static Transform Part(Transform parent, string name, PrimitiveType type, Material m, Vector3 localPos, Vector3 size)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = size;
        var r = g.GetComponent<MeshRenderer>();
        if (m != null) r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    static void MeshPart(Transform parent, string name, Mesh mesh, Material m, Vector3 localPos, float scale)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = Vector3.one * scale;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    static void Glow(Transform parent, Material halo, float size)
    {
        GameObject h = GameObject.CreatePrimitive(PrimitiveType.Quad);
        h.name = "Glow";
        Object.DestroyImmediate(h.GetComponent<Collider>());
        h.transform.SetParent(parent, false);
        h.transform.localPosition = new Vector3(0f, 0f, 0.02f);
        h.transform.localScale = new Vector3(size, size, 1f);
        var r = h.GetComponent<MeshRenderer>();
        r.sharedMaterial = halo;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
    }

    // a 5-point star, 0.27 m wide, 5 cm deep, front face towards -z (the learner)
    static Mesh StarMesh()
    {
        string path = S9Dir + "S9_StarMesh.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        const float R = 0.135f, r = 0.056f, h = 0.025f;
        var outline = new Vector3[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Deg2Rad * (90f + i * 36f);
            float rad = i % 2 == 0 ? R : r;
            outline[i] = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f);
        }
        var v = new List<Vector3>(); var tri = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f) tri.AddRange(new[] { s, s + 1, s + 2 });
            else tri.AddRange(new[] { s, s + 2, s + 1 });
        }
        Vector3 front = new Vector3(0f, 0f, -h), back = new Vector3(0f, 0f, h);
        for (int i = 0; i < 10; i++)
        {
            Vector3 p0 = outline[i], p1 = outline[(i + 1) % 10];
            Face(front + new Vector3(0, 0, -0.012f), p0 + front, p1 + front, Vector3.back);     // slightly domed front
            Face(back, p1 + back, p0 + back, Vector3.forward);
            Vector3 outN = Vector3.Cross(p1 - p0, Vector3.forward).normalized;
            if (Vector3.Dot(outN, (p0 + p1) * 0.5f) < 0f) outN = -outN;
            Face(p0 + front, p1 + front, p1 + back, outN);
            Face(p0 + front, p1 + back, p0 + back, outN);
        }
        var m = new Mesh { name = "S9_Star" };
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ground height under a point (temporary mesh colliders on nearby scenery, removed again)
    static float GroundY(Scene scene, Vector3 p, Transform skip1, Transform skip2)
    {
        var temp = new List<Collider>();
        var probe = new Bounds(new Vector3(p.x, 2f, p.z), new Vector3(2f, 12f, 2f));
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.transform == skip1 || rootGo.transform == skip2) continue;
            foreach (MeshFilter mf in rootGo.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                Renderer rend = mf.GetComponent<Renderer>();
                if (rend == null || !rend.bounds.Intersects(probe)) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
        }
        Physics.SyncTransforms();
        float y = 1.0f;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, 9f, p.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !h.transform.IsChildOf(skip1) && !h.transform.IsChildOf(skip2) && h.normal.y > 0.5f).OrderBy(h => h.distance).ToArray();
        if (hits.Length > 0) y = hits[0].point.y;
        foreach (Collider c in temp) Object.DestroyImmediate(c);
        Physics.SyncTransforms();
        return y;
    }

    // ======================================================================
    static void Act(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target, double start, double end)
    {
        var track = timeline.CreateTrack<ActivationTrack>(group, name);
        track.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
        TimelineClip clip = track.CreateDefaultClip();
        clip.start = start;
        clip.duration = System.Math.Max(0.05, end - start);
        clip.displayName = "Active";
        director.SetGenericBinding(track, target);
    }

    static void AddAudio(AudioTrack track, AudioClip audio, double start, float volume, string label, double duration = -1)
    {
        TimelineClip c = track.CreateClip(audio);
        c.start = start;
        c.duration = duration > 0 ? duration : audio.length;
        c.displayName = label;
        var so = new SerializedObject(c.asset);
        SerializedProperty v = so.FindProperty("m_ClipProperties.volume");
        if (v != null) { v.floatValue = volume; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    // learner steps back from the chest to see the tablet, and at the end pulls back for the wide shot
    // (keys after Scene 8 on the player's existing camera track; earlier keys untouched)
    static string PlayerPath(TimelineAsset timeline, PlayableDirector director, double t0, double tWide)
    {
        AnimationTrack tr = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(x => x.infiniteClip != null && director.GetGenericBinding(x) is Animator pa && pa.gameObject.name == "player (1)");
        if (tr == null) return "player: camera track not found";
        AnimationClip clip = tr.infiniteClip;
        Quaternion off = Quaternion.Euler(tr.infiniteClipOffsetEulerAngles);
        Vector3 offP = tr.infiniteClipOffsetPosition;
        Vector3 Local(Vector3 w) => Quaternion.Inverse(off) * (w - offP);
        string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        Vector3 quiz = Local(QuizView), wide = Local(WideView);
        for (int k = 0; k < 3; k++)
        {
            var binding = EditorCurveBinding.FloatCurve("", typeof(Transform), props[k]);
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, binding);
            if (c == null) return "player: curves not found";
            for (int i = c.length - 1; i >= 0; i--) if (c[i].time > t0 - 0.2f) c.RemoveKey(i);   // only Scene 9 keys
            float from = c.Evaluate((float)t0);
            int a = c.AddKey(new Keyframe((float)t0, from));
            int b = c.AddKey(new Keyframe((float)t0 + 2.6f, quiz[k]));
            int w1 = c.AddKey(new Keyframe((float)tWide, quiz[k]));
            int w2 = c.AddKey(new Keyframe((float)tWide + 3.2f, wide[k]));
            foreach (int i in new[] { a, b, w1, w2 })
            {
                AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetKeyRightTangentMode(c, b, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyLeftTangentMode(c, w1, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(c, w2, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetEditorCurve(clip, binding, c);
        }
        EditorUtility.SetDirty(clip);
        return $"player: steps back to the quiz view {QuizView} ({t0:F2}-{t0 + 2.6:F2}s), wide shot {WideView} ({tWide:F2}-{tWide + 3.2:F2}s)";
    }
}

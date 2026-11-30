using System.Collections.Generic;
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

// Editor-only: builds Scene 5 "Discover the Magic Sum" ENTIRELY ON THE TIMELINE (Level3).
//
//   S5_03 prompt (existing clip) -> prompt panel + top-row hint (Activation Tracks)
//   end of S5_03                 -> Signal Emitter pauses the timeline, click zone is ON
//   learner clicks the top row   -> ClickToResumeTimeline resumes the timeline
//   after the pause              -> click sfx, S5_04, shine sfx, S5_05 (Audio clips) and every
//                                   glow / panel text as Activation clips, synced to the VO.
//
// All new tracks are inside the group "S5 Magic Sum". To change timing, just drag the clips
// in the Timeline window. Existing clips (S5_01..S5_03, Emblem glow 7.6-14s) are not touched.
// The old code-driven TopRow_MagicSum is never deleted – only switched off after asking.
// Running the menu again rebuilds this timeline build only (removes its own previous build first).
public static class MagicSumTimelineBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root      = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string UiDir     = Root + "scene3/Scene5/UI/";
    const string SignalPath = Root + "scene3/Timeline/S5_PauseForClick.signal";

    const string GroupName   = "S5 Magic Sum";
    const string UiName      = "S5_MagicSum_UI";
    const string ZoneName    = "S5_TopRow_Click";
    const string SignalsName = "S5_MagicSum_Signals";
    const string WorldFxName = "S5_MagicSum_WorldFX";   // carved line on the platform + 15 burst
    const string OldZoneName = "TopRow_MagicSum";   // old code-driven version: kept, only switched off
    const string EmblemClipName = "MS Emblem 15";

    // ---- cue times, seconds into S5_04 (from the pauses in the voice-over) ----
    const double Cue8 = 0.05, Cue1 = 0.68, Cue6 = 1.55, CueEquals = 2.0;
    const double CueBottomRow = 4.85, CueColumn = 5.55, CueColumnText = 6.3;
    const double CueEveryLine = 7.95, CueMagicSum = 14.8;
    // ---- cue times, seconds into S5_05 ----
    const double Cue1to9 = 1.8, Cue45 = 4.1, CueDivide = 5.3, Cue15Again = 9.6;

    static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    const string GoldHex = "#FFB52E";

    // ======================================================================
    [MenuItem("Tools/Scene 5/Build Magic Sum on Timeline (Level3)")]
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
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);

        if (square == null || board == null || tiles == null || director == null)
        {
            Debug.LogError($"[MagicSumTL] Missing: Scene5_MagicSquare={square != null} GridBoard={board != null} " +
                           $"Tiles={tiles != null} director={director != null}");
            return;
        }

        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));

        AudioClip vo3   = Load<AudioClip>("VoiceOvers/Scene_5/S5_03_PromptTopRow.mp3");
        AudioClip vo4   = Load<AudioClip>("VoiceOvers/Scene_5/S5_04_MagicSumExplanation.mp3");
        AudioClip vo5   = Load<AudioClip>("VoiceOvers/Scene_5/S5_05_FortyFiveSecret.mp3");
        AudioClip click = Load<AudioClip>("bg sound/click sound (2).mp3");
        AudioClip shine = Load<AudioClip>("bg sound/right.mp3");

        TimelineClip promptClip = audioTrack == null ? null : audioTrack.GetClips()
            .FirstOrDefault(c => c.asset is AudioPlayableAsset a && a.clip == vo3);

        if (audioTrack == null || vo3 == null || vo4 == null || vo5 == null || promptClip == null)
        {
            Debug.LogError($"[MagicSumTL] Missing: Audio Track={audioTrack != null} S5_03={vo3 != null} S5_04={vo4 != null} " +
                           $"S5_05={vo5 != null} S5_03 clip on timeline={promptClip != null}");
            return;
        }

        Transform[] topRow    = Find(tiles, "Tile_R1C1", "Tile_R1C2", "Tile_R1C3");
        Transform[] bottomRow = Find(tiles, "Tile_R3C1", "Tile_R3C2", "Tile_R3C3");
        Transform[] firstCol  = Find(tiles, "Tile_R1C1", "Tile_R2C1", "Tile_R3C1");
        if (topRow.Length != 3 || bottomRow.Length != 3 || firstCol.Length != 3)
        {
            Debug.LogError("[MagicSumTL] Could not find all Tile_RxCy objects under GridBoard/Tiles.");
            return;
        }

        // ------------------------------------------------------------------
        // 0. Rebuild? Remove the previous build and the old code-driven zone.
        // ------------------------------------------------------------------
        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName) || board.Find(UiName) != null;
        if (built && !EditorUtility.DisplayDialog("Magic Sum (Timeline)",
                "The Magic Sum timeline build already exists in Level3.\n\nRebuild it? " +
                "(Its group, its S5_04/S5_05 clips and its UI are replaced. Nothing else is touched.)",
                "Rebuild", "Cancel"))
            return;

        // The old code-driven version is NEVER deleted. It is only switched OFF (after asking),
        // so the old and the new version do not both play S5_04. Tick it back on to use it again.
        Transform oldZone = tiles.Find(OldZoneName);
        if (oldZone != null && oldZone.gameObject.activeSelf)
        {
            if (!EditorUtility.DisplayDialog("Magic Sum (Timeline)",
                    "'" + OldZoneName + "' (the old code version) is in the scene.\n\n" +
                    "It will be kept, only switched OFF, so both versions don't play together.\n" +
                    "You can tick it back on in the Hierarchy any time.",
                    "Switch it off and build", "Cancel"))
                return;
        }

        RemovePrevious(scene, director, timeline, audioTrack, vo4, vo5, square.transform, board, tiles);

        if (oldZone != null && oldZone.gameObject.activeSelf)
        {
            Undo.RecordObject(oldZone.gameObject, "Build Magic Sum Timeline");
            oldZone.gameObject.SetActive(false);
            Debug.Log("[MagicSumTL] Switched OFF (not deleted) the old code-driven '" + OldZoneName + "' object.");
        }

        // ------------------------------------------------------------------
        // 1. ART (textures + materials)
        // ------------------------------------------------------------------
        Texture2D panelTex = Tex("S5_Panel.png");
        Texture2D frameTex = Tex("S5_RowFrame.png");
        Texture2D tileTex  = Tex("S5_TileGlow.png");
        Texture2D lineTex  = Tex("S5_LineGlow.png");
        Texture2D dotTex   = Tex("S5_DotGlow.png");
        if (panelTex == null || frameTex == null || tileTex == null || lineTex == null || dotTex == null)
        {
            Debug.LogError("[MagicSumTL] UI textures not found in " + UiDir + " (click into Unity so it imports them, then run again).");
            return;
        }
        Material panelMat = Mat("S5_PanelMat", panelTex, Color.white, 2990);
        Material frameMat = Mat("S5_FrameMat", frameTex, Color.white, 2995);
        Material hintMat  = Mat("S5_FrameHintMat", frameTex, new Color(1f, 1f, 1f, 0.55f), 2995);
        Material tileMat  = Mat("S5_TileGlowMat", tileTex, Color.white, 2994);
        Material lineMat  = Mat("S5_LineGlowMat", lineTex, Color.white, 2995);
        Material dotMat   = Mat("S5_DotGlowMat", dotTex, Color.white, 2996);
        Material burstMat = Mat("S5_EmblemBurstMat", dotTex, new Color(1f, 0.86f, 0.55f, 0.9f), 2990);

        TMP_Text tileText = topRow[0].GetComponentInChildren<TMP_Text>(true);

        // ------------------------------------------------------------------
        // 2. UI OBJECTS (all start OFF – the timeline switches them on)
        // ------------------------------------------------------------------
        // Child of the board, turned 180° so +x = learner's right and -z = towards the learner.
        var ui = new GameObject(UiName).transform;
        Undo.RegisterCreatedObjectUndo(ui.gameObject, "Build Magic Sum Timeline");
        ui.SetParent(board, false);
        ui.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Transform stone = topRow[0].Find("Stone");
        float tileFront = board.InverseTransformPoint(topRow[0].position).z + (stone != null ? stone.localScale.z * 0.5f : 0.08f);
        float zTile  = -(tileFront + 0.012f);
        float zFrame = -(tileFront + 0.018f);
        Vector2 frameSize = new Vector2(3.8667f, 1.6f);     // S5_RowFrame.png at 300 px/m
        Vector2 tileSize  = new Vector2(1.4267f, 1.4267f);  // S5_TileGlow.png at 300 px/m
        Vector2 panelSize = new Vector2(1.85f, 1.45f);      // S5_Panel.png at 400 px/m
        Vector3 panelPos  = new Vector3(2.72f, 0.55f, -0.32f);

        Vector3 Centre(Transform[] t)
        {
            Vector3 c = Vector3.zero;
            foreach (Transform x in t) c += ui.InverseTransformPoint(x.position);
            return c / t.Length;
        }

        // Board highlights
        Vector3 top = Centre(topRow), bottom = Centre(bottomRow), col = Centre(firstCol);
        GameObject hint      = Quad("Hint_TopRow", ui, new Vector3(top.x, top.y, zFrame), frameSize, 0f, hintMat);
        GameObject hover     = Quad("Hover_TopRow", ui, new Vector3(top.x, top.y, zFrame - 0.002f), frameSize * 1.02f, 0f, frameMat);
        GameObject frameTop  = Quad("Frame_TopRow", ui, new Vector3(top.x, top.y, zFrame), frameSize, 0f, frameMat);
        GameObject frameBot  = Quad("Frame_BottomRow", ui, new Vector3(bottom.x, bottom.y, zFrame), frameSize, 0f, frameMat);
        GameObject frameCol  = Quad("Frame_Column", ui, new Vector3(col.x, col.y, zFrame), frameSize, 90f, frameMat);
        var tileGlow = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = ui.InverseTransformPoint(topRow[i].position);
            tileGlow[i] = Quad("TileGlow_" + NumberOf(topRow[i]), ui, new Vector3(p.x, p.y, zTile), tileSize, 0f, tileMat);
        }

        // Prompt panel (shown while waiting for the click)
        // Storyboard on-screen text: "CLICK THE TOP ROW TO FIND ITS SUM."
        GameObject promptPanel = Panel("Panel_Prompt", ui, panelPos, panelSize, panelMat);
        Text("Text", promptPanel.transform, new Vector3(0f, 0f, -0.02f), new Vector2(1.32f, 0.9f),
            "CLICK THE\n<color=" + GoldHex + ">TOP ROW</color>\nTO FIND ITS SUM.", 2.6f, tileText).gameObject.SetActive(true);
        promptPanel.SetActive(false);

        // Sum panel + one text object per step (each switched by its own Activation Track)
        GameObject sumPanel = Panel("Panel_Sum", ui, panelPos, panelSize, panelMat);
        Vector3 line1 = new Vector3(0f, 0.19f, -0.02f), line2 = new Vector3(0f, -0.2f, -0.02f);
        Vector2 line1Size = new Vector2(1.25f, 0.42f), line2Size = new Vector2(1.25f, 0.5f);
        const float L1 = 3.2f, L2 = 4.6f;
        string n8 = NumberOf(topRow[0]), n1 = NumberOf(topRow[1]), n6 = NumberOf(topRow[2]);
        const string Hide = "<alpha=#00>";   // keeps the full layout so the sum grows in place

        GameObject t8     = Text("L1_" + n8, sumPanel.transform, line1, line1Size, $"{n8}{Hide} + {n1} + {n6}", L1, tileText).gameObject;
        GameObject t81    = Text($"L1_{n8}+{n1}", sumPanel.transform, line1, line1Size, $"{n8} + {n1}{Hide} + {n6}", L1, tileText).gameObject;
        GameObject t816   = Text($"L1_{n8}+{n1}+{n6}", sumPanel.transform, line1, line1Size, $"{n8} + {n1} + {n6}", L1, tileText).gameObject;
        GameObject tBot   = Text("L1_BottomRow", sumPanel.transform, line1, line1Size, Plus(bottomRow), L1, tileText).gameObject;
        GameObject tCol   = Text("L1_Column", sumPanel.transform, line1, line1Size, Plus(firstCol), L1, tileText).gameObject;
        GameObject tEvery = Text("L1_EveryLine", sumPanel.transform, line1, line1Size, "EVERY LINE", L1, tileText).gameObject;
        GameObject tMagic = Text("L1_MagicSum", sumPanel.transform, line1, line1Size, "MAGIC SUM", L1, tileText).gameObject;
        GameObject t1to9  = Text("L1_1to9", sumPanel.transform, line1, line1Size, "1 + 2 + … + 9", L1, tileText).gameObject;
        GameObject tDiv   = Text("L1_45div3", sumPanel.transform, line1, line1Size, "45 ÷ 3", L1, tileText).gameObject;
        GameObject eq15   = Text("L2_=15", sumPanel.transform, line2, line2Size, $"= <color={GoldHex}><size=125%>15</size></color>", L2, tileText).gameObject;
        GameObject eq45   = Text("L2_=45", sumPanel.transform, line2, line2Size, $"= <color={GoldHex}><size=125%>45</size></color>", L2, tileText).gameObject;
        sumPanel.SetActive(false);

        // World effects: carved line along the platform markings + burst behind the 15 emblem
        var worldFx = new GameObject(WorldFxName).transform;
        Undo.RegisterCreatedObjectUndo(worldFx.gameObject, "Build Magic Sum Timeline");
        worldFx.SetParent(square.transform, false);

        GameObject carvedLine = null;
        Transform platform = square.transform.Find("Platform");
        Transform[] marks = platform != null ? Find(platform, "Marking_0", "Marking_1", "Marking_2", "Marking_3", "Marking_4") : new Transform[0];
        if (marks.Length >= 2)
        {
            carvedLine = new GameObject("CarvedLine");
            carvedLine.transform.SetParent(worldFx, false);
            var pts = marks.Select(m =>
            {
                Vector3 lp = worldFx.InverseTransformPoint(m.position);
                return new Vector3(lp.x, lp.y + m.lossyScale.y + 0.004f, lp.z);   // just above the marking
            }).OrderBy(p => p.x).ToArray();
            Vector3 a = pts[0], b = pts[pts.Length - 1];
            Vector3 dir = (b - a).normalized;
            Quaternion flat = Quaternion.FromToRotation(Vector3.right, dir) * Quaternion.Euler(90f, 0f, 0f);
            float len = Vector3.Distance(a, b);
            GameObject lineGo = Quad("Line", carvedLine.transform, (a + b) * 0.5f, new Vector2(len * 3.5f / 3.2f, 0.325f), 0f, lineMat);
            lineGo.transform.localRotation = flat;
            lineGo.SetActive(true);
            for (int i = 0; i < pts.Length; i++)
            {
                GameObject d = Quad("Dot_" + i, carvedLine.transform, pts[i] + Vector3.up * 0.002f, new Vector2(0.55f, 0.55f), 0f, dotMat);
                d.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                d.SetActive(true);
            }
            carvedLine.SetActive(false);
        }
        else Debug.LogWarning("[MagicSumTL] Platform/Marking_0..4 not found – carved line skipped.");

        GameObject emblemBurst = null;
        Transform emblem = square.transform.Find("Emblem_15");
        if (emblem != null)
        {
            // Just in front of the emblem stone, behind the lit "15".
            emblemBurst = Quad("Emblem15_Burst", worldFx, worldFx.InverseTransformPoint(emblem.TransformPoint(0f, 0f, 0.09f)),
                new Vector2(4.4f, 4.4f), 0f, burstMat);
            emblemBurst.transform.localRotation = Quaternion.Inverse(worldFx.rotation) * emblem.rotation * Quaternion.Euler(0f, 180f, 0f);
        }

        // ------------------------------------------------------------------
        // 3. CLICK ZONE over the top row (ON only while the timeline waits)
        // ------------------------------------------------------------------
        var zone = new GameObject(ZoneName);
        Undo.RegisterCreatedObjectUndo(zone, "Build Magic Sum Timeline");
        zone.transform.SetParent(tiles, false);
        zone.transform.localPosition = topRow[1].localPosition;
        var box = zone.AddComponent<BoxCollider>();
        box.size = new Vector3(3.36f, 1.06f, 0.4f);
        var resume = zone.AddComponent<ClickToResumeTimeline>();
        resume.timeline = director;
        resume.hoverHighlight = hover;
        zone.SetActive(false);

        // ------------------------------------------------------------------
        // 4. SIGNAL RECEIVER (Pause) + audio source for the sfx track
        // ------------------------------------------------------------------
        var signalsGo = new GameObject(SignalsName);
        Undo.RegisterCreatedObjectUndo(signalsGo, "Build Magic Sum Timeline");
        signalsGo.transform.SetParent(square.transform, false);
        var sfxSource = signalsGo.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        var receiver = signalsGo.AddComponent<SignalReceiver>();
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(SignalPath);
        if (pauseSignal == null)
        {
            pauseSignal = ScriptableObject.CreateInstance<SignalAsset>();
            AssetDatabase.CreateAsset(pauseSignal, SignalPath);
        }
        var pauseEvent = new UnityEvent();
        UnityEventTools.AddPersistentListener(pauseEvent, director.Pause);
        receiver.AddReaction(pauseSignal, pauseEvent);

        // ------------------------------------------------------------------
        // 5. TIMELINE
        // ------------------------------------------------------------------
        double p0     = promptClip.start;
        double tPause = promptClip.end + 0.07;           // just after the S5_03 prompt
        double a4     = tPause + 0.6;                    // S5_04 starts 0.6 s after the click
        double a5     = a4 + vo4.length + 1.3;           // shine sfx in the gap, then S5_05
        double end    = a5 + vo5.length + 0.6;

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);

        // Waiting for the click
        Act(timeline, director, group, "MS Prompt Panel", promptPanel, p0 + 0.15, tPause + 0.3);
        Act(timeline, director, group, "MS Top Row Hint", hint, p0 + 0.5, tPause + 0.3);
        Act(timeline, director, group, "MS Click Zone", zone, tPause - 0.05, tPause + 1.0);

        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "MS Pause For Click");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal;
        emitter.emitOnce = true;
        emitter.retroactive = false;

        // Audio after the click
        var sfxTrack = timeline.CreateTrack<AudioTrack>(group, "MS SFX");
        director.SetGenericBinding(sfxTrack, sfxSource);
        if (click != null) AddAudio(sfxTrack, click, tPause + 0.1, 1.0, "Click");
        if (shine != null) AddAudio(sfxTrack, shine, a4 + vo4.length + 0.15, 1.7, "Shine");
        AddAudio(audioTrack, vo4, a4, vo4.length, "S5_04_MagicSumExplanation");
        AddAudio(audioTrack, vo5, a5, vo5.length, "S5_05_FortyFiveSecret");

        // Panel + texts (synced to S5_04 / S5_05)
        Act(timeline, director, group, "MS Sum Panel", sumPanel, tPause + 0.3, end);
        Act(timeline, director, group, "MS Text " + n8, t8, a4 + Cue8, a4 + Cue1);
        Act(timeline, director, group, $"MS Text {n8}+{n1}", t81, a4 + Cue1, a4 + Cue6);
        Act(timeline, director, group, $"MS Text {n8}+{n1}+{n6}", t816, a4 + Cue6, a4 + CueBottomRow);
        Act(timeline, director, group, "MS Text Bottom Row", tBot, a4 + CueBottomRow, a4 + CueColumnText);
        Act(timeline, director, group, "MS Text Column", tCol, a4 + CueColumnText, a4 + CueEveryLine);
        Act(timeline, director, group, "MS Text Every Line", tEvery, a4 + CueEveryLine, a4 + CueMagicSum);
        Act(timeline, director, group, "MS Text Magic Sum", tMagic, a4 + CueMagicSum, a5 + Cue1to9);
        Act(timeline, director, group, "MS Text 1..9", t1to9, a5 + Cue1to9, a5 + CueDivide);
        Act(timeline, director, group, "MS Text 45 / 3", tDiv, a5 + CueDivide, end);
        Act(timeline, director, group, "MS Text = 15", eq15, a4 + CueEquals, a5 + Cue1to9, a5 + Cue15Again, end);
        Act(timeline, director, group, "MS Text = 45", eq45, a5 + Cue45, a5 + CueDivide);

        // Board glows
        Act(timeline, director, group, "MS Tile " + n8, tileGlow[0], a4 + Cue8, end);
        Act(timeline, director, group, "MS Tile " + n1, tileGlow[1], a4 + Cue1, end);
        Act(timeline, director, group, "MS Tile " + n6, tileGlow[2], a4 + Cue6, end);
        Act(timeline, director, group, "MS Top Row Frame", frameTop, a4 + CueEquals, end);
        Act(timeline, director, group, "MS Bottom Row Frame", frameBot, a4 + CueBottomRow, a4 + CueEveryLine);
        Act(timeline, director, group, "MS Column Frame", frameCol, a4 + CueColumn, a4 + CueEveryLine);
        if (carvedLine != null)
            Act(timeline, director, group, "MS Carved Line", carvedLine, a4 + CueEquals, end);
        if (emblemBurst != null)   // storyboard: "The number 15 above the platform shines more brightly."
            Act(timeline, director, group, "MS 15 Shines Brighter", emblemBurst, a4 + vo4.length + 0.15, end);

        // The 15 emblem glows again from "equals fifteen" (new clip on the existing Emblem track)
        ActivationTrack emblemTrack = EmblemTrack(timeline, director);
        if (emblemTrack != null)
        {
            TimelineClip ec = emblemTrack.CreateDefaultClip();
            ec.start = a4 + CueEquals;
            ec.duration = end - ec.start;
            ec.displayName = EmblemClipName;
        }
        else Debug.LogWarning("[MagicSumTL] Emblem_Glow activation track not found – emblem clip skipped.");

        // ------------------------------------------------------------------
        // SAVE
        // ------------------------------------------------------------------
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;   // shows the timeline in the Timeline window

        Debug.Log($"[MagicSumTL] Built on the timeline. Prompt {p0:F2}s, PAUSE {tPause:F2}s (click top row), " +
                  $"S5_04 {a4:F2}s, S5_05 {a5:F2}s, end {end:F2}s. All tracks are in the group '{GroupName}'.");
    }

    // ======================================================================
    // REMOVE PREVIOUS BUILD
    // ======================================================================
    static void RemovePrevious(Scene scene, PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack,
        AudioClip vo4, AudioClip vo5, Transform square, Transform board, Transform tiles)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }

        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.asset is AudioPlayableAsset a && (a.clip == vo4 || a.clip == vo5))
                timeline.DeleteClip(c);

        ActivationTrack emblemTrack = EmblemTrack(timeline, director);
        if (emblemTrack != null)
            foreach (TimelineClip c in emblemTrack.GetClips().ToList())
                if (c.displayName == EmblemClipName) timeline.DeleteClip(c);

        foreach (Transform t in new[] { board.Find(UiName), tiles.Find(ZoneName), square.Find(SignalsName), square.Find(WorldFxName) })
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    static ActivationTrack EmblemTrack(TimelineAsset timeline, PlayableDirector director)
    {
        return timeline.GetOutputTracks().OfType<ActivationTrack>()
            .FirstOrDefault(t => !(t.parent is GroupTrack) && director.GetGenericBinding(t) is GameObject g && g.name == "Emblem_Glow");
    }

    // ======================================================================
    // TIMELINE HELPERS
    // ======================================================================
    // ranges = start, end, start, end ... (one Activation clip per pair)
    static ActivationTrack Act(TimelineAsset timeline, PlayableDirector director, TrackAsset group,
        string name, GameObject target, params double[] ranges)
    {
        var track = timeline.CreateTrack<ActivationTrack>(group, name);
        track.postPlaybackState = ActivationTrack.PostPlaybackState.Inactive;
        for (int i = 0; i + 1 < ranges.Length; i += 2)
        {
            TimelineClip clip = track.CreateDefaultClip();
            clip.start = ranges[i];
            clip.duration = System.Math.Max(0.05, ranges[i + 1] - ranges[i]);
            clip.displayName = "Active";
        }
        director.SetGenericBinding(track, target);
        return track;
    }

    static void AddAudio(AudioTrack track, AudioClip audio, double start, double duration, string label)
    {
        TimelineClip clip = track.CreateClip(audio);
        clip.start = start;
        clip.duration = System.Math.Min(duration, audio.length);
        clip.displayName = label;
    }

    // ======================================================================
    // SCENE OBJECT HELPERS
    // ======================================================================
    static GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size, float rotZ, Material mat)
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
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        go.SetActive(false);
        return go;
    }

    static GameObject Panel(string name, Transform parent, Vector3 pos, Vector2 size, Material mat)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        GameObject bg = Quad("Background", root.transform, Vector3.zero, size, 0f, mat);
        bg.SetActive(true);
        // Stays ON until its texts are added (TextMeshPro must initialise on an active object);
        // the caller switches it off afterwards.
        return root;
    }

    static TextMeshPro Text(string name, Transform parent, Vector3 pos, Vector2 size, string text, float maxSize, TMP_Text style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var tmp = go.AddComponent<TextMeshPro>();
        if (style != null)
        {
            tmp.font = style.font;
            tmp.fontSharedMaterial = style.fontSharedMaterial;
        }
        tmp.rectTransform.sizeDelta = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 1f;
        tmp.fontSizeMax = maxSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Cream;
        tmp.richText = true;
        tmp.text = text;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        return tmp;
    }

    static string NumberOf(Transform tile)
    {
        TMP_Text t = tile.GetComponentInChildren<TMP_Text>(true);
        return t != null ? t.text.Trim() : "?";
    }

    static string Plus(Transform[] tiles)
    {
        return string.Join(" + ", tiles.Select(NumberOf).ToArray());
    }

    static Transform[] Find(Transform parent, params string[] names)
    {
        return names.Select(n => parent.Find(n)).Where(t => t != null).ToArray();
    }

    // ======================================================================
    // ASSET HELPERS
    // ======================================================================
    static T Load<T>(string relPath) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(Root + relPath);
    }

    static Texture2D Tex(string file)
    {
        string path = UiDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        if (imp.textureType != TextureImporterType.Default || !imp.alphaIsTransparency ||
            imp.wrapMode != TextureWrapMode.Clamp || imp.npotScale != TextureImporterNPOTScale.None || !imp.mipmapEnabled)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.None;   // sizes are multiples of 4 (ETC2 friendly)
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, Texture tex, Color tint, int queue)
    {
        string path = UiDir + name + ".mat";
        Shader shader = Shader.Find("Sprites/Default");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.mainTexture = tex;
        mat.color = tint;
        mat.renderQueue = queue;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}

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

// Editor-only tool. Level 3 / Scene 8 ("The Secret of the Sun") ONLY. Nothing in Level1 / Level2 or other scenes.
//
// Tools > Scene 8 > 1. Fix + Improve Scene 8 (Level3)
//   ONE FADE      : the extra "S8 Return fade" (animation + activation + S8_ReturnFade object) is removed. The return
//                   uses the main fade ("fifo" on the top Animation Track) and the player's existing teleport.
//   AUDIO         : no separate S8 audio sources any more. Voice-overs go on the main "Audio Track", sound effects on
//                   the main "Audio Track (1)" (same Audio Source as every other scene), the appear sound is the
//                   project's own "12appear sound". The two music clips share ONE lane ("S8 Music", same Audio Source)
//                   so the mysterious music cross-fades into the uplifting theme. Each clip keeps the old volume.
//   ACTIVATION ONLY: every S8 Animation Track is replaced by Activation Tracks:
//                   sun turns / stones retract / chest lid opens = small trigger objects (S8ActivationMotion) that the
//                   timeline switches on; the original sun carving is hidden by an Activation Track (no Animator).
//   NOTHING TWICE : S8_Audio (6 sources), S8_ReturnFade and the Animators that only served the animation tracks go.
//   MISSING MODEL : the three empty stone number slots under the sun (storyboard panel 1).
//   READABLE      : the player arrives closer to the entrance and, as in the script, moves towards the golden
//                   tablets when the treasure is found (keys on the player's existing camera track); the click prompt
//                   is the purple "Click the ..." pill with the hand icon, title / inscription sized for that distance.
// Running it again is safe: it only rebuilds what it made itself.
public static class Scene8FixAndImprove
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string S8Dir = Root + "Scene8_SecretOfTheSun/";
    const string GroupName = "S8 The Secret of the Sun";

    const float ArrivalWorldZ = 7.6f;                                 // was 12.6 m out: everything too small
    static readonly Vector3 TabletsView = new Vector3(-0.2f, 5.0f, 4.4f);

    [MenuItem("Tools/Scene 8/1. Fix + Improve Scene 8 (Level3)")]
    internal static void Run()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        GameObject s8 = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S8_SecretOfTheSun");
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        if (s8 == null || director == null) { Debug.LogError($"[S8 Fix] Missing: S8_SecretOfTheSun={s8 != null} director={director != null}"); return; }
        var timeline = (TimelineAsset)director.playableAsset;
        var group = timeline.GetRootTracks().FirstOrDefault(t => t is GroupTrack && t.name == GroupName);
        AudioTrack mainVo = timeline.GetRootTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track");
        AudioTrack mainSfx = timeline.GetRootTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track (1)");
        if (group == null || mainVo == null || mainSfx == null)
        {
            Debug.LogError($"[S8 Fix] Missing: group '{GroupName}'={group != null} 'Audio Track'={mainVo != null} 'Audio Track (1)'={mainSfx != null}");
            return;
        }
        var mainSrc = director.GetGenericBinding(mainVo) as AudioSource;
        var log = new List<string>();
        Transform S(string path) => s8.transform.Find(path);
        TrackAsset T(string name) => group.GetChildTracks().FirstOrDefault(t => t.name == name);
        TimelineClip First(string name) => T(name)?.GetClips().OrderBy(c => c.start).FirstOrDefault();
        double End(string name) => T(name)?.GetClips().Max(c => c.end) ?? 267.82;

        // times we keep from the old tracks before removing them
        double sceneEnd = group.GetChildTracks().SelectMany(t => t.GetClips()).Select(c => c.end).DefaultIfEmpty(267.82).Max();
        TimelineClip sunRot = First("S8 Sun rotates"), leftRet = First("S8 Left segment retracts"),
                     rightRet = First("S8 Right segment retracts"), lid = First("S8 Chest lid opens");
        TimelineClip medallion = First("S8 Sun medallion"), discovery15 = First("S8 Discovery 15"), title = First("S8 Treasure title");
        double segmentsEnd = End("S8 Left stone segment");
        double discoveriesEnd = End("S8 Discovery 15");

        // ---------------- AUDIO: everything onto the main tracks (+ one music lane) ----------------
        bool audioDone = T("S8 Voiceovers") == null;   // already fixed on an earlier run
        if (!audioDone)
        {
            AudioClip appear = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "bg sound/12appear sound.mp3");
            foreach (TimelineClip c in T("S8 Voiceovers").GetClips())
                Copy(mainVo, c, (AudioClip)((AudioPlayableAsset)c.asset).clip, c.duration, 1f, c.displayName.StartsWith("S8") ? c.displayName : "S8 " + c.displayName);

            var music = timeline.CreateTrack<AudioTrack>(group, "S8 Music");
            director.SetGenericBinding(music, mainSrc);
            foreach (var (name, vol) in new[] { ("S8 Mysterious Music", 0.13f), ("S8 Uplifting Theme", 0.18f) })
                foreach (TimelineClip c in T(name).GetClips())
                {
                    TimelineClip n = Copy(music, c, (AudioClip)((AudioPlayableAsset)c.asset).clip, c.duration, vol, c.displayName);
                    n.easeInDuration = c.easeInDuration;
                    n.easeOutDuration = c.easeOutDuration;
                }

            // sound effects: appear sounds -> the project's appear sound; no two effects on top of each other
            var fx = new List<(double start, AudioClip clip, double dur, float vol, string name, bool isAppear)>();
            foreach (var (name, vol) in new[] { ("S8 Appearance Sounds", 0.7f), ("S8 Stone and Chest Sounds", 0.45f), ("S8 Treasure Chime", 0.6f) })
                foreach (TimelineClip c in T(name).GetClips())
                {
                    var ac = (AudioClip)((AudioPlayableAsset)c.asset).clip;
                    bool isAppear = ac != null && ac.name.Contains("SoftAppear");
                    if (isAppear && appear != null) fx.Add((c.start, appear, appear.length, 0.7f, c.displayName, true));
                    else fx.Add((c.start, ac, c.duration, vol, c.displayName, false));
                }
            fx = fx.OrderBy(f => f.start).ToList();
            var placed = new List<TimelineClip>();
            int skipped = 0;
            foreach (var f in fx)
            {
                TimelineClip prev = placed.LastOrDefault();
                if (prev != null && f.start < prev.end - 0.01)
                {
                    bool prevLong = prev.duration > 1.5;
                    if (f.isAppear && prevLong) { skipped++; continue; }          // inside the treasure chime: the chime is the reveal sound
                    prev.duration = System.Math.Max(0.25, f.start - prev.start - 0.02);
                }
                placed.Add(Copy(mainSfx, null, f.clip, f.dur, f.vol, f.name.StartsWith("S8") ? f.name : "S8 " + f.name, f.start));
            }
            foreach (string n in new[] { "S8 Voiceovers", "S8 Mysterious Music", "S8 Uplifting Theme", "S8 Appearance Sounds", "S8 Stone and Chest Sounds", "S8 Treasure Chime" })
                Delete(timeline, director, T(n));
            Transform srcs = S("S8_Audio");
            if (srcs != null) Undo.DestroyObjectImmediate(srcs.gameObject);
            log.Add($"audio: voice-overs -> 'Audio Track', {placed.Count} sound effects -> 'Audio Track (1)' ({skipped} appear sounds inside the chime dropped), music -> one 'S8 Music' lane; S8_Audio (6 sources) removed");
        }

        // ---------------- ONE FADE ----------------
        Delete(timeline, director, T("S8 Return fade"));
        Delete(timeline, director, T("S8 Return transition"));
        Transform fade = S("S8_ReturnFade");
        if (fade != null) { Undo.DestroyObjectImmediate(fade.gameObject); log.Add("extra return fade removed (the main 'fifo' is the only fade)"); }

        // ---------------- ANIMATION TRACKS -> ACTIVATION TRACKS ----------------
        Transform sunT = S("S8_IlluminatedSun"), leftT = S("S8_StoneSegmentLeft"), rightT = S("S8_StoneSegmentRight"), lidT = S("S8_GoldenChest/S8_ChestLid");
        GameObject sunFace = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Sun_Face" && t.parent != null && t.parent.name == "Sun_Stair_Arch")?.gameObject;

        if (T("S8 Cover original sun during reveal") != null || T("S8 Original sun (until Scene 8)") != null)
        {
            Delete(timeline, director, T("S8 Cover original sun during reveal"));
            Delete(timeline, director, T("S8 Original sun (until Scene 8)"));
            if (sunFace != null)
            {
                Animator a = sunFace.GetComponent<Animator>();
                if (a != null) Undo.DestroyObjectImmediate(a);
                var r = sunFace.GetComponent<Renderer>();
                if (r != null && !r.enabled) { Undo.RecordObject(r, "S8"); r.enabled = true; }
                double hideAt = medallion != null ? medallion.start : 217.05;
                Act(timeline, director, group, "S8 Original sun (until Scene 8)", sunFace, 0.0, hideAt);
                log.Add($"original sun carving: shown until {hideAt:F2}s by an Activation Track (its Animator removed) - only one sun at a time");
            }
        }

        GameObject motions = S("S8_Motions")?.gameObject;
        if (motions != null) Undo.DestroyObjectImmediate(motions);
        motions = new GameObject("S8_Motions");
        Undo.RegisterCreatedObjectUndo(motions, "S8");
        motions.transform.SetParent(s8.transform, false);
        foreach (string n in new[] { "S8 Sun turns", "S8 Left stones retract", "S8 Right stones retract", "S8 Chest lid opens (activation)" })
            Delete(timeline, director, T(n));
        int moved = 0;
        moved += Motion(timeline, director, group, motions.transform, "S8 Sun turns", sunT, sunRot, 235.97, 1.8, Vector3.zero, new Vector3(0f, 0f, 120f), sceneEnd);
        moved += Motion(timeline, director, group, motions.transform, "S8 Left stones retract", leftT, leftRet, 236.87, 2.6, new Vector3(-1.6f, 0f, -1.1f), Vector3.zero, segmentsEnd);
        moved += Motion(timeline, director, group, motions.transform, "S8 Right stones retract", rightT, rightRet, 236.87, 2.6, new Vector3(1.6f, 0f, -1.1f), Vector3.zero, segmentsEnd);
        moved += Motion(timeline, director, group, motions.transform, "S8 Chest lid opens (activation)", lidT, lid, 240.57, 1.8, Vector3.zero, new Vector3(-108f, 0f, 0f), sceneEnd);
        foreach (string n in new[] { "S8 Sun rotates", "S8 Left segment retracts", "S8 Right segment retracts", "S8 Chest lid opens" })
            Delete(timeline, director, T(n));
        foreach (Transform t in new[] { sunT, leftT, rightT, lidT })
        {
            Animator a = t != null ? t.GetComponent<Animator>() : null;
            if (a != null) Undo.DestroyObjectImmediate(a);
        }
        motions.SetActive(true);
        foreach (Transform c in motions.transform) c.gameObject.SetActive(false);
        log.Add($"sun turn / stone retract / lid open: {moved} Activation Tracks (no Animation Tracks left in Scene 8)");

        // ---------------- MISSING MODEL: the three empty number slots under the sun ----------------
        log.Add(EmptySlots(timeline, director, group, s8.transform, discovery15, discoveriesEnd));

        // ---------------- READABLE: closer camera, prompt pill, sizes ----------------
        log.Add(PlayerPath(timeline, director, title));
        log.Add(Panels(s8.transform));

        int anim = group.GetChildTracks().Count(t => t is AnimationTrack);
        log.Add($"S8 group now: {group.GetChildTracks().Count()} tracks, animation tracks: {anim}");

        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[S8 Fix] Done.\n- " + string.Join("\n- ", log));
        UnityEditor.Timeline.TimelineEditor.Refresh(UnityEditor.Timeline.RefreshReason.ContentsAddedOrRemoved);   // window shows the new tracks
    }

    // ======================================================================
    static TimelineClip Copy(AudioTrack track, TimelineClip src, AudioClip audio, double duration, float volume, string label, double start = -1)
    {
        TimelineClip c = track.CreateClip(audio);
        c.start = src != null ? src.start : start;
        c.duration = duration;
        if (src != null) c.clipIn = src.clipIn;
        c.displayName = label;
        var so = new SerializedObject(c.asset);
        SerializedProperty v = so.FindProperty("m_ClipProperties.volume");
        if (v != null) { v.floatValue = volume; so.ApplyModifiedPropertiesWithoutUndo(); }
        return c;
    }

    static void Delete(TimelineAsset timeline, PlayableDirector director, TrackAsset t)
    {
        if (t == null) return;
        director.ClearGenericBinding(t);
        timeline.DeleteTrack(t);
    }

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

    static int Motion(TimelineAsset timeline, PlayableDirector director, TrackAsset group, Transform parent, string name,
        Transform target, TimelineClip old, double fallbackStart, double fallbackDur, Vector3 moveBy, Vector3 rotateBy, double until)
    {
        if (target == null) return 0;
        double start = old != null ? old.start : fallbackStart;
        double dur = old != null ? old.duration : fallbackDur;
        var go = new GameObject(name.Replace(" (activation)", ""));
        go.transform.SetParent(parent, false);
        var m = go.AddComponent<S8ActivationMotion>();
        m.target = target;
        m.startLocalPosition = target.localPosition;
        m.startLocalEuler = target.localEulerAngles;
        m.moveBy = moveBy;
        m.rotateBy = rotateBy;
        m.duration = (float)dur;
        Act(timeline, director, group, name, go, start, System.Math.Max(until, start + dur));
        return 1;
    }

    // ======================================================================
    static string EmptySlots(TimelineAsset timeline, PlayableDirector director, TrackAsset group, Transform s8, TimelineClip discovery15, double until)
    {
        Transform old = s8.Find("S8_EmptyNumberSlots");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        foreach (TrackAsset t in group.GetChildTracks().Where(t => t.name == "S8 Empty number slots").ToList()) Delete(timeline, director, t);
        var stone = AssetDatabase.LoadAssetAtPath<Material>(S8Dir + "S8_Sandstone.mat");
        var dark  = AssetDatabase.LoadAssetAtPath<Material>(S8Dir + "S8_CompartmentShadow.mat");
        var root = new GameObject("S8_EmptyNumberSlots");
        Undo.RegisterCreatedObjectUndo(root, "S8");
        root.transform.SetParent(s8, false);
        int n = 0;
        foreach (string d in new[] { "S8_Discovery_15", "S8_Discovery_21", "S8_Discovery_5" })
        {
            Transform plate = s8.Find(d);
            if (plate == null) continue;
            var rt = (RectTransform)plate;
            float w = rt.sizeDelta.x * rt.lossyScale.x + 0.12f, h = rt.sizeDelta.y * rt.lossyScale.y + 0.12f;
            Vector3 c = plate.position + plate.forward * 0.035f;
            var slot = new GameObject("Slot_" + d.Substring("S8_Discovery_".Length)).transform;
            slot.SetParent(root.transform, false);
            slot.position = c;
            slot.rotation = plate.rotation;
            Box(slot, "Recess", dark, new Vector3(0f, 0f, 0.03f), new Vector3(w, h, 0.03f));
            const float b = 0.08f;
            Box(slot, "Frame_Top", stone, new Vector3(0f, h / 2 + b / 2, -0.02f), new Vector3(w + 2 * b, b, 0.12f));
            Box(slot, "Frame_Bottom", stone, new Vector3(0f, -h / 2 - b / 2, -0.02f), new Vector3(w + 2 * b, b, 0.12f));
            Box(slot, "Frame_Left", stone, new Vector3(-w / 2 - b / 2, 0f, -0.02f), new Vector3(b, h, 0.12f));
            Box(slot, "Frame_Right", stone, new Vector3(w / 2 + b / 2, 0f, -0.02f), new Vector3(b, h, 0.12f));
            n++;
        }
        root.SetActive(false);
        double from = 216.6;
        Act(timeline, director, group, "S8 Empty number slots", root, from, until);
        return $"empty number slots: {n} stone slots under the sun ({from:F2}-{until:F2}s), the numbers appear inside them";
    }

    static void Box(Transform parent, string name, Material m, Vector3 localPos, Vector3 size)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = size;
        var r = g.GetComponent<MeshRenderer>();
        if (m != null) r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ======================================================================
    // Player: arrive closer to the entrance, then (script: "the camera approaches the golden tablets") move in.
    // Only keys AFTER the existing return teleport are changed/added, on the player's existing camera track.
    // ======================================================================
    static string PlayerPath(TimelineAsset timeline, PlayableDirector director, TimelineClip title)
    {
        AnimationTrack tr = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(x => x.infiniteClip != null && director.GetGenericBinding(x) is Animator pa && pa.gameObject.name == "player (1)");
        if (tr == null) return "player: camera track not found (unchanged)";
        AnimationClip clip = tr.infiniteClip;
        Quaternion off = Quaternion.Euler(tr.infiniteClipOffsetEulerAngles);
        Vector3 offP = tr.infiniteClipOffsetPosition;
        string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        var curves = props.Select(p => AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), p))).ToArray();
        if (curves.Any(c => c == null || c.length == 0)) return "player: position curves not found (unchanged)";

        // the return teleport = the LAST key between 212 s and 216 s (212.90 = before, 212.95 = arrived)
        float tArr = -1f;
        foreach (Keyframe k in curves[2].keys) if (k.time > 212.0f && k.time < 216.0f) tArr = Mathf.Max(tArr, k.time);
        if (tArr < 0f) return "player: return teleport key not found (unchanged)";
        Vector3 Local(Vector3 w) => Quaternion.Inverse(off) * (w - offP);
        Vector3 arrLocal = new Vector3(curves[0].Evaluate(tArr), curves[1].Evaluate(tArr), curves[2].Evaluate(tArr));
        Vector3 arrWorld = offP + off * arrLocal;
        arrWorld.z = ArrivalWorldZ;
        Vector3 a = Local(arrWorld), b = Local(TabletsView);
        float t1 = title != null ? (float)title.start + 0.45f : 243.0f, t2 = t1 + 2.4f;

        for (int k = 0; k < 3; k++)
        {
            AnimationCurve c = curves[k];
            int arrival = -1;
            for (int i = 0; i < c.length; i++) if (Mathf.Abs(c[i].time - tArr) < 0.002f) arrival = i;
            if (arrival < 0) arrival = c.AddKey(new Keyframe(tArr, c.Evaluate(tArr)));
            for (int i = c.length - 1; i > arrival; i--) if (c[i].time < tArr + 40f) c.RemoveKey(i);   // only its own keys (Scene 9 keys stay)
            Keyframe key = c[arrival]; key.value = a[k]; c.MoveKey(arrival, key);
            int i1 = c.AddKey(new Keyframe(t1, a[k]));
            int i2 = c.AddKey(new Keyframe(t2, b[k]));
            AnimationUtility.SetKeyRightTangentMode(c, arrival, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyLeftTangentMode(c, i1, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(c, i1, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyLeftTangentMode(c, i2, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(c, i2, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), props[k]), c);
        }
        EditorUtility.SetDirty(clip);
        return $"player: arrives at z {ArrivalWorldZ} (was {offP.z + (off * arrLocal).z:F1}), moves to the tablets {t1:F2}-{t2:F2}s";
    }

    // ======================================================================
    static string Panels(Transform s8)
    {
        // click prompt: purple pill + hand icon (same look as Scene 5 / 6), below the numbers, facing the player
        Transform p = s8.Find("S8_ClickSunPrompt");
        Sprite pill = CentreQuestionTimelineBuilder.SpriteAt("S5Q_PromptPill.png", new Vector4(124, 0, 124, 0));
        Sprite hand = CentreQuestionTimelineBuilder.SpriteAt("S5Q_HandIcon.png", Vector4.zero);
        if (p != null && pill != null && hand != null)
        {
            var rt = (RectTransform)p;
            Undo.RecordObject(rt, "S8 panels");
            rt.anchoredPosition = new Vector2(-0.2f, 4.5f);
            rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, 2.6f);
            rt.sizeDelta = new Vector2(2700f, 300f);
            Transform frame = p.Find("CarvedGoldFrame");
            if (frame != null)
            {
                var img = frame.GetComponent<Image>();
                Undo.RecordObject(img, "S8 panels");
                img.sprite = pill; img.type = Image.Type.Sliced; img.color = Color.white;
                ((RectTransform)frame).sizeDelta = new Vector2(2700f, 300f);
                ((RectTransform)frame).anchoredPosition = Vector2.zero;
            }
            Transform icon = p.Find("HandIcon");
            if (icon == null)
            {
                var go = new GameObject("HandIcon", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "S8 panels");
                go.transform.SetParent(p, false);
                go.AddComponent<Image>().raycastTarget = false;
                icon = go.transform;
            }
            var ii = icon.GetComponent<Image>();
            ii.sprite = hand; ii.preserveAspect = true;
            var irt = (RectTransform)icon;
            irt.anchoredPosition = new Vector2(-2700f / 2 + 160f, 0f);
            irt.sizeDelta = new Vector2(320f, 320f);
            irt.localPosition = new Vector3(irt.localPosition.x, irt.localPosition.y, -3f);
            icon.SetAsLastSibling();
            TMP_Text t = p.Find("Editable_Text")?.GetComponent<TMP_Text>();
            if (t != null)
            {
                Undo.RecordObject(t, "S8 panels");
                t.text = Scene5RestyleAndPerformance.SentenceCase(t.text);
                t.fontSize = 130f;
                t.enableAutoSizing = false;
                t.color = new Color(1f, 0.96f, 0.86f);
                t.fontStyle = FontStyles.Bold;
                ((RectTransform)t.transform).anchoredPosition = new Vector2(150f, 4f);
                ((RectTransform)t.transform).sizeDelta = new Vector2(2300f, 260f);
            }
        }

        // the three discoveries: bigger number and label
        foreach (string d in new[] { "S8_Discovery_15", "S8_Discovery_21", "S8_Discovery_5" })
        {
            Transform plate = s8.Find(d);
            if (plate == null) continue;
            TMP_Text num = plate.Find("Editable_Number")?.GetComponent<TMP_Text>();
            TMP_Text lab = plate.Find("Editable_Text")?.GetComponent<TMP_Text>();
            if (num != null) { Undo.RecordObject(num, "S8 panels"); num.fontSize = 340f; }
            if (lab != null) { Undo.RecordObject(lab, "S8 panels"); lab.fontSize = 92f; lab.enableAutoSizing = false; lab.enableWordWrapping = true; }
        }

        // title and final inscription: sized and placed for the closer view (in front of the doorway, eye level)
        Place(s8.Find("S8_LostTreasureTitle"), new Vector2(-0.2f, 5.6f), 1.3f, 0.00075f);
        Place(s8.Find("S8_FinalGoldenInscription"), new Vector2(-0.2f, 5.3f), 0.15f, 0.0008f);
        TextSize(s8.Find("S8_LostTreasureTitle/Editable_Text"), 175f);          // was 92: filled only half the frame
        TextSize(s8.Find("S8_FinalGoldenInscription/Editable_Text"), 150f);    // was 100
        return "panels: purple click prompt with hand (eye level), bigger numbers/labels, title + inscription sized for the closer view";
    }

    static void TextSize(Transform t, float size)
    {
        TMP_Text x = t != null ? t.GetComponent<TMP_Text>() : null;
        if (x == null) return;
        Undo.RecordObject(x, "S8 panels");
        x.enableAutoSizing = false;
        x.enableWordWrapping = true;
        x.fontSize = size;
    }

    static void Place(Transform t, Vector2 pos, float z, float scale)
    {
        if (t == null) return;
        var rt = (RectTransform)t;
        Undo.RecordObject(rt, "S8 panels");
        rt.anchoredPosition = pos;
        rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, z);
        rt.localScale = Vector3.one * scale;
    }
}

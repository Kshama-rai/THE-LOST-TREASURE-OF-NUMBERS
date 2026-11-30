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
// Scene 6 – "The Virahāṅka Secret", intro (S6_01 / S6_02), built ON THE TIMELINE in Level3,
// right after the Scene 5 clips and the learner's own fade/teleport to the stairs.
//
//   S6_01  -> the player walks slowly from where the recording left him to the foot of the staircase
//             (new keys AFTER the last key of the player's existing recorded clip – earlier keys untouched)
//   S6_02  -> the step inscriptions 1, 2, 3, 5, 8, 13 light up one after another with the voice, then "?"
//   end    -> Signal Emitter pauses the timeline (the next step will continue from here)
//
// Inscribed steps, warm stair lights and the stone drum are switched ON by Activation Tracks when the wall
// opens. The lights are point lights with a short range, so they only light the staircase area.
// Nothing in Level1 / Level2 and no lighting settings or lightmaps are touched.
public static class Scene6StaircaseTimelineBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string GroupName = "S6 Staircase Intro";
    const string PrevGroup = "S5 Complete Square";
    const string NumbersName = "S6_StairNumbers", LightsName = "S6_StairLights", DrumName = "S6_StoneDrum";
    const string Label1 = "S6 S6_01_AncientStaircase", Label2 = "S6 S6_02_SpotPattern";
    static readonly string[] Numbers = { "1", "2", "3", "5", "8", "13", "?" };
    const float StopBeforeStairs = 3.8f;  // metres in front of the first step where the walk ends

    [MenuItem("Tools/Scene 6/Build Staircase Intro on Timeline (Level3)")]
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
        Transform stair = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Stair" && t.parent != null && t.parent.name == "Sun_Stair_Arch");
        if (director == null || square == null || stair == null)
        {
            Debug.LogError($"[S6] Missing: director={director != null} Scene5_MagicSquare={square != null} Sun_Stair_Arch/Stair={stair != null}");
            return;
        }
        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => !(t.parent is GroupTrack));
        TrackAsset prevGroup = timeline.GetRootTracks().FirstOrDefault(t => t is GroupTrack && t.name == PrevGroup);
        AnimationTrack playerTrack = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(t => director.GetGenericBinding(t) is Animator a && a.gameObject.name == "player (1)");
        AnimationClip playerClip = playerTrack != null ? playerTrack.infiniteClip : null;
        AudioClip vo1 = Load<AudioClip>("VoiceOvers/Scene_6/S6_01_AncientStaircase.mp3");
        AudioClip vo2 = Load<AudioClip>("VoiceOvers/Scene_6/S6_02_SpotPattern.mp3");
        SignalAsset pauseSignal = AssetDatabase.LoadAssetAtPath<SignalAsset>(PauseSignalPath);
        SignalReceiver receiver = square.transform.Find("S5_MagicSum_Signals")?.GetComponent<SignalReceiver>();
        if (audioTrack == null || prevGroup == null || playerClip == null || vo1 == null || vo2 == null || pauseSignal == null || receiver == null)
        {
            Debug.LogError($"[S6] Missing: Audio Track={audioTrack != null} '{PrevGroup}'={prevGroup != null} player recorded clip={playerClip != null} " +
                           $"S6_01={vo1 != null} S6_02={vo2 != null} pause signal={pauseSignal != null} receiver={receiver != null}");
            return;
        }

        var px = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.x");
        var py = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y");
        var pz = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.z");
        AnimationCurve cx = AnimationUtility.GetEditorCurve(playerClip, px), cy = AnimationUtility.GetEditorCurve(playerClip, py),
                       cz = AnimationUtility.GetEditorCurve(playerClip, pz);
        if (cx == null || cy == null || cz == null || cz.length == 0)
        {
            Debug.LogError("[S6] The player's recorded clip has no position curves.");
            return;
        }

        // ---------------- times ----------------
        double prevEnd = AllClips(prevGroup).Select(c => c.end).DefaultIfEmpty(0).Max();
        double reveal  = AllClips(prevGroup).Where(c => c.parentTrack != null && c.parentTrack.parent is GroupTrack g && g.name == "CS Wall Slide")
                                            .Select(c => c.start).DefaultIfEmpty(prevEnd).Min();
        double s6Start = System.Math.Round(prevEnd + 0.4, 2);   // after Scene 5 and after the learner's fade (≈91.9 s)

        // ---------------- rebuild? ----------------
        bool built = timeline.GetRootTracks().Any(t => t is GroupTrack && t.name == GroupName);
        if (built && !EditorUtility.DisplayDialog("Scene 6 – Staircase Intro (Timeline)",
                "This step already exists in Level3.\n\nRebuild it? Only its own group, its S6_01/S6_02 clips, its scene objects " +
                "and the player keys it added are replaced.", "Rebuild", "Cancel"))
            return;
        Undo.RecordObject(playerClip, "Build Scene 6");
        RemovePrevious(scene, director, timeline, audioTrack, playerClip, px, py, pz, s6Start);
        cx = AnimationUtility.GetEditorCurve(playerClip, px); cy = AnimationUtility.GetEditorCurve(playerClip, py); cz = AnimationUtility.GetEditorCurve(playerClip, pz);

        // ---------------- staircase steps (from the Stair mesh) ----------------
        List<Riser> risers = FindRisers(stair, out Bounds sb);
        if (risers.Count == 0) { Debug.LogError("[S6] Could not read the steps of 'Stair'."); return; }
        var picked = new List<Riser>();
        for (int k = 0; k < Numbers.Length; k++)
            picked.Add(risers[risers.Count >= Numbers.Length ? Mathf.RoundToInt(k * (risers.Count - 1) / (float)(Numbers.Length - 1)) : Mathf.Min(k, risers.Count - 1)]);
        Vector3 toStairs = Vector3.forward * -1f;   // the learner walks towards -z (the stairs rise away from him)
        Quaternion facing = Quaternion.LookRotation(toStairs, Vector3.up);   // text readable from the learner's side

        // ---------------- inscribed plaques ----------------
        Sprite plaqueSp = SpriteAt("S6_StepPlaque.png", new Vector4(44, 44, 44, 44));
        Sprite glowSp   = SpriteAt("S6_PlaqueGlow.png", Vector4.zero);
        TMP_Text style = square.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.text.Trim() == "8");

        var numbersRoot = new GameObject(NumbersName);
        Undo.RegisterCreatedObjectUndo(numbersRoot, "Build Scene 6");
        var lit = new List<GameObject>();
        for (int k = 0; k < Numbers.Length; k++)
        {
            Riser r = picked[k];
            float h = Mathf.Clamp(r.height * 0.84f, 0.12f, 0.7f);
            float w = Mathf.Min(h * 2.6f, r.width * 0.5f);
            var p = new GameObject("Step_" + (Numbers[k] == "?" ? "Missing" : Numbers[k])).transform;
            p.SetParent(numbersRoot.transform, false);
            p.position = r.centre;
            p.rotation = facing;

            SpriteRenderer Plate(string n, Transform parent, Sprite sp, Vector2 size, float z, Color c, bool sliced)
            {
                var go = new GameObject(n);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0f, 0f, z);
                var s = go.AddComponent<SpriteRenderer>();
                s.sprite = sp;
                s.drawMode = sliced ? SpriteDrawMode.Sliced : SpriteDrawMode.Simple;
                if (sliced) s.size = size; else go.transform.localScale = new Vector3(size.x / sp.bounds.size.x, size.y / sp.bounds.size.y, 1f);
                s.color = c;
                return s;
            }
            Plate("Plaque", p, plaqueSp, new Vector2(w, h), -0.012f, new Color(0.78f, 0.74f, 0.66f, 1f), true);   // inscribed, dim
            var litGo = new GameObject("Lit");
            litGo.transform.SetParent(p, false);
            Plate("Glow", litGo.transform, glowSp, new Vector2(w * 1.9f, h * 2.3f), -0.006f, Color.white, false);
            Plate("PlaqueLit", litGo.transform, plaqueSp, new Vector2(w, h), -0.016f, Color.white, true);

            var tGo = new GameObject("Number", typeof(RectTransform));
            tGo.transform.SetParent(p, false);
            tGo.transform.localPosition = new Vector3(0f, 0f, -0.026f);
            var tmp = tGo.AddComponent<TextMeshPro>();
            if (style != null) tmp.font = style.font;
            ((RectTransform)tGo.transform).sizeDelta = new Vector2(w * 0.86f, h * 0.84f);
            tmp.text = Numbers[k];
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 0.1f; tmp.fontSizeMax = 20f;
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color32(0x3B, 0x1F, 0x0C, 0xFF);
            litGo.SetActive(false);
            lit.Add(litGo);
        }
        numbersRoot.SetActive(false);

        // ---------------- warm stair lights (short range: only the staircase area) ----------------
        var lightsRoot = new GameObject(LightsName);
        lightsRoot.SetActive(false);
        lightsRoot.AddComponent<StaircaseLightingMood>();
        Undo.RegisterCreatedObjectUndo(lightsRoot, "Build Scene 6");
        Riser first = risers[0], top = risers[risers.Count - 1];
        void PointLight(string n, Vector3 pos, Color color, float intensity, float range,
            LightShadows shadows = LightShadows.None, float shadowStrength = 1f)
        {
            var go = new GameObject(n);
            go.transform.SetParent(lightsRoot.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows;
            l.shadowStrength = shadowStrength;
            l.renderMode = LightRenderMode.ForcePixel;
            l.lightmapBakeType = LightmapBakeType.Realtime;   // never baked: no lightmap changes anywhere
        }
        float halfW = first.width * 0.5f;
        PointLight("Torch_Left",
            new Vector3(first.centre.x + halfW + 0.65f, first.bottom + 2.55f, first.centre.z + 0.35f),
            new Color(1f, 0.49f, 0.12f), 4.2f, 4.3f);
        PointLight("Torch_Right",
            new Vector3(first.centre.x - halfW - 0.3f, first.bottom + 1.95f, first.centre.z + 1.4f),
            new Color(1f, 0.56f, 0.18f), 2.8f, 4.1f);
        PointLight("Doorway_Glow",
            new Vector3(top.centre.x, top.top + 1.6f, top.centre.z),
            new Color(1f, 0.67f, 0.25f), 4f, 3.4f);
        PointLight("Step_Cream_Fill",
            new Vector3(first.centre.x, first.bottom + 2.4554952f, first.centre.z + 1.84387f),
            new Color(1f, 0.88f, 0.65f), 2.4f, 4.5f);
        PointLight("Chamber_Warm_Fill",
            new Vector3(first.centre.x + 0.195f, first.bottom + 3.0555f, first.centre.z + 4.14387f),
            new Color(1f, 0.9f, 0.72f), 6f, 15f);
        lightsRoot.SetActive(false);

        // ---------------- small stone drum beside the staircase (learner's right) ----------------
        GameObject drum = MakeDrum(new Vector3(first.centre.x - halfW + 0.45f, first.bottom, first.centre.z + 1.0f));
        drum.SetActive(false);
        var decoration = lightsRoot.AddComponent<StaircaseDecoration>();
        decoration.statueSource = stair.parent.Find("Statue_arch")?.GetComponent<MeshFilter>();
        decoration.originalDrum = drum.transform;

        // ---------------- player walk (keys appended after the recording) ----------------
        Vector3 offPos = playerTrack.infiniteClipOffsetPosition;
        Quaternion offRot = Quaternion.Euler(playerTrack.infiniteClipOffsetEulerAngles);
        Vector3 targetWorld = new Vector3(first.centre.x, 0f, first.centre.z + StopBeforeStairs);
        Vector3 local = Quaternion.Inverse(offRot) * (targetWorld - offPos);
        float lastX = cx.keys.Last().value, lastY = cy.keys.Last().value, lastZ = cz.keys.Last().value;
        double a1 = s6Start, walkEnd = a1 + vo1.length + 0.8;
        AppendMove(cx, a1, walkEnd, lastX, local.x);
        AppendMove(cy, a1, walkEnd, lastY, lastY);       // same height as the recording
        AppendMove(cz, a1, walkEnd, lastZ, local.z);
        AnimationUtility.SetEditorCurve(playerClip, px, cx);
        AnimationUtility.SetEditorCurve(playerClip, py, cy);
        AnimationUtility.SetEditorCurve(playerClip, pz, cz);
        EditorUtility.SetDirty(playerClip);

        // ---------------- timeline ----------------
        double a2 = a1 + vo1.length + 0.6;
        List<double[]> ph = Phrases(vo2, 0.12f);
        double[] cue = new double[Numbers.Length];
        bool fromAudio = ph.Count >= 8;
        for (int k = 0; k < 6; k++) cue[k] = a2 + (fromAudio ? ph[k][0] : 0.15 + k * 0.6);
        cue[6] = a2 + (fromAudio ? ph[ph.Count - 1][0] : vo2.length - 1.6);   // "Can you spot the pattern?"
        double tPause = a2 + vo2.length + 0.07;
        double end = tPause + 0.5;

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        AddAudio(audioTrack, vo1, a1, Label1);
        AddAudio(audioTrack, vo2, a2, Label2);
        Final(timeline, director, group, "S6 Inscribed Steps", numbersRoot, reveal, end);
        Final(timeline, director, group, "S6 Stair Lights", lightsRoot, reveal, end);
        Final(timeline, director, group, "S6 Stone Drum", drum, reveal, end);
        for (int k = 0; k < Numbers.Length; k++)
            Final(timeline, director, group, "S6 Light " + Numbers[k], lit[k], cue[k], end);

        var signalTrack = timeline.CreateTrack<SignalTrack>(group, "S6 Pause (pattern question)");
        director.SetGenericBinding(signalTrack, receiver);
        var emitter = signalTrack.CreateMarker<SignalEmitter>(tPause);
        emitter.asset = pauseSignal;
        emitter.emitOnce = true;
        emitter.retroactive = false;

        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = director.gameObject;

        Debug.Log($"[S6] Built. Steps found {risers.Count} (stair bounds {sb.size}). Reveal {reveal:F2}s, walk {a1:F2}-{walkEnd:F2}s " +
                  $"to z={targetWorld.z:F2}, S6_01 {a1:F2}s, S6_02 {a2:F2}s, numbers at {string.Join(", ", cue.Select(c => c.ToString("F2")))} " +
                  $"({(fromAudio ? "from the voice" : "estimated")}), PAUSE {tPause:F2}s. Group '{GroupName}'.");
    }

    // ======================================================================
    struct Riser { public Vector3 centre; public float width, height, bottom, top; }

    // Steps = up-facing faces of the Stair mesh grouped by height. Riser k sits at the front edge of tread k.
    static List<Riser> FindRisers(Transform stair, out Bounds b)
    {
        var pts = new List<Vector3>();
        var fronts = new List<Vector3>();   // faces looking at the learner (+z) = the risers
        b = new Bounds(stair.position, Vector3.zero);
        bool any = false;
        foreach (MeshFilter mf in stair.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh; if (m == null) continue;
            Vector3[] v = m.vertices, n = m.normals;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = mf.transform.TransformPoint(v[i]);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                if (n.Length != v.Length) continue;
                Vector3 wn = mf.transform.TransformDirection(n[i]).normalized;
                if (wn.y > 0.9f) pts.Add(w);
                else if (wn.z > 0.7f) fronts.Add(w);
            }
        }
        var result = new List<Riser>();
        if (!any) return result;
        Bounds bb = b;
        var levels = pts.GroupBy(p => Mathf.Round(p.y / 0.04f))
            .Select(g => new { y = g.Average(p => p.y), minX = g.Min(p => p.x), maxX = g.Max(p => p.x), front = g.Max(p => p.z) })
            .Where(l => l.maxX - l.minX > bb.size.x * 0.5f && l.y > bb.min.y + 0.02f)
            .OrderBy(l => l.y).ToList();
        float below = b.min.y;
        foreach (var l in levels)
        {
            float hgt = l.y - below;
            if (hgt < 0.05f) continue;
            float lo = below, hi = l.y;
            // the riser surface itself (front-facing vertices of this step); the tread edge can sit behind a rounded nosing
            var face = fronts.Where(p => p.y > lo + 0.01f && p.y < hi - 0.01f && p.x > l.minX && p.x < l.maxX && p.z > l.front - 0.3f).ToList();
            float riserZ = face.Count > 0 ? Mathf.Max(face.Max(p => p.z), l.front) : l.front + 0.03f;
            if (result.Count == 0) Debug.Log($"[S6] First riser: tread edge z={l.front:F3}, riser face z={riserZ:F3} ({face.Count} verts)");
            result.Add(new Riser
            {
                centre = new Vector3((l.minX + l.maxX) * 0.5f, (below + l.y) * 0.5f, riserZ + 0.01f),
                width = l.maxX - l.minX, height = hgt, bottom = below, top = l.y
            });
            below = l.y;
        }
        if (result.Count < 3)   // fallback: even slope through the bounds
        {
            result.Clear();
            for (int k = 0; k < 10; k++)
            {
                float t0 = k / 10f, t1 = (k + 1) / 10f;
                float y0 = Mathf.Lerp(b.min.y, b.max.y, t0), y1 = Mathf.Lerp(b.min.y, b.max.y, t1);
                result.Add(new Riser { centre = new Vector3(b.center.x, (y0 + y1) * 0.5f, Mathf.Lerp(b.max.z, b.min.z, t0)),
                                       width = b.size.x, height = y1 - y0, bottom = y0, top = y1 });
            }
        }
        return result;
    }

    static GameObject MakeDrum(Vector3 floorPos)
    {
        var root = new GameObject(DrumName);
        Undo.RegisterCreatedObjectUndo(root, "Build Scene 6");
        root.transform.position = floorPos;
        Material stone = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/S5_SandstoneBlock.mat");
        Material head = AssetDatabase.LoadAssetAtPath<Material>(UiDir + "S6_DrumHeadMat.mat");
        if (head == null)
        {
            head = new Material(Shader.Find("Standard")) { color = new Color(0.45f, 0.3f, 0.18f) };
            AssetDatabase.CreateAsset(head, UiDir + "S6_DrumHeadMat.mat");
        }
        GameObject Part(PrimitiveType t, string n, Vector3 pos, Vector3 rot, Vector3 scale, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(t);
            g.name = n;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos; g.transform.localEulerAngles = rot; g.transform.localScale = scale;
            if (m != null) g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }
        Part(PrimitiveType.Cube, "Pedestal", new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.9f, 0.4f, 0.55f), stone);
        Part(PrimitiveType.Sphere, "Body", new Vector3(0f, 0.68f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.5f, 0.85f, 0.5f), stone);
        Part(PrimitiveType.Cylinder, "Head_Left", new Vector3(0.4f, 0.68f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.36f, 0.03f, 0.36f), head);
        Part(PrimitiveType.Cylinder, "Head_Right", new Vector3(-0.4f, 0.68f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.4f, 0.03f, 0.4f), head);
        Part(PrimitiveType.Cylinder, "Band", new Vector3(0f, 0.68f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.52f, 0.05f, 0.52f), head);
        return root;
    }

    static void AppendMove(AnimationCurve c, double from, double to, float a, float b)
    {
        Keyframe[] keys = c.keys;
        Keyframe last = keys[keys.Length - 1];
        last.outTangent = 0f;                       // nothing came after it before; keep it flat into the walk
        c.MoveKey(keys.Length - 1, last);
        c.AddKey(new Keyframe((float)from, a, 0f, 0f));
        c.AddKey(new Keyframe((float)to, b, 0f, 0f));   // flat tangents = slow start, slow stop
    }

    static IEnumerable<TimelineClip> AllClips(TrackAsset t)
    {
        foreach (TimelineClip c in t.GetClips()) yield return c;
        foreach (TrackAsset child in t.GetChildTracks())
            foreach (TimelineClip c in AllClips(child)) yield return c;
    }

    static void Final(TimelineAsset timeline, PlayableDirector director, TrackAsset group, string name, GameObject target, double start, double end)
    {
        Act(timeline, director, group, name, target, start, end);
        group.GetChildTracks().OfType<ActivationTrack>().Last(t => t.name == name).postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
    }

    static void RemovePrevious(Scene scene, PlayableDirector director, TimelineAsset timeline, AudioTrack audioTrack,
        AnimationClip playerClip, EditorCurveBinding px, EditorCurveBinding py, EditorCurveBinding pz, double s6Start)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        foreach (TimelineClip c in audioTrack.GetClips().ToList())
            if (c.displayName == Label1 || c.displayName == Label2) timeline.DeleteClip(c);
        foreach (GameObject g in scene.GetRootGameObjects().Where(g => g.name == NumbersName || g.name == LightsName || g.name == DrumName).ToList())
            Undo.DestroyObjectImmediate(g);
        foreach (var bind in new[] { px, py, pz })   // only the keys this builder added (at/after the Scene 6 start)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(playerClip, bind);
            if (c == null) continue;
            for (int i = c.length - 1; i >= 0; i--) if (c.keys[i].time >= s6Start - 0.01) c.RemoveKey(i);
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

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

// Editor-only tool (nothing here runs in the game). Level 3 / Scene 6 (the Virahanka staircase) ONLY.
// Nothing in Level1 / Level2 or in other Level 3 scenes is changed.
//
// Tools > Scene 6 > 1. Restyle Lighting + UI, Appear Sounds, Fix Lag + Flicker (Level3)
//   LAG + FLICKER
//   - The 5 realtime "Important" stair lights (S6_StairLights) are switched off and replaced by BAKED lights at the
//     same places (S6_BakedLights) + light probes. They re-drew the whole staircase 5 extra times per eye, washed it
//     out, and popped on/off per object when the head moved (flicker). The two runtime lights of the shrine/drum
//     decoration are removed in StaircaseDecoration.cs too. No shadows anywhere in Scene 6.
//   - Stair plates: plate, lit plate, glow, number, highlight aura and the "21" plate were see-through sprites at the
//     same spot, so their draw order swapped as the head moved (flicker). They now have a fixed draw order, and the
//     "?" step hides when "21" appears (it was drawn exactly on top of it).
//   LIGHTING (reference: warm golden staircase, burning torches, glowing doorway)
//   - Real flames + soft halos on the two pillar torches, warm torch / doorway / fill / shrine baked lights.
//   UI (reference: navy + gold "DISCOVER THE PATTERN" board with cream equation pills, gold lit plates)
//   - S6_DiscoverPattern_UI prefab: new board, header with wings + gem, equation pills (red answers), purple prompt
//     pill with hand icon, navy inscription + caption. Board, prompt and caption are moved to the player's EYE LEVEL.
//   - Lit stair plates use a gold plate with a dark number. S6_After13Question_UI gets the Scene 5 question style.
//   APPEAR SOUND
//   - "12appear sound" plays every time a number or a panel appears in Scene 6 (new timeline group
//     "S6 Appear Sounds + Fixes", AudioSource S6_Appear_SFX).
//
// Tools > Scene 6 > 2. Bake Level3 Lighting   (needed once after step 1)
// Running step 1 again is safe: it replaces only what it made itself.
public static class Scene6RestyleAndPerformance
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root      = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string UiDir     = Root + "Level3_UI/";
    const string PatternPrefab = Root + "Scene6_Pattern_UI/S6_DiscoverPattern_UI.prefab";
    const string QuestionPrefab = UiDir + "S6_After13Question_UI.prefab";
    const string FirePrefab = "Assets/Vefects/Free Fire VFX/Particles/VFX_Fire_01_Medium.prefab";
    const string AppearClipPath = Root + "bg sound/12appear sound.mp3";

    const string BakedLightsName = "S6_BakedLights", ProbesName = "S6_LightProbes", FlamesName = "S6_TorchFlames";
    const string AppearSrcName = "S6_Appear_SFX", GroupName = "S6 Appear Sounds + Fixes";
    const double SceneStart = 82.0, SceneEnd = 158.5;

    // tracks whose "Active" clips mean "a number or a panel appears"
    static readonly string[] AppearTracks =
    {
        "S6 Light 1", "S6 Light 2", "S6 Light 3", "S6 Light 5", "S6 Light 8", "S6 Light 13", "S6 Light ?",
        "Prompt - click five", "Illuminate 5", "Parchment equations", "2 + 3 = 5", "Illuminate 8", "3 + 5 = 8",
        "Illuminate 2", "Illuminate 3", "Poetry origin caption", "Virahanka Fibonacci inscription",
        "S6CS Question Panel", "S6CS Options", "S6CS Prompt: Click the correct number", "S6CS Step 21",
    };

    static readonly Color Torch = new Color(1f, 0.6f, 0.28f);

    // ======================================================================
    [MenuItem("Tools/Scene 6/1. Restyle Lighting + UI, Appear Sounds, Fix Lag + Flicker (Level3)")]
    static void Restyle()
    {
        // Timeline "Preview" drives objects in the scene: switch it off first so only real values are changed/saved.
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        GameObject Rt(string n) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == n);
        GameObject numbers = Rt("S6_StairNumbers"), stairLights = Rt("S6_StairLights"), step21 = Rt("S6_Step21");
        GameObject trail = Rt("S6_GoldenTrail"), doorway = Rt("S6_DoorwayOpen"), pattern = Rt("S6_DiscoverPattern_UI");
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        Transform torchGrp = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Torch_Grp (8)");
        if (numbers == null || stairLights == null || step21 == null || pattern == null || director == null)
        {
            Debug.LogError($"[S6 Restyle] Missing: S6_StairNumbers={numbers != null} S6_StairLights={stairLights != null} " +
                           $"S6_Step21={step21 != null} S6_DiscoverPattern_UI={pattern != null} director={director != null}");
            return;
        }
        var timeline = (TimelineAsset)director.playableAsset;
        var log = new List<string>();
        Undo.SetCurrentGroupName("Scene 6 Restyle");
        int undoGroup = Undo.GetCurrentGroup();

        Transform missing = numbers.transform.Find("Step_Missing");
        float stairX = missing != null ? missing.position.x : numbers.transform.position.x;
        Transform step1 = numbers.transform.Find("Step_1");
        Vector3 eye = EyeAt(director, timeline, 115.0,
            step1 != null ? step1.position + new Vector3(0f, 3.5f, 5.6f) : new Vector3(stairX, 4.7f, -144.5f));
        log.Add($"player eye in Scene 6: {eye}");

        // ---------------- LAG + FLICKER: realtime stair lights off, baked lights instead ----------------
        foreach (Light l in stairLights.GetComponentsInChildren<Light>(true))
        {
            Undo.RecordObject(l, "S6 lights");
            l.enabled = false;
            l.shadows = LightShadows.None;
        }
        if (doorway != null)
            foreach (Light l in doorway.GetComponentsInChildren<Light>(true))
            {
                Undo.RecordObject(l, "S6 lights");
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.Auto;
            }

        GameObject old = Rt(BakedLightsName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var baked = new GameObject(BakedLightsName);
        Undo.RegisterCreatedObjectUndo(baked, "S6 lights");
        SceneManager.MoveGameObjectToScene(baked, scene);
        Vector3 L(string n) { Transform t = stairLights.transform.Find(n); return t != null ? t.position : Vector3.zero; }
        BakedLight(baked.transform, "Doorway_Glow",   L("Doorway_Glow") + new Vector3(0f, 0f, -0.4f), new Color(1f, 0.74f, 0.42f), 2.1f, 6.5f);
        BakedLight(baked.transform, "Stairs_Fill",    L("Step_Cream_Fill"), new Color(1f, 0.84f, 0.62f), 1.0f, 6f);
        BakedLight(baked.transform, "Chamber_Fill",   L("Chamber_Warm_Fill"), new Color(1f, 0.72f, 0.46f), 0.7f, 7f);
        Vector3 shrine = new Vector3(-0.195f + 2.65f, 0.9445f + 2.4f, -150.144f);   // where the decoration's shrine light was
        BakedLight(baked.transform, "Shrine_Warm",    shrine, new Color(1f, 0.6f, 0.26f), 1.3f, 4f);
        BakedLight(baked.transform, "Drum_Warm",      new Vector3(-0.195f - 2.5f, 0.9445f + 2f, -149.144f), new Color(1f, 0.74f, 0.42f), 0.9f, 3.8f);

        // ---------------- LIGHTING: flames on the two pillar torches ----------------
        GameObject oldFlames = Rt(FlamesName);
        if (oldFlames != null) Undo.DestroyObjectImmediate(oldFlames);
        var flames = new GameObject(FlamesName);
        Undo.RegisterCreatedObjectUndo(flames, "S6 flames");
        SceneManager.MoveGameObjectToScene(flames, scene);
        var firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FirePrefab);
        Material halo = AssetDatabase.LoadAssetAtPath<Material>(Root + "scene3/Scene5/UI/S5_TorchHaloMat.mat");
        int flameCount = 0;
        if (torchGrp != null)
        {
            foreach (MeshRenderer r in torchGrp.GetComponentsInChildren<MeshRenderer>(true))
            {
                Bounds b = r.bounds;
                Vector3 tip = new Vector3(b.center.x, b.max.y - 0.04f, b.center.z);
                if (firePrefab != null)
                {
                    var fire = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab, scene);
                    fire.name = "Flame_" + (b.center.x > stairX ? "Left" : "Right");
                    fire.transform.SetParent(flames.transform, true);
                    fire.transform.position = tip;
                    fire.transform.localScale = new Vector3(0.5f, 0.55f, 0.5f);
                    foreach (Transform c in fire.GetComponentsInChildren<Transform>(true))
                        if (c.name.Contains("Distortion") || c.name == "Ashes" || c.name == "Lights") c.gameObject.SetActive(false);
                    foreach (Light l in fire.GetComponentsInChildren<Light>(true)) l.enabled = false;
                    foreach (ParticleSystemRenderer pr in fire.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    {
                        pr.shadowCastingMode = ShadowCastingMode.Off;
                        pr.receiveShadows = false;
                    }
                }
                if (halo != null)
                {
                    GameObject h = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    h.name = "Halo";
                    Object.DestroyImmediate(h.GetComponent<Collider>());
                    h.transform.SetParent(flames.transform, false);
                    h.transform.position = tip + Vector3.up * 0.3f;
                    h.transform.rotation = Quaternion.LookRotation((h.transform.position - eye).normalized, Vector3.up);
                    h.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
                    var mr = h.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = halo;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                BakedLight(baked.transform, "Torch_" + (b.center.x > stairX ? "Left" : "Right"),
                    tip + Vector3.up * 0.35f + (eye - tip).WithY(0f).normalized * 0.4f, Torch, 1.7f, 6f);
                flameCount++;
            }
        }
        log.Add($"torch flames: {flameCount} (Torch_Grp (8) {(torchGrp != null ? "found" : "NOT found")})");

        // light probes around the staircase (the decoration, drum and plates take their light from these)
        GameObject oldProbes = Rt(ProbesName);
        if (oldProbes != null) Undo.DestroyObjectImmediate(oldProbes);
        var probesGo = new GameObject(ProbesName);
        Undo.RegisterCreatedObjectUndo(probesGo, "S6 probes");
        SceneManager.MoveGameObjectToScene(probesGo, scene);
        Vector3 pc = new Vector3(stairX, 3.6f, -149.6f);
        probesGo.transform.position = pc;
        var pts = new List<Vector3>();
        for (int x = 0; x < 5; x++)
            for (int y = 0; y < 4; y++)
                for (int z = 0; z < 6; z++)
                    pts.Add(new Vector3(Mathf.Lerp(-3.2f, 3.2f, x / 4f), Mathf.Lerp(-2.4f, 2.6f, y / 3f), Mathf.Lerp(-5f, 4.8f, z / 5f)));
        probesGo.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();

        // no shadows anywhere in Scene 6
        foreach (GameObject g in new[] { numbers, step21, trail, doorway, Rt("S6_StoneDrum") }.Where(g => g != null))
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "S6 shadows");
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        log.Add("stair lights -> baked (S6_BakedLights) + light probes, no shadows");

        // ---------------- FLICKER: fixed draw order + gold lit plates ----------------
        Sprite gold = PlateSprite("S6_PlateGold.png");
        foreach (Transform step in numbers.transform.Cast<Transform>().Concat(new[] { step21.transform }))
        {
            int o = step == step21.transform ? 10 : 0;
            Order(step.Find("Lit/Glow"), 1 + o, null, new Color(1f, 0.62f, 0.2f, 0.85f));
            Order(step.Find("Plaque"), 2 + o, null, new Color(0.95f, 0.92f, 0.86f, 1f));
            Order(step.Find("Lit/PlaqueLit"), 3 + o, gold, Color.white);
            Transform num = step.Find("Number");
            if (num != null)
            {
                var mr = num.GetComponent<MeshRenderer>();
                if (mr != null) { Undo.RecordObject(mr, "S6 order"); mr.sortingOrder = 5 + o; }
                var t = num.GetComponent<TMP_Text>();
                if (t != null) { Undo.RecordObject(t, "S6 order"); t.color = new Color32(0x2E, 0x17, 0x05, 0xFF); }
            }
        }
        // the 21 plate sits exactly on the "?" plate: bring it 2 cm towards the learner
        Transform p21 = step21.transform.Find("Plaque"), pMissing = missing != null ? missing.Find("Plaque") : null;
        if (p21 != null && pMissing != null)
        {
            Undo.RecordObject(step21.transform, "S6 order");
            Vector3 target = pMissing.position + (eye - pMissing.position).normalized * 0.02f;
            step21.transform.position += target - p21.position;
        }
        if (trail != null) foreach (SpriteRenderer s in trail.GetComponentsInChildren<SpriteRenderer>(true)) { Undo.RecordObject(s, "S6 order"); s.sortingOrder = 0; }
        if (doorway != null) foreach (SpriteRenderer s in doorway.GetComponentsInChildren<SpriteRenderer>(true)) { Undo.RecordObject(s, "S6 order"); s.sortingOrder = 0; }
        log.Add("stair plates: fixed draw order (glow 1, plate 2, lit gold plate 3, number 5; '21' +10), gold lit plates");

        // ---------------- REAL PLANTS (photo leaves, cutout) instead of the flat procedural ivy / ferns ----------------
        log.Add(Plants(scene, eye, stairX));

        // ---------------- UI ----------------
        log.Add(RestylePattern(pattern, eye, stairX));
        log.Add(Scene5RestyleAndPerformance.RestyleQuestionUi(QuestionPrefab));

        // ---------------- TIMELINE: appear sounds + hide "?" when 21 appears ----------------
        log.Add(TimelineFixes(scene, director, timeline, numbers, missing));

        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[S6 Restyle] Done.\n- " + string.Join("\n- ", log) +
                  "\nNEXT: Tools > Scene 6 > 2. Bake Level3 Lighting (needed once so the new lighting shows).");
    }

    [MenuItem("Tools/Scene 6/2. Bake Level3 Lighting")]
    static void Bake() { Scene5RestyleAndPerformance.Bake(); }

    internal static void RunAll() { Restyle(); Bake(); }

    // ======================================================================
    // Real plants: photo-leaf vines on the two front pillars + two clay pots with a real shrub beside the stairs.
    // Cutout shader (sharp leaf edges, no sorting = no flicker), mipmaps that keep the leaf coverage, light probes,
    // no shadows, static-batched.
    // ======================================================================
    const string PlantDir = Root + "scene3/Scene6/";
    static string Plants(Scene scene, Vector3 eye, float stairX)
    {
        Material ivy  = PlantMaterial("S6_PlantIvy");
        Material bush = PlantMaterial("S6_PlantBush");
        if (ivy == null || bush == null) return "plants: textures not imported yet (click into Unity, run again)";
        Material clay = AssetDatabase.LoadAssetAtPath<Material>(PlantDir + "S6_ClayPot.mat");
        if (clay == null)
        {
            clay = new Material(Shader.Find("Standard")) { name = "S6_ClayPot" };
            AssetDatabase.CreateAsset(clay, PlantDir + "S6_ClayPot.mat");
        }
        clay.SetColor("_Color", new Color(0.62f, 0.31f, 0.16f));
        clay.SetFloat("_Glossiness", 0.15f);
        EditorUtility.SetDirty(clay);

        GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_Plants");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject("S6_Plants");
        Undo.RegisterCreatedObjectUndo(root, "S6 plants");
        SceneManager.MoveGameObjectToScene(root, scene);
        const float floorY = 0.9445f;

        // vines hanging in front of the two front pillars (where the old leaves were), flat against the pillar
        foreach (float side in new[] { 1f, -1f })
        {
            Transform q = Quad(root.transform, side > 0 ? "Vine_Left" : "Vine_Right", ivy,
                new Vector3(stairX + side * 2.6f, floorY + 4.35f, -150.8f), new Vector2(0.98f, 3.1f), Quaternion.LookRotation(Vector3.back));
            q.localScale = new Vector3(side > 0 ? 0.98f : -0.98f, 3.1f, 1f);   // mirror the right one
        }
        // clay pots with a real shrub, beside the first step
        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 p = new Vector3(stairX + side * 1.6f, floorY, -149.7f);
            Transform pot = Prim(root.transform, side > 0 ? "Pot_Left" : "Pot_Right", PrimitiveType.Cylinder, clay,
                p + Vector3.up * 0.22f, new Vector3(0.55f, 0.22f, 0.55f));
            Prim(pot, "Rim", PrimitiveType.Cylinder, clay, p + Vector3.up * 0.45f, new Vector3(0.64f, 0.035f, 0.64f));
            Vector3 b = p + Vector3.up * (0.36f + 0.48f);
            Vector3 look = b - eye; look.y = 0f;
            Quad(root.transform, side > 0 ? "Shrub_Left" : "Shrub_Right", bush, b, new Vector2(1.25f, 0.98f), Quaternion.LookRotation(look.normalized));
        }
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);   // lit by probes, batched
        }
        return "real plants: 2 vines on the pillars + 2 potted shrubs (cutout photo leaves)";
    }

    static Material PlantMaterial(string name)
    {
        string tex = PlantDir + name + ".png";
        var imp = AssetImporter.GetAtPath(tex) as TextureImporter;
        if (imp == null) return null;
        if (imp.textureType != TextureImporterType.Default || !imp.alphaIsTransparency || !imp.mipMapsPreserveCoverage || imp.wrapMode != TextureWrapMode.Clamp)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;       // no dark fringes
            imp.mipmapEnabled = true;             // no shimmer in VR
            imp.mipMapsPreserveCoverage = true;   // leaves do not vanish in the distance
            imp.alphaTestReferenceValue = 0.45f;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
        string matPath = PlantDir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Shader sh = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse");
        if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, matPath); }
        m.shader = sh;
        m.mainTexture = t;
        m.SetFloat("_Cutoff", 0.45f);
        m.SetColor("_Color", new Color(0.96f, 0.96f, 0.9f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Quad(Transform parent, string name, Material m, Vector3 pos, Vector2 size, Quaternion rot)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.position = pos;
        q.transform.rotation = rot;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        q.GetComponent<MeshRenderer>().sharedMaterial = m;
        return q.transform;
    }

    static Transform Prim(Transform parent, string name, PrimitiveType type, Material m, Vector3 pos, Vector3 scale)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, true);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.identity;
        Vector3 ps = parent.lossyScale;
        g.transform.localScale = new Vector3(scale.x / ps.x, scale.y / ps.y, scale.z / ps.z);
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g.transform;
    }

    // ======================================================================
    static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }

    static void BakedLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;          // "no shadow"
        l.lightmapBakeType = LightmapBakeType.Baked;
        l.renderMode = LightRenderMode.Auto;
    }

    static void Order(Transform t, int order, Sprite sprite, Color color)
    {
        var s = t != null ? t.GetComponent<SpriteRenderer>() : null;
        if (s == null) return;
        Undo.RecordObject(s, "S6 order");
        s.sortingOrder = order;
        if (sprite != null)
        {
            Vector2 size = s.size;
            s.sprite = sprite;
            s.drawMode = SpriteDrawMode.Sliced;
            s.size = size;
        }
        s.color = color;
    }

    static Sprite PlateSprite(string file)
    {
        string path = UiDir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        var st = new TextureImporterSettings(); imp.ReadTextureSettings(st);
        if (imp.textureType != TextureImporterType.Sprite || imp.spritePixelsPerUnit != 400f || st.spriteMeshType != SpriteMeshType.FullRect)
        {
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 400f; imp.spriteBorder = new Vector4(40, 40, 40, 40);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp;
            imp.ReadTextureSettings(st); st.spriteMeshType = SpriteMeshType.FullRect; imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Player eye position at timeline time t, read (not played) from the player's recorded animation.
    static Vector3 EyeAt(PlayableDirector director, TimelineAsset timeline, double t, Vector3 fallback)
    {
        AnimationTrack tr = timeline.GetOutputTracks().OfType<AnimationTrack>()
            .FirstOrDefault(x => director.GetGenericBinding(x) is Animator a && a.gameObject.name == "player (1)");
        if (tr == null || tr.infiniteClip == null) return fallback;
        AnimationClip clip = tr.infiniteClip;
        float Get(string prop)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), prop));
            return c != null ? c.Evaluate((float)t) : float.NaN;
        }
        var local = new Vector3(Get("m_LocalPosition.x"), Get("m_LocalPosition.y"), Get("m_LocalPosition.z"));
        if (float.IsNaN(local.x) || float.IsNaN(local.y) || float.IsNaN(local.z)) return fallback;
        Vector3 root = tr.infiniteClipOffsetPosition + Quaternion.Euler(tr.infiniteClipOffsetEulerAngles) * local;
        var anim = (Animator)director.GetGenericBinding(tr);
        Camera cam = anim.GetComponentsInChildren<Camera>(true).FirstOrDefault(c => c.CompareTag("MainCamera"));
        return root + (cam != null ? cam.transform.position - anim.transform.position : Vector3.zero);
    }

    // ======================================================================
    // Discover-the-pattern UI (prefab): new art + eye-level placement
    // ======================================================================
    static string RestylePattern(GameObject instance, Vector3 eye, float stairX)
    {
        Sprite panel  = CentreQuestionTimelineBuilder.SpriteAt("S6_PatternPanel.png", new Vector4(96, 96, 96, 96));
        Sprite header = CentreQuestionTimelineBuilder.SpriteAt("S6_PatternHeader.png", Vector4.zero);
        Sprite pillEq = CentreQuestionTimelineBuilder.SpriteAt("S6_EquationPill.png", new Vector4(150, 0, 150, 0));
        Sprite gem    = CentreQuestionTimelineBuilder.SpriteAt("S5Q_GemOrnament.png", Vector4.zero);
        Sprite prompt = CentreQuestionTimelineBuilder.SpriteAt("S5Q_PromptPill.png", new Vector4(124, 0, 124, 0));
        Sprite hand   = CentreQuestionTimelineBuilder.SpriteAt("S5Q_HandIcon.png", Vector4.zero);
        if (panel == null || header == null || pillEq == null || gem == null || prompt == null || hand == null)
            return "UI: new sprites not imported yet (click into Unity, run again)";

        // where things go, computed in the scene instance (canvas: 1 unit = 1 mm, centre anchors)
        var canvasT = (RectTransform)instance.transform;
        Vector3 Local(Vector3 world) => canvasT.InverseTransformPoint(world);
        Quaternion Facing(Vector3 world)
        {
            Vector3 dir = world - eye; dir.y = 0f;
            Quaternion w = Quaternion.LookRotation(dir.normalized, Vector3.up);   // canvas UI is read looking along +forward
            return Quaternion.Inverse(canvasT.rotation) * w;
        }
        Vector3 boardW   = new Vector3(stairX - 2.35f, eye.y - 0.05f, canvasT.position.z) + (eye - canvasT.position).WithY(0f).normalized * 0.6f;
        Vector3 captionW = new Vector3(stairX, eye.y, canvasT.position.z);
        Transform insc = instance.transform.Find("OriginInscription");
        Vector3 inscW = insc != null ? new Vector3(stairX, eye.y + 1.05f, insc.position.z) : captionW + Vector3.up;

        GameObject root = PrefabUtility.LoadPrefabContents(PatternPrefab);
        try
        {
            TMP_Text Txt(string path) => root.transform.Find(path)?.GetComponent<TMP_Text>();
            Material outline = Scene5RestyleAndPerformance.OutlineMaterial(Txt("EquationScroll/ScrollHeading"));

            // ----- the board -----
            Transform scroll = root.transform.Find("EquationScroll");
            if (scroll != null)
            {
                var srt = (RectTransform)scroll;
                Vector3 lp = Local(boardW);
                srt.anchoredPosition = new Vector2(lp.x, lp.y);
                srt.localPosition = new Vector3(srt.localPosition.x, srt.localPosition.y, lp.z);
                srt.localRotation = Facing(boardW);
                srt.sizeDelta = new Vector2(1500f, 1200f);
                SetImage(scroll, panel, Image.Type.Sliced);
                foreach (string roll in new[] { "TopRoll", "BottomRoll" })
                {
                    Image ri = scroll.Find(roll)?.GetComponent<Image>();
                    if (ri != null) ri.enabled = false;
                }
                Transform heading = scroll.Find("ScrollHeading");
                Image banner = Child(scroll, "HeaderBanner", header, Image.Type.Simple, new Vector2(0f, 585f), new Vector2(1650f, 308f));
                if (heading != null) banner.transform.SetSiblingIndex(heading.GetSiblingIndex());
                Image gemImg = Child(scroll, "HeaderGem", gem, Image.Type.Simple, new Vector2(0f, 745f), new Vector2(560f, 201f));
                gemImg.preserveAspect = true;
                if (heading != null)
                {
                    gemImg.transform.SetSiblingIndex(heading.GetSiblingIndex());
                    var h = heading.GetComponent<TMP_Text>();
                    var hrt = (RectTransform)heading;
                    hrt.anchoredPosition = new Vector2(0f, 588f);
                    hrt.sizeDelta = new Vector2(1180f, 170f);
                    h.fontSize = 96f;
                    h.enableAutoSizing = false;
                    h.color = new Color(1f, 0.99f, 0.95f);
                    h.fontStyle = FontStyles.Bold;
                    h.characterSpacing = 3f;
                    h.alignment = TextAlignmentOptions.Center;
                    if (outline != null) h.fontSharedMaterial = outline;
                }
                Equation(scroll.Find("Equation_2Plus3"), pillEq, 170f);
                Equation(scroll.Find("Equation_3Plus5"), pillEq, -210f);
            }

            // ----- "Click the number 5" prompt: purple pill + hand, same place as the board (shown before it) -----
            Transform click = root.transform.Find("ClickFivePrompt");
            if (click != null)
            {
                var crt = (RectTransform)click;
                Vector3 lp = Local(boardW);
                crt.anchoredPosition = new Vector2(lp.x, lp.y);
                crt.localPosition = new Vector3(crt.localPosition.x, crt.localPosition.y, lp.z);
                crt.localRotation = Facing(boardW);
                crt.sizeDelta = new Vector2(1760f, 270f);
                SetImage(click, prompt, Image.Type.Sliced);
                Image icon = Child(click, "HandIcon", hand, Image.Type.Simple, new Vector2(-1760f * 0.5f + 140f, 0f), new Vector2(270f, 270f));
                icon.preserveAspect = true;
                icon.transform.SetAsLastSibling();
                TMP_Text t = click.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
                if (t != null)
                {
                    t.text = Scene5RestyleAndPerformance.SentenceCase(t.text);
                    t.fontSize = 100f;
                    t.enableAutoSizing = false;
                    t.color = new Color(1f, 0.96f, 0.86f);
                    t.fontStyle = FontStyles.Bold;
                    var trt = (RectTransform)t.transform;
                    trt.anchoredPosition = new Vector2(120f, 2f);
                    trt.sizeDelta = new Vector2(1420f, 220f);
                }
            }

            // ----- inscription (above the "?" step) and caption (eye level, in front of the stairs) -----
            Transform inscP = root.transform.Find("OriginInscription");
            if (inscP != null)
            {
                var irt = (RectTransform)inscP;
                Vector3 lp = Local(inscW);
                irt.anchoredPosition = new Vector2(lp.x, lp.y);
                irt.sizeDelta = new Vector2(2100f, 640f);
                SetImage(inscP, panel, Image.Type.Sliced);
                TMP_Text t = inscP.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
                if (t != null) { t.color = new Color(1f, 0.84f, 0.42f); t.fontStyle = FontStyles.Bold; }
            }
            Transform cap = root.transform.Find("OriginCaption");
            if (cap != null)
            {
                var art = (RectTransform)cap;
                Vector3 lp = Local(captionW);
                art.anchoredPosition = new Vector2(lp.x, lp.y);
                art.sizeDelta = new Vector2(2400f, 440f);
                SetImage(cap, panel, Image.Type.Sliced);
                TMP_Text t = cap.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
                if (t != null)
                {
                    t.color = new Color(1f, 0.95f, 0.84f);
                    t.fontSize = 86f;
                    t.enableAutoSizing = false;
                    t.enableWordWrapping = true;
                    ((RectTransform)t.transform).sizeDelta = new Vector2(2150f, 360f);
                }
            }

            // ----- highlight auras on the steps: behind the plates (fixed draw order) -----
            foreach (SpriteRenderer s in root.GetComponentsInChildren<SpriteRenderer>(true)) s.sortingOrder = 1;

            PrefabUtility.SaveAsPrefabAsset(root, PatternPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return $"pattern UI restyled; board at eye level {boardW}";
    }

    static void Equation(Transform eq, Sprite pill, float y)
    {
        if (eq == null) return;
        var rt = (RectTransform)eq;
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(1280f, 290f);
        SetImage(eq, pill, Image.Type.Sliced);
        TMP_Text t = eq.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
        if (t == null) return;
        t.text = t.text.Replace("#B83314", "#D81E1E");
        t.color = new Color32(0x1B, 0x24, 0x52, 0xFF);
        t.fontSize = 155f;
        t.enableAutoSizing = false;
        t.fontStyle = FontStyles.Bold;
        ((RectTransform)t.transform).sizeDelta = new Vector2(1000f, 240f);
    }

    static void SetImage(Transform t, Sprite s, Image.Type type)
    {
        var img = t.GetComponent<Image>();
        if (img == null) return;
        img.sprite = s;
        img.type = type;
        img.color = Color.white;
        img.raycastTarget = false;
    }

    static Image Child(Transform parent, string name, Sprite s, Image.Type type, Vector2 pos, Vector2 size)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>();
            t = go.transform;
        }
        var img = t.GetComponent<Image>();
        img.sprite = s;
        img.type = type;
        img.raycastTarget = false;
        img.color = Color.white;
        var rt = (RectTransform)t;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, -1f);
        return img;
    }

    // ======================================================================
    // Timeline: appear sound on every number / panel, and hide "?" from the moment 21 appears
    // ======================================================================
    static string TimelineFixes(Scene scene, PlayableDirector director, TimelineAsset timeline, GameObject numbers, Transform missing)
    {
        foreach (TrackAsset g in timeline.GetRootTracks().Where(t => t is GroupTrack && t.name == GroupName).ToList())
        {
            foreach (TrackAsset child in g.GetChildTracks()) director.ClearGenericBinding(child);
            timeline.DeleteTrack(g);
        }
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AppearClipPath);
        if (clip == null) return "appear sound NOT found: " + AppearClipPath;

        var times = new List<double>();
        foreach (TrackAsset t in timeline.GetOutputTracks().OfType<ActivationTrack>())
        {
            if (!AppearTracks.Contains(t.name.Trim('\''))) continue;
            foreach (TimelineClip c in t.GetClips())
                if (c.displayName == "Active" && c.start >= SceneStart && c.start <= SceneEnd) times.Add(c.start);
        }
        times.Sort();
        var merged = new List<double>();
        foreach (double t in times)
            if (merged.Count == 0 || t - merged[merged.Count - 1] > 0.3) merged.Add(t);

        GameObject src = scene.GetRootGameObjects().FirstOrDefault(g => g.name == AppearSrcName);
        if (src == null)
        {
            src = new GameObject(AppearSrcName);
            Undo.RegisterCreatedObjectUndo(src, "S6 appear");
            SceneManager.MoveGameObjectToScene(src, scene);
        }
        var audio = src.GetComponent<AudioSource>();
        if (audio == null) audio = src.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        audio.volume = 0.75f;

        var group = timeline.CreateTrack<GroupTrack>(null, GroupName);
        var track = timeline.CreateTrack<AudioTrack>(group, "S6 Appear SFX");
        director.SetGenericBinding(track, audio);
        foreach (double t in merged)
        {
            TimelineClip c = track.CreateClip(clip);
            c.start = t;
            c.duration = clip.length;
            c.displayName = "appear";
        }

        // "?" step: on until 21 appears (it was drawn on the same spot as 21)
        string hide = "";
        TrackAsset step21Track = timeline.GetOutputTracks().FirstOrDefault(t => t.name == "S6CS Step 21");
        TrackAsset numbersTrack = timeline.GetOutputTracks().FirstOrDefault(t => t.name == "S6 Inscribed Steps");
        if (missing != null && step21Track != null && numbersTrack != null && step21Track.GetClips().Any())
        {
            double from = numbersTrack.GetClips().Min(c => c.start);
            double until = step21Track.GetClips().Min(c => c.start);
            var act = timeline.CreateTrack<ActivationTrack>(group, "S6 '?' step until 21");
            act.postPlaybackState = ActivationTrack.PostPlaybackState.LeaveAsIs;
            TimelineClip ac = act.CreateDefaultClip();
            ac.start = from;
            ac.duration = until - from;
            ac.displayName = "Active";
            director.SetGenericBinding(act, missing.gameObject);
            hide = $", '?' step hidden from {until:F2}s";
        }
        return $"appear sound at {merged.Count} moments: {string.Join(", ", merged.Select(t => t.ToString("F2")))}{hide}";
    }
}

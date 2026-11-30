using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Editor-only tool (nothing here runs in the game). Level 3 / Scene 5 (magic square) ONLY.
//
// Tools > Scene 5 > 1. Restyle Lighting + UI, Fix Lag + Flicker (Level3)
//   LAG
//   - The 4 pillar torch fires: the "Distortion" heat-haze is switched off (it grabs the whole screen every frame
//     for every torch = very slow on a VR headset, and can flicker).
//   - Scene 5's own lights (Grid_SpotLight, Platform_Fill, Wall_Warm) become BAKED instead of realtime
//     "Important" lights (each one re-drew every Scene 5 object again, for each eye).
//   - The stone/gold parts of Scene 5 (platform, board, tiles, emblem, columns, sconces) are marked Static so Unity
//     batches them (fewer draw calls) and bakes their lighting. Things the timeline switches on/off, texts,
//     glows, UI and fire are NOT made static.
//   FLICKER
//   - Realtime lights were picked per object every frame (more lights than the quality setting allows), so lights
//     popped on/off when the head moved. Baked lighting + light probes cannot pop.
//   - The emblem's glow light (switched on by the timeline) is now a cheap vertex light.
//   LIGHTING (reference image: warm golden hall with wall torches)
//   - Scene-5-only copies of the gold and dot materials (the tunnel's own materials are NOT changed), warmer
//     pillars / sandstone, glowing gold dots, two wall torches with flames, soft torch halos, warmer/brighter
//     baked lights, a baked reflection probe so the gold shines, light probes for the moving/answer tiles.
//   UI (reference image: question panel, blue options, purple "Click the missing number." pill with a hand icon)
//   - S5_CentreQuestion_UI and S5_MiddleRowQuestion_UI prefabs: purple pill prompt + hand icon, sentence-case
//     prompt text, bigger cream option text with a dark outline, bigger gem ornament.
//
// Tools > Scene 5 > 2. Bake Level3 Lighting
//   Bakes the lighting (needed once after step 1, takes a few minutes) and saves the scene.
//
// Running step 1 again is safe: it replaces only the objects/materials it made itself.
public static class Scene5RestyleAndPerformance
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root      = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string MatDir    = Root + "scene3/Scene5/";
    const string FxDir     = Root + "scene3/Scene5/UI/";
    const string UiDir     = Root + "Level3_UI/";
    static readonly string[] QuestionPrefabs = { UiDir + "S5_CentreQuestion_UI.prefab", UiDir + "S5_MiddleRowQuestion_UI.prefab" };

    const string WallTorchesName = "S5_WallTorches";
    const string HaloName        = "S5_TorchHalo";
    const string ProbesName      = "S5_LightProbes";
    const string ReflProbeName   = "S5_ReflectionProbe";

    static readonly Color WarmTorch = new Color(1f, 0.62f, 0.3f);

    // ======================================================================
    [MenuItem("Tools/Scene 5/1. Restyle Lighting + UI, Fix Lag + Flicker (Level3)")]
    static void Restyle()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        GameObject square = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Scene5_MagicSquare");
        if (square == null) { Debug.LogError("[S5 Restyle] Scene5_MagicSquare not found in Level3."); return; }
        Transform sq = square.transform;
        Transform columns = sq.Find("Columns"), lights = sq.Find("Scene5_Lights"), board = sq.Find("GridBoard");
        Transform platform = sq.Find("Platform"), emblem = sq.Find("Emblem_15");
        if (columns == null || lights == null || board == null || platform == null || emblem == null)
        {
            Debug.LogError($"[S5 Restyle] Missing: Columns={columns != null} Scene5_Lights={lights != null} GridBoard={board != null} " +
                           $"Platform={platform != null} Emblem_15={emblem != null}");
            return;
        }
        Undo.SetCurrentGroupName("Scene 5 Restyle");
        int undoGroup = Undo.GetCurrentGroup();
        var log = new List<string>();

        // ---------------- materials (Scene 5 only) ----------------
        Material gold   = GoldMaterial();
        Material dots   = DotMaterial();
        Material haloMt = HaloMaterial();
        WarmOwnMaterials();
        if (gold == null || dots == null || haloMt == null) { Debug.LogError("[S5 Restyle] Could not create the Scene 5 materials."); return; }

        // gold parts: everything in Scene 5 that used the tunnel's arch material -> S5_GoldTrim (the tunnel keeps its own)
        Material archMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "Model/Materials/Turnel-Sun_Stair_Arch_01.mat");
        Material ballMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "secene 2/Scene4/Q_GoldBall.mat");
        int goldSwaps = 0, dotSwaps = 0;
        foreach (MeshRenderer r in sq.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (archMat != null && mats[i] == archMat) { mats[i] = gold; changed = true; goldSwaps++; }
                else if (ballMat != null && mats[i] == ballMat && r.transform.IsChildOf(platform)) { mats[i] = dots; changed = true; dotSwaps++; }
            }
            if (changed) { Undo.RecordObject(r, "S5 materials"); r.sharedMaterials = mats; }
        }
        log.Add($"gold parts -> S5_GoldTrim: {goldSwaps}, platform dots -> S5_GoldDot: {dotSwaps}");

        // ---------------- LAG: torch heat-haze off ----------------
        int hazeOff = 0;
        foreach (Transform t in sq.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Distortion" && t.GetComponent<ParticleSystem>() != null))
        {
            if (!t.gameObject.activeSelf) continue;
            Undo.RecordObject(t.gameObject, "S5 haze off");
            t.gameObject.SetActive(false);
            hazeOff++;
        }
        log.Add($"torch heat-haze (Distortion) switched off: {hazeOff}");

        // ---------------- LAG + FLICKER: lights ----------------
        SetBaked(lights.Find("Grid_SpotLight"), new Color(1f, 0.88f, 0.7f), 2.1f, 12f, LightShadows.Soft);
        SetBaked(lights.Find("Platform_Fill"),  new Color(1f, 0.7f, 0.42f), 0.9f, 6f, LightShadows.None);
        SetBaked(lights.Find("Wall_Warm"),      new Color(1f, 0.6f, 0.3f), 1.5f, 8f, LightShadows.Soft);
        foreach (Light l in columns.GetComponentsInChildren<Light>(true))
        {
            Undo.RecordObject(l, "S5 lights");
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.renderMode = LightRenderMode.Auto;
            l.color = WarmTorch;
            if (l.name == "Torch Glow Light") { l.intensity = 1.4f; l.range = 5f; }
            if (l.name == "Pillar Base Light") { l.intensity = 0.7f; l.range = 3.5f; }
        }
        Light emblemLight = emblem.GetComponentsInChildren<Light>(true).FirstOrDefault();
        if (emblemLight != null)
        {
            Undo.RecordObject(emblemLight, "S5 lights");
            emblemLight.renderMode = LightRenderMode.ForceVertex;   // cheap, never pops per pixel
            emblemLight.shadows = LightShadows.None;
            emblemLight.range = 6f;
        }
        log.Add("Scene 5 lights -> baked (torches warm), emblem glow light -> vertex light");

        // ---------------- LIGHTING: two wall torches ----------------
        Transform oldWall = sq.Find(WallTorchesName);
        if (oldWall != null) Undo.DestroyObjectImmediate(oldWall.gameObject);
        foreach (Transform h in sq.GetComponentsInChildren<Transform>(true).Where(t => t.name == HaloName).ToList())
            Undo.DestroyObjectImmediate(h.gameObject);

        Transform sconce = columns.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Torch_Sconce");
        var wall = new GameObject(WallTorchesName).transform;
        Undo.RegisterCreatedObjectUndo(wall.gameObject, "S5 wall torches");
        wall.SetParent(sq, false);
        Vector3 centre = platform.position + Vector3.up * 5f;     // middle of the room, torch height
        Camera cam = Camera.main != null ? Camera.main : Object.FindObjectsOfType<Camera>().FirstOrDefault(c => c.gameObject.scene == scene);
        Vector3 viewer = cam != null ? cam.transform.position : centre + Vector3.forward * 12f;
        Vector3 away = platform.position - viewer; away.y = 0f;
        if (away.sqrMagnitude > 0.01f) centre += away.normalized * 2.2f;   // beside the back pillars: visible from the learner
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 dir = Vector3.right * side;
            Vector3 pos, normal;
            if (!WallHit(scene, sq, centre, dir, out pos, out normal))
            {
                pos = centre + dir * 5.6f;
                normal = -dir;
                log.Add($"wall {(side < 0 ? "left" : "right")}: not found by raycast, placed 5.6 m from the centre (move it if needed)");
            }
            if (sconce == null) break;
            GameObject torch = Object.Instantiate(sconce.gameObject, wall);
            torch.name = side < 0 ? "WallTorch_Left" : "WallTorch_Right";
            torch.transform.position = pos + normal * 0.03f;
            torch.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);
            torch.transform.localScale = Vector3.one * 1.25f;
            foreach (Light l in torch.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
            foreach (Transform t in torch.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Distortion").ToList())
                Object.DestroyImmediate(t.gameObject);
            Transform fire = torch.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Torch_Fire") ?? torch.transform;
            var lgo = new GameObject("WallTorch_Light");
            lgo.transform.SetParent(torch.transform, false);
            lgo.transform.position = fire.position + Vector3.up * 0.35f + normal * 0.45f;
            var light = lgo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = WarmTorch;
            light.intensity = 1.9f;
            light.range = 7f;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.renderMode = LightRenderMode.Auto;
            MakeStatic(torch.transform, true);
            log.Add($"{torch.name} at {torch.transform.position}");
        }

        // soft glow halo at every torch flame (unlit, additive, no depth write = no flicker, almost free)
        foreach (Transform fire in sq.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Torch_Fire").ToList())
        {
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            halo.name = HaloName;
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            Undo.RegisterCreatedObjectUndo(halo, "S5 halos");
            halo.transform.SetParent(fire.parent, false);
            halo.transform.position = fire.position + Vector3.up * 0.3f;
            Vector3 look = halo.transform.position - viewer;
            halo.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward, Vector3.up);
            Vector3 s = halo.transform.parent.lossyScale;
            halo.transform.localScale = new Vector3(1.5f / Mathf.Max(0.01f, s.x), 1.5f / Mathf.Max(0.01f, s.y), 1f);
            var mr = halo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = haloMt;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(halo, 0);
        }

        // ---------------- LAG: static (batched + baked) stone/gold parts ----------------
        int statics = 0;
        statics += MakeStatic(platform, false);
        statics += MakeStatic(columns, false);
        foreach (string n in new[] { "Board_Stone", "Board_GoldRim" }) statics += MakeStatic(board.Find(n), false);
        Transform tiles = board.Find("Tiles");
        if (tiles != null)
            foreach (Transform tile in tiles.Cast<Transform>().Where(t => t.name.StartsWith("Tile_R")))
                statics += MakeStatic(tile.Find("Stone"), false);
        foreach (string n in new[] { "Emblem_Stone", "Emblem_GoldRing" }) statics += MakeStatic(emblem.Find(n), false);
        log.Add($"static (batched + baked) renderers: {statics}");

        // ---------------- light probes + reflection probe ----------------
        Bounds area = AreaBounds(sq);
        Transform oldProbes = sq.Find(ProbesName);
        if (oldProbes != null) Undo.DestroyObjectImmediate(oldProbes.gameObject);
        var probesGo = new GameObject(ProbesName);
        Undo.RegisterCreatedObjectUndo(probesGo, "S5 probes");
        probesGo.transform.SetParent(sq, false);
        probesGo.transform.position = area.center;
        var group = probesGo.AddComponent<LightProbeGroup>();
        var pts = new List<Vector3>();
        Vector3 ext = area.extents;
        for (int x = 0; x < 6; x++)
            for (int y = 0; y < 4; y++)
                for (int z = 0; z < 5; z++)
                    pts.Add(new Vector3(Mathf.Lerp(-ext.x * 0.9f, ext.x * 0.9f, x / 5f),     // stay inside the walls
                                        Mathf.Lerp(-ext.y * 0.85f, ext.y * 0.85f, y / 3f),
                                        Mathf.Lerp(-ext.z * 0.9f, ext.z * 0.9f, z / 4f)));
        group.probePositions = pts.ToArray();

        Transform oldRefl = sq.Find(ReflProbeName);
        if (oldRefl != null) Undo.DestroyObjectImmediate(oldRefl.gameObject);
        var reflGo = new GameObject(ReflProbeName);
        Undo.RegisterCreatedObjectUndo(reflGo, "S5 probes");
        reflGo.transform.SetParent(sq, false);
        reflGo.transform.position = board.position + Vector3.up * 0.5f;
        var refl = reflGo.AddComponent<ReflectionProbe>();
        refl.mode = ReflectionProbeMode.Baked;
        refl.size = area.size + Vector3.one * 2f;
        refl.center = area.center - reflGo.transform.position;
        refl.resolution = 128;
        refl.hdr = false;
        refl.importance = 2;
        refl.intensity = 1f;
        log.Add($"light probes: {pts.Count}, reflection probe: baked 128 px");

        // ---------------- UI prefabs ----------------
        foreach (string p in QuestionPrefabs) log.Add(RestyleQuestionUi(p));

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[S5 Restyle] Done.\n- " + string.Join("\n- ", log) +
                  "\nNEXT: Tools > Scene 5 > 2. Bake Level3 Lighting (needed once so the new warm lighting shows).");
    }

    // ======================================================================
    [MenuItem("Tools/Scene 5/2. Bake Level3 Lighting")]
    internal static void Bake()   // also used by Tools > Scene 6 > 2.
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();   // never bake a Timeline preview state
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        if (Lightmapping.isRunning) { Debug.LogWarning("[S5 Bake] A bake is already running."); return; }
        EditorSceneManager.SaveScene(scene);
        if (!Lightmapping.BakeAsync()) { Debug.LogError("[S5 Bake] Unity could not start the bake."); return; }
        Debug.Log("[S5 Bake] Baking Level3 lighting... (progress bar at the bottom right). The scene is saved when it finishes.");
        EditorApplication.update -= WaitForBake;
        EditorApplication.update += WaitForBake;
    }

    static void WaitForBake()
    {
        if (Lightmapping.isRunning) return;
        EditorApplication.update -= WaitForBake;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path == ScenePath) EditorSceneManager.SaveScene(scene);
        Debug.Log("[S5 Bake] Finished and saved Level3.");
    }

    // ======================================================================
    static void SetBaked(Transform t, Color color, float intensity, float range, LightShadows shadows)
    {
        Light l = t != null ? t.GetComponent<Light>() : null;
        if (l == null) return;
        Undo.RecordObject(l, "S5 lights");
        l.lightmapBakeType = LightmapBakeType.Baked;
        l.renderMode = LightRenderMode.Auto;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows;            // baked shadows only (no realtime cost)
    }

    // Marks every plain mesh under t as static (batched + baked). Skips texts, fire, glows and anything
    // the timeline switches on/off (inactive objects).
    static int MakeStatic(Transform t, bool includeInactive)
    {
        if (t == null) return 0;
        int n = 0;
        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(includeInactive))
        {
            GameObject go = r.gameObject;
            if (go.GetComponent<MeshFilter>() == null || go.GetComponent<TMP_Text>() != null) continue;
            if (go.GetComponentInParent<ParticleSystem>() != null || go.name == HaloName) continue;
            if (go.GetComponentsInParent<Transform>(true).Any(p => p.name == "Torch_Fire" || p.name.EndsWith("_FX") || p.name.Contains("Glow")))
                continue;
            Undo.RecordObject(go, "S5 static");
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            Undo.RecordObject(r, "S5 static");
            // thin / tiny parts (gold bands, sconce pieces, dots) get too few lightmap texels -> overlapping UVs,
            // blotches. They take their light from the light probes instead (still batched).
            Vector3 size = r.bounds.size;
            bool tiny = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.15f || size.magnitude < 0.6f;
            r.receiveGI = tiny ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.shadowCastingMode = ShadowCastingMode.On;   // only used by the bake (Scene 5 has no realtime shadows)
            n++;
        }
        return n;
    }

    // Raycast from the room centre to the tunnel wall (temporary mesh colliders on the tunnel, removed afterwards).
    static bool WallHit(Scene scene, Transform square, Vector3 from, Vector3 dir, out Vector3 point, out Vector3 normal)
    {
        point = normal = Vector3.zero;
        const float maxDist = 15f;
        var temp = new List<Collider>();
        var probe = new Bounds(from + dir * maxDist * 0.5f, new Vector3(maxDist + 2f, 4f, 4f));
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.transform == square) continue;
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
        RaycastHit[] hits = Physics.RaycastAll(from, dir, maxDist, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !h.transform.IsChildOf(square) && h.distance > 2.5f && Mathf.Abs(h.normal.y) < 0.5f)
            .OrderBy(h => h.distance).ToArray();
        foreach (Collider c in temp) Object.DestroyImmediate(c);
        Physics.SyncTransforms();
        if (hits.Length == 0) return false;
        point = hits[0].point;
        normal = hits[0].normal;
        normal.y = 0f;
        if (Vector3.Dot(normal, dir) > 0f) normal = -normal;   // two-sided walls: face into the room
        normal = normal.sqrMagnitude > 0.01f ? normal.normalized : -dir;
        return true;
    }

    static Bounds AreaBounds(Transform square)
    {
        Renderer[] rs = square.GetComponentsInChildren<Renderer>(false).Where(r => !(r is ParticleSystemRenderer)).ToArray();
        var b = new Bounds(square.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in rs)
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        b.Expand(new Vector3(0f, 0.5f, 0.5f));   // the wall torches already reach the side walls
        return b;
    }

    // ======================================================================
    // Materials (all Scene 5 only)
    // ======================================================================
    static Material GoldMaterial()
    {
        Material m = MakeOrLoad(MatDir + "S5_GoldTrim.mat", "Standard");
        if (m == null) return null;
        m.SetColor("_Color", new Color(0.93f, 0.7f, 0.34f));
        m.SetFloat("_Metallic", 0.8f);
        m.SetFloat("_Glossiness", 0.62f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.07f, 0.04f, 0.008f));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material DotMaterial()
    {
        Material m = MakeOrLoad(MatDir + "S5_GoldDot.mat", "Standard");
        if (m == null) return null;
        m.SetColor("_Color", new Color(1f, 0.8f, 0.36f));
        m.SetFloat("_Metallic", 0.55f);
        m.SetFloat("_Glossiness", 0.75f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.75f, 0.45f, 0.1f));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material HaloMaterial()
    {
        string texPath = FxDir + "S5_TorchHalo.png";
        var imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (imp != null && (imp.textureType != TextureImporterType.Default || !imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp))
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        Material m = MakeOrLoad(FxDir + "S5_TorchHaloMat.mat", "Legacy Shaders/Particles/Additive");
        if (m == null || tex == null) return null;
        m.mainTexture = tex;
        m.SetColor("_TintColor", new Color(1f, 0.5f, 0.18f, 0.34f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static void WarmOwnMaterials()   // these two belong to Scene 5 only
    {
        var pillar = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "S5_PillarFluted.mat");
        if (pillar != null)
        {
            Undo.RecordObject(pillar, "S5 materials");
            pillar.SetColor("_Color", new Color(0.96f, 0.88f, 0.74f));
            pillar.SetFloat("_Glossiness", 0.3f);
            pillar.SetColor("_EmissionColor", new Color(0.04f, 0.028f, 0.01f));
            EditorUtility.SetDirty(pillar);
        }
        var sand = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "S5_SandstoneBlock.mat");
        if (sand != null)
        {
            Undo.RecordObject(sand, "S5 materials");
            sand.SetColor("_Color", new Color(0.95f, 0.88f, 0.76f));
            sand.SetColor("_EmissionColor", new Color(0.05f, 0.035f, 0.015f));
            sand.SetFloat("_Glossiness", 0.2f);
            EditorUtility.SetDirty(sand);
        }
    }

    static Material MakeOrLoad(string path, string shaderName)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find(shaderName);
        if (sh == null) { Debug.LogError("[S5 Restyle] Shader not found: " + shaderName); return null; }
        if (m == null)
        {
            m = new Material(sh) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != sh) m.shader = sh;
        return m;
    }

    // ======================================================================
    // UI: purple prompt pill + hand icon, cream option text with outline, bigger gem
    // ======================================================================
    internal static string RestyleQuestionUi(string prefabPath)   // also used by the Scene 6 tool
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return "UI: not found " + prefabPath;
        Sprite pill = CentreQuestionTimelineBuilder.SpriteAt("S5Q_PromptPill.png", new Vector4(124, 0, 124, 0));
        Sprite hand = CentreQuestionTimelineBuilder.SpriteAt("S5Q_HandIcon.png", Vector4.zero);
        if (pill == null || hand == null) return "UI: S5Q_PromptPill.png / S5Q_HandIcon.png not imported yet (click into Unity, run again)";

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // prompt pill
            Transform plaque = root.transform.Find("PromptPlaque");
            if (plaque != null)
            {
                var img = plaque.GetComponent<Image>();
                img.sprite = pill;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                var prt = (RectTransform)plaque;
                prt.sizeDelta = new Vector2(1560f, 250f);
                prt.anchoredPosition = new Vector2(0f, -960f);

                Transform icon = plaque.Find("HandIcon");
                if (icon == null)
                {
                    var go = new GameObject("HandIcon", typeof(RectTransform));
                    go.transform.SetParent(plaque, false);
                    icon = go.transform;
                    var im = go.AddComponent<Image>();
                    im.raycastTarget = false;
                }
                var iconImg = icon.GetComponent<Image>();
                iconImg.sprite = hand;
                iconImg.type = Image.Type.Simple;
                iconImg.preserveAspect = true;
                var irt = (RectTransform)icon;
                irt.anchoredPosition = new Vector2(-1560f * 0.5f + 135f, 0f);
                irt.sizeDelta = new Vector2(250f, 250f);
                icon.SetAsLastSibling();

                TMP_Text txt = plaque.Find("Text")?.GetComponent<TMP_Text>();
                if (txt != null)
                {
                    txt.text = SentenceCase(txt.text);
                    txt.fontSize = 104f;
                    txt.color = new Color(1f, 0.96f, 0.86f);
                    txt.fontStyle = FontStyles.Bold;
                    txt.alignment = TextAlignmentOptions.Center;
                    var trt = (RectTransform)txt.transform;
                    trt.anchoredPosition = new Vector2(110f, 2f);
                    trt.sizeDelta = new Vector2(1240f, 200f);
                }
            }

            // option texts: bigger, cream, dark outline (like the reference)
            Material outline = OutlineMaterial(root.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.transform.parent != null && t.transform.parent.name.StartsWith("Option_")));
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true).Where(t => t.transform.parent != null && t.transform.parent.name.StartsWith("Option_")))
            {
                t.fontSize = 172f;
                t.color = new Color(1f, 0.95f, 0.8f);
                t.characterSpacing = 6f;
                if (outline != null) t.fontSharedMaterial = outline;
                ((RectTransform)t.transform).sizeDelta = new Vector2(1000f, 270f);
            }

            // question: bigger gem on top, darker warm brown text
            Transform gem = root.transform.Find("QuestionPanel/GemOrnament");
            if (gem != null)
            {
                ((RectTransform)gem).sizeDelta = new Vector2(780f, 280f);
                ((RectTransform)gem).anchoredPosition = new Vector2(0f, 312f);
            }
            TMP_Text q = root.transform.Find("QuestionPanel/QuestionText")?.GetComponent<TMP_Text>();
            if (q != null) q.color = new Color32(0x3A, 0x1C, 0x08, 0xFF);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return "UI restyled: " + System.IO.Path.GetFileName(prefabPath);
    }

    internal static Material OutlineMaterial(TMP_Text sample)
    {
        if (sample == null || sample.font == null || sample.font.material == null) return null;
        string path = UiDir + "S5Q_OptionTextOutline.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sample.font.material) { name = "S5Q_OptionTextOutline" };
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sample.font.material.shader;
        m.SetTexture("_MainTex", sample.font.material.GetTexture("_MainTex"));
        m.EnableKeyword("OUTLINE_ON");
        m.SetFloat("_OutlineWidth", 0.2f);
        m.SetColor("_OutlineColor", new Color(0.05f, 0.07f, 0.2f, 1f));
        m.SetFloat("_FaceDilate", 0.12f);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static string SentenceCase(string s)
    {
        if (string.IsNullOrEmpty(s) || s != s.ToUpperInvariant()) return s;   // already mixed case: keep
        string lower = s.ToLowerInvariant();
        return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
    }
}

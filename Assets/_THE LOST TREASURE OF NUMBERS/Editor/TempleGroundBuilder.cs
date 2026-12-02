using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Editor-only (nothing here runs in the game).
// Puts a stone-tile ground (temple courtyard) under and in front of the temple gate (Front_Gate) in
// Level1, Level2 and Level3, so the temple stands on the ground instead of floating in the air.
// It only ADDS one new root object "Temple_Ground" per level:
//   stone floor + golden sun in the floor + soft shadow where the temple meets the floor
//   + stone fillers under the pillar plinths (they hung above the floor)
//   + Level 1 and Level 2: a low carved boundary wall with posts and lamps (TG_Boundary)
//   + Level 3: the floor uses its own "Level 1 light" (shader TempleGround/Stone Fixed Light), so it looks like
//     the Level 1 floor although Level 3 has a weaker sun and darker sky light. Level 3's lights are not changed.
// Nothing that is already in the scenes is changed. Running it again replaces the old Temple_Ground.
// To move / raise the whole ground, move Temple_Ground.
public static class TempleGroundBuilder
{
    const string Root = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string OutDir = Root + "TempleGround";
    public const string GroundName = "Temple_Ground";

    class LevelPlan { public string path; public bool boundary; public bool level1Light; }
    static readonly LevelPlan[] Levels =
    {
        new LevelPlan { path = Root + "Scene/Level1.unity", boundary = true,  level1Light = false },
        new LevelPlan { path = Root + "Scene/Level2.unity", boundary = true,  level1Light = false },
        new LevelPlan { path = Root + "Scene/Level3.unity", boundary = false, level1Light = true  },
    };

    // ---- floor layout (metres) ----
    const float HalfWidth = 16f;          // floor reaches this far left and right of the temple centre
    const float FrontLength = 26f;        // how far the floor reaches in front of the bottom step
    const float BackLength = 4f;          // how far the floor reaches behind the temple base
    const float SlabThickness = 0.4f;
    const float TileWorldSize = 6f;       // the stone texture (4 x 4 stones) repeats every 6 m -> 1.5 m stones
    const float SunDiameter = 5f;
    const float SunGapFromSteps = 3.3f;   // centre of the golden sun this far in front of the bottom step
    const float ShadowWidth = 1.4f;
    const float ShadowStrength = 0.45f;
    const float FloorSinksIntoBase = 0.02f;

    // ---- boundary layout (metres) ----
    const float WallInset = 0.6f;         // wall centre line this far inside the floor edge
    const float WallHeight = 1.5f;        // top of the carved wall body (the coping stone sits on it)
    const float WallThick = 0.6f;
    const float PostSize = 0.9f;
    const float PostHeight = 2.0f;
    const float MaxPostGap = 5f;
    const float EntranceHalf = 4f;        // opening in the front wall, behind the start point
    const float PanelLength = 2.4f;       // one carved panel (two diamonds) on the wall
    const float LampHeight = 1.35f;

    // ---- look ----
    static readonly Color FloorTint = new Color(1f, 0.92f, 0.82f);
    static readonly Color WallTint = new Color(1f, 0.95f, 0.88f);
    // Level 1 light, used by the fixed-light floor in Level 3 (values from Level1.unity)
    static readonly Vector3 L1SunDir = new Vector3(0f, 0.711f, 0.703f);                     // towards the sun
    static readonly Color L1SunColor = new Color(1f, 0.9386792f, 0.8160377f) * 0.5f;       // colour x intensity 0.5
    static readonly Color L1Sky = new Color(1f, 0.88f, 0.68f), L1Horizon = new Color(0.85f, 0.65f, 0.42f), L1Ground = new Color(0.62f, 0.46f, 0.3f);
    const int TileTex = 1024, SunTex = 1024, PanelW = 1024, PanelH = 512;

    public const string LogPath = "Temp/TG_log.txt";
    static StringBuilder log = new StringBuilder();
    static void Log(string s) { log.AppendLine(s); Debug.Log("[Temple Ground] " + s); }

    class GroundAssets
    {
        public Material floor, sun, shadow, floorL1, sunL1, wall, lampMetal, lampGlow, lampPool, wallL1, lampMetalL1;
        public Mesh sunQuad;
    }

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Temple Ground/Add Ground In Level 1, 2 and 3")]
    public static void BuildAll()
    {
        log = new StringBuilder();
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Log("Stop Play mode first."); return; }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            GroundAssets a = MakeAssets(true);
            RenderPreviews("before", true);
            foreach (LevelPlan lp in Levels) BuildInScene(lp, a);
            RenderPreviews("after", false);
            RenderBoundaryPreview(a);
            AssetDatabase.SaveAssets();
            Log("DONE");
        }
        catch (Exception e) { Log("ERROR " + e); }
        finally { File.WriteAllText(LogPath, log.ToString()); }
    }

    // Level 3: the user copied TG_Boundary into Level 3 themselves. This gives every TG_Boundary in Level 3 the
    // Level 1 light (same fixed-light materials as the Level 3 floor). Only the boundary's materials are changed;
    // Level 1 / 2 keep their own materials.
    [MenuItem("Tools/Temple Ground/Level 1 Light On Level 3 Boundary")]
    public static void Level1LightOnLevel3Boundary()
    {
        log = new StringBuilder();
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Log("Stop Play mode first."); return; }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            GroundAssets a = MakeAssets(false);
            string path = Root + "Scene/Level3.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = false, wasDirty = false;
            if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); openedHere = true; }
            else wasDirty = scene.isDirty;
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                GameObject ground = roots.FirstOrDefault(g => g.name == GroundName);
                List<Transform> boundaries = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "TG_Boundary").ToList();
                if (boundaries.Count == 0) { Log("no TG_Boundary found in Level3"); return; }
                foreach (Transform b in boundaries)
                {
                    Log("TG_Boundary: " + PathOf(b) + "  position " + V(b.position) + "  rotation " + V(b.eulerAngles) + "  scale " + V(b.lossyScale));
                    if (ground != null)
                        Log("  Temple_Ground (floor) at " + V(ground.transform.position) + "  -> boundary is " + V(b.position - ground.transform.position)
                            + " away from the place the tool would put it");
                    foreach (Renderer r in b.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] ms = r.sharedMaterials;
                        bool changed = false;
                        for (int i = 0; i < ms.Length; i++)
                        {
                            Material sw = ms[i] == a.wall ? a.wallL1 : ms[i] == a.floor ? a.floorL1 : ms[i] == a.lampMetal ? a.lampMetalL1 : ms[i];
                            if (sw != ms[i]) { ms[i] = sw; changed = true; }
                        }
                        if (changed) { Undo.RecordObject(r, "Level 1 light on boundary"); r.sharedMaterials = ms; }
                        Log("  " + r.name + ": " + string.Join(", ", ms.Select(m => m != null ? m.name : "none")) + (changed ? "   (changed)" : "")
                            + "   bottom y " + r.bounds.min.y.ToString("0.00") + (ground != null ? "  floor top y " + ground.transform.position.y.ToString("0.00") : ""));
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (openedHere || !wasDirty) Log("saved: " + EditorSceneManager.SaveScene(scene));
                else Log("Level3 had unsaved changes of yours – NOT saved automatically (press Ctrl+S)");
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }

            if (SceneManager.GetActiveScene().path == path)
            {
                Transform gate = FindGate(SceneManager.GetActiveScene());
                Vector3 c = gate != null ? gate.position : Vector3.zero;
                var views = new[]
                {
                    new View("player", new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x, 3.0f, c.z - 2f), 100f),
                    new View("left",   new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x - 20f, 1.5f, c.z + 4f), 90f),
                    new View("wide",   new Vector3(c.x + 9f, 13f, 40f), new Vector3(c.x, 0f, c.z + 8f), 70f),
                    new View("lamp",   new Vector3(c.x - 10f, 2.2f, 14f), new Vector3(c.x - 15.5f, 1.2f, 10f), 60f),
                    new View("low",    new Vector3(c.x + 10f, 0.6f, 24f), new Vector3(c.x + 15.4f, 0.2f, 16f), 60f),
                };
                RenderViews(views, "l3boundary", "Level3");
            }
            AssetDatabase.SaveAssets();
            Log("DONE");
        }
        catch (Exception e) { Log("ERROR " + e); }
        finally { File.WriteAllText(LogPath, log.ToString()); }
    }

    [MenuItem("Tools/Temple Ground/Render Preview Pictures (to Temp folder)")]
    public static void PreviewOnly()
    {
        log = new StringBuilder();
        try { RenderPreviews("now", false); Log("DONE"); }
        catch (Exception e) { Log("ERROR " + e); }
        finally { File.WriteAllText(LogPath, log.ToString()); }
    }

    // ------------------------------------------------------------------ per scene

    static void BuildInScene(LevelPlan lp, GroundAssets a)
    {
        Scene scene = SceneManager.GetSceneByPath(lp.path);
        bool openedHere = false, wasDirty = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(lp.path, OpenSceneMode.Additive);
            openedHere = true;
        }
        else wasDirty = scene.isDirty;
        Log("== " + scene.name + (openedHere ? " (opened for the change)" : " (already open)"));
        try
        {
            GameObject root = BuildGround(scene, lp, a, HideFlags.None);
            if (root == null) return;

            EditorSceneManager.MarkSceneDirty(scene);
            if (openedHere || !wasDirty) Log("  saved: " + EditorSceneManager.SaveScene(scene));
            else Log("  this scene already had unsaved changes of yours – NOT saved automatically (press Ctrl+S)");
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static GameObject BuildGround(Scene scene, LevelPlan lp, GroundAssets a, HideFlags flags)
    {
        Transform gate = FindGate(scene);
        if (gate == null) { Log("  Front_Gate not found – skipped"); return null; }

        List<Renderer> gateRends;
        Bounds all; Rect fp; float baseY;
        MeasureTemple(gate, out gateRends, out all, out fp, out baseY);
        if (flags == HideFlags.None)
        {
            Log("  temple bounds " + V(all.min) + " .. " + V(all.max) + "   base y " + baseY.ToString("0.000"));
            Log("  base footprint x " + fp.xMin.ToString("0.00") + ".." + fp.xMax.ToString("0.00") + "  z " + fp.yMin.ToString("0.00") + ".." + fp.yMax.ToString("0.00"));
        }

        if (flags == HideFlags.None)
            foreach (GameObject g in scene.GetRootGameObjects())
                if (g.name == GroundName) UnityEngine.Object.DestroyImmediate(g);

        Material floorMat = lp.level1Light ? a.floorL1 : a.floor;
        Material sunMat = lp.level1Light ? a.sunL1 : a.sun;

        float y0 = baseY + FloorSinksIntoBase;
        float cx = fp.center.x, front = fp.yMax;
        GameObject root = NewObject(GroundName, flags);
        if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = new Vector3(cx, y0, front);
        string tag = flags == HideFlags.None ? scene.name : "Preview";

        // floor slab (local rectangle)
        float lx0 = -HalfWidth, lx1 = HalfWidth;
        float lz0 = (fp.yMin - BackLength) - front, lz1 = FrontLength;
        Mesh floorMesh = SaveMesh(MakeSlabMesh(lx0, lx1, lz0, lz1, SlabThickness), "TG_StoneFloor_" + tag, flags);
        MakeChild(root, "TG_StoneFloor", Vector3.zero, floorMesh, floorMat, flags);

        MakeChild(root, "TG_SunInFloor", new Vector3(0f, 0.012f, SunGapFromSteps), a.sunQuad, sunMat, flags);

        // parts standing on the floor: outlines for the soft shadow; stone filler under parts that hang above it
        var outlines = new List<Rect>();
        float plinthZ = float.NaN;
        foreach (Renderer r in gateRends)
        {
            float partBottom = r.bounds.min.y;
            if (partBottom > baseY + 0.45f) continue;
            Rect o = BottomOutline(r, partBottom + 0.05f);
            Rect lo = Rect.MinMaxRect(o.xMin - cx, o.yMin - front, o.xMax - cx, o.yMax - front);
            outlines.Add(lo);
            float gap = partBottom - y0;
            if (flags == HideFlags.None)
                Log("    stands on floor: " + r.name + "  outline x " + o.xMin.ToString("0.00") + ".." + o.xMax.ToString("0.00")
                    + " z " + o.yMin.ToString("0.00") + ".." + o.yMax.ToString("0.00") + "  gap above floor " + gap.ToString("0.00"));
            if (gap > 0.03f)
            {
                plinthZ = lo.center.y;
                string side = o.center.x < cx ? "Left" : "Right";
                Mesh fill = SaveMesh(MakeBlockMesh(lo, -0.05f, gap + 0.005f), "TG_PillarFill_" + side + "_" + tag, flags);
                MakeChild(root, "TG_PillarFill_" + side, Vector3.zero, fill, floorMat, flags);
            }
        }
        Mesh shadowMesh = SaveMesh(MakeShadowMesh(outlines, 0.008f, ShadowWidth, ShadowStrength), "TG_TempleShadow_" + tag, flags);
        MakeChild(root, "TG_TempleShadow", Vector3.zero, shadowMesh, a.shadow, flags);

        if (lp.boundary)
        {
            Rect localFp = Rect.MinMaxRect(fp.xMin - cx, fp.yMin - front, fp.xMax - cx, fp.yMax - front);
            if (float.IsNaN(plinthZ)) plinthZ = localFp.center.y;
            BuildBoundary(root, localFp, plinthZ, a, floorMat, lp.level1Light ? a.wallL1 : a.wall, lp.level1Light ? a.lampMetalL1 : a.lampMetal, tag, flags);
        }

        if (flags == HideFlags.None)
        {
            Log("  Temple_Ground at " + V(root.transform.position) + "  floor x " + (cx + lx0).ToString("0.0") + ".." + (cx + lx1).ToString("0.0")
                + "  z " + (front + lz0).ToString("0.0") + ".." + (front + lz1).ToString("0.0") + "  top y " + y0.ToString("0.000")
                + (lp.boundary ? "  + boundary wall" : "") + (lp.level1Light ? "  + Level 1 light on the floor" : ""));

            // report anything already in the scene that reaches down to the new floor
            Bounds box = new Bounds();
            box.SetMinMax(new Vector3(cx + lx0, y0 - 1.5f, front + lz0), new Vector3(cx + lx1, y0 + (lp.boundary ? 2.4f : 0.25f), front + lz1));
            var gateSet = new HashSet<Renderer>(gateRends);
            foreach (GameObject g in scene.GetRootGameObjects())
            {
                if (g == root) continue;
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || gateSet.Contains(r)) continue;
                    if (!r.gameObject.activeInHierarchy) continue;
                    if (r.bounds.Intersects(box))
                        Log("    touches ground area: " + PathOf(r.transform) + "  " + V(r.bounds.min) + " .. " + V(r.bounds.max));
                }
            }
        }
        return root;
    }

    static Transform FindGate(Scene scene)
    {
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (t.name == "Front_Gate" && t.parent != null && t.parent.name == "font_gate") return t;
        return null;
    }

    // temple = active mesh renderers under font_gate close to Front_Gate (Door & Front + Front_Gate parts)
    static void MeasureTemple(Transform gate, out List<Renderer> rends, out Bounds all, out Rect footprint, out float baseY)
    {
        Vector2 g2 = new Vector2(gate.position.x, gate.position.z);
        rends = gate.parent.GetComponentsInChildren<MeshRenderer>(false)
            .Where(r => r.enabled && Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), g2) < 12f && r.bounds.size.magnitude < 60f)
            .Cast<Renderer>().ToList();
        all = rends[0].bounds;
        foreach (Renderer r in rends) all.Encapsulate(r.bounds);
        baseY = all.min.y;

        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (Renderer r in rends)
        {
            if (r.bounds.min.y > baseY + 0.8f) continue;
            Rect o = BottomOutline(r, baseY + 0.8f);
            minX = Mathf.Min(minX, o.xMin); maxX = Mathf.Max(maxX, o.xMax);
            minZ = Mathf.Min(minZ, o.yMin); maxZ = Mathf.Max(maxZ, o.yMax);
        }
        footprint = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
    }

    // x/z rectangle of the part's vertices lower than maxY (its bottom face)
    static Rect BottomOutline(Renderer r, float maxY)
    {
        MeshFilter mf = r.GetComponent<MeshFilter>();
        Vector3[] vs = null;
        try { if (mf != null && mf.sharedMesh != null) vs = mf.sharedMesh.vertices; } catch { vs = null; }
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        if (vs != null)
        {
            Matrix4x4 m = r.transform.localToWorldMatrix;
            foreach (Vector3 v in vs)
            {
                Vector3 w = m.MultiplyPoint3x4(v);
                if (w.y > maxY) continue;
                if (w.x < minX) minX = w.x; if (w.x > maxX) maxX = w.x;
                if (w.z < minZ) minZ = w.z; if (w.z > maxZ) maxZ = w.z;
            }
        }
        if (minX > maxX) return Rect.MinMaxRect(r.bounds.min.x, r.bounds.min.z, r.bounds.max.x, r.bounds.max.z);
        return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
    }

    static GameObject NewObject(string name, HideFlags flags)
    {
        return flags == HideFlags.None ? new GameObject(name) : EditorUtility.CreateGameObjectWithHideFlags(name, flags);
    }

    static GameObject MakeChild(GameObject root, string name, Vector3 localPos, Mesh mesh, Material mat, HideFlags flags)
    {
        GameObject go = NewObject(name, flags);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = localPos;
        if (mesh == null) return go;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        mr.lightProbeUsage = LightProbeUsage.Off;          // lit by the sun light + sky colour, not by probes inside the tunnel
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return go;
    }

    // ------------------------------------------------------------------ boundary wall (Level 1 and 2)

    class Post { public Vector2 p; public Vector2 lamp; }

    // walls from both sides of the temple out to the corners, along both sides, and along the front with an
    // opening in the middle; a post at every corner / end and at least every 5 m; a lamp on the inner face of every post
    static void BuildBoundary(GameObject root, Rect templeFp, float backZ, GroundAssets a, Material stoneMat, Material wallMat, Material metalMat, string tag, HideFlags flags)
    {
        float xw = HalfWidth - WallInset, zf = FrontLength - WallInset;
        float xl = templeFp.xMin - PostSize * 0.5f - 0.05f, xr = templeFp.xMax + PostSize * 0.5f + 0.05f;
        var runs = new List<Vector2[]>
        {
            new[] { new Vector2(xl, backZ), new Vector2(-xw, backZ) },
            new[] { new Vector2(-xw, backZ), new Vector2(-xw, zf) },
            new[] { new Vector2(-xw, zf), new Vector2(-EntranceHalf - PostSize * 0.5f, zf) },
            new[] { new Vector2(EntranceHalf + PostSize * 0.5f, zf), new Vector2(xw, zf) },
            new[] { new Vector2(xw, zf), new Vector2(xw, backZ) },
            new[] { new Vector2(xw, backZ), new Vector2(xr, backZ) },
        };
        var wall = new MeshBuilder(); var stone = new MeshBuilder(); var metal = new MeshBuilder(); var glow = new MeshBuilder(); var pool = new MeshBuilder();
        var posts = new List<Post>();
        Vector2 centre = new Vector2(0f, (backZ + zf) * 0.5f);

        foreach (Vector2[] run in runs)
        {
            Vector2 from = run[0], to = run[1];
            float len = Vector2.Distance(from, to);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / MaxPostGap));
            var spots = new List<Vector2>();
            for (int i = 0; i <= n; i++) spots.Add(Vector2.Lerp(from, to, i / (float)n));
            foreach (Vector2 s in spots)
                if (!posts.Any(p => (p.p - s).sqrMagnitude < 0.01f)) posts.Add(new Post { p = s });
            for (int i = 0; i < n; i++) AddWallSegment(wall, stone, spots[i], spots[i + 1]);
        }

        foreach (Post p in posts)
        {
            bool sideWall = Mathf.Abs(Mathf.Abs(p.p.x) - xw) < 0.01f;
            bool corner = sideWall && (Mathf.Abs(p.p.y - backZ) < 0.01f || Mathf.Abs(p.p.y - zf) < 0.01f);
            if (sideWall && !corner) p.lamp = new Vector2(-Mathf.Sign(p.p.x), 0f);
            else p.lamp = new Vector2(0f, p.p.y < centre.y ? 1f : -1f);
            AddPost(wall, stone, metal, glow, pool, p);
        }

        GameObject b = MakeChild(root, "TG_Boundary", Vector3.zero, null, null, flags);
        MakeChild(b, "TG_BoundaryWalls", Vector3.zero, SaveMesh(wall.ToMesh(true), "TG_BoundaryWalls_" + tag, flags), wallMat, flags);
        MakeChild(b, "TG_BoundaryStones", Vector3.zero, SaveMesh(stone.ToMesh(true), "TG_BoundaryStones_" + tag, flags), stoneMat, flags);
        MakeChild(b, "TG_LampMetal", Vector3.zero, SaveMesh(metal.ToMesh(false), "TG_LampMetal_" + tag, flags), metalMat, flags);
        MakeChild(b, "TG_LampGlow", Vector3.zero, SaveMesh(glow.ToMesh(false), "TG_LampGlow_" + tag, flags), a.lampGlow, flags);
        MakeChild(b, "TG_LampLightOnFloor", Vector3.zero, SaveMesh(pool.ToMesh(false), "TG_LampLightOnFloor_" + tag, flags), a.lampPool, flags);
        if (flags == HideFlags.None) Log("  boundary: " + runs.Count + " wall runs, " + posts.Count + " posts with lamps");
    }

    static void AddWallSegment(MeshBuilder wall, MeshBuilder stone, Vector2 p0, Vector2 p1)
    {
        bool alongX = Mathf.Abs(p1.x - p0.x) > Mathf.Abs(p1.y - p0.y);
        float h = PostSize * 0.5f;
        float a0 = alongX ? Mathf.Min(p0.x, p1.x) + h : Mathf.Min(p0.y, p1.y) + h;
        float a1 = alongX ? Mathf.Max(p0.x, p1.x) - h : Mathf.Max(p0.y, p1.y) - h;
        if (a1 - a0 < 0.05f) return;
        float c = alongX ? p0.y : p0.x;
        int panels = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / PanelLength));
        float plinthH = 0.18f, cope = 0.15f;
        // carved body: panels on both long faces, a thin border slice on the ends
        Func<int, float, float, Rect> body = (face, w, hgt) =>
        {
            bool longFace = alongX ? (face == 2 || face == 3) : (face == 4 || face == 5);
            return longFace ? new Rect(0f, 0f, panels, 1f) : new Rect(0f, 0f, 0.03f, 1f);
        };
        wall.Box(Span(alongX, a0, a1, c, WallThick, plinthH, WallHeight), body, false, false);
        stone.Box(Span(alongX, a0, a1, c, WallThick + 0.18f, -0.05f, plinthH), StoneWorld, true, false);
        stone.Box(Span(alongX, a0, a1, c, WallThick + 0.18f, WallHeight, WallHeight + cope), StoneWorld, true, true);
    }

    static void AddPost(MeshBuilder wall, MeshBuilder stone, MeshBuilder metal, MeshBuilder glow, MeshBuilder pool, Post p)
    {
        Vector2 c = p.p;
        stone.Box(Square(c, PostSize + 0.16f, -0.05f, 0.24f), StoneWorld, true, false);
        wall.Box(Square(c, PostSize, 0.24f, PostHeight), (face, w, hgt) => new Rect(0f, 0f, 0.5f, 1f), false, false);
        stone.Box(Square(c, PostSize + 0.22f, PostHeight, PostHeight + 0.16f), StoneWorld, true, true);
        stone.Box(Square(c, PostSize * 0.75f, PostHeight + 0.16f, PostHeight + 0.34f), StoneWorld, true, false);

        // lamp on the inner face
        Vector3 d = new Vector3(p.lamp.x, 0f, p.lamp.y);
        Vector3 fc = new Vector3(c.x, LampHeight, c.y) + d * (PostSize * 0.5f);
        metal.Box(Oriented(fc + d * 0.02f, d, 0.04f, 0.26f, 0.46f), NoUV, true, true);         // back plate
        metal.Box(Oriented(fc + d * 0.07f + Vector3.up * 0.12f, d, 0.1f, 0.05f, 0.05f), NoUV, true, true);  // arm
        glow.Box(Oriented(fc + d * 0.17f, d, 0.2f, 0.2f, 0.3f), NoUV, true, true);              // glowing lantern
        metal.Box(Oriented(fc + d * 0.17f + Vector3.up * 0.175f, d, 0.27f, 0.27f, 0.05f), NoUV, true, true); // roof
        metal.Box(Oriented(fc + d * 0.17f - Vector3.up * 0.17f, d, 0.23f, 0.23f, 0.04f), NoUV, true, true);  // base

        // soft warm light on the floor in front of the lamp
        Vector3 pc = new Vector3(c.x, 0.015f, c.y) + d * (PostSize * 0.5f + 1.1f);
        pool.FlatQuad(pc, 1.9f, new Color(1f, 0.62f, 0.28f, 0.45f));
    }

    // box helpers -> (min, max)
    static Bounds Span(bool alongX, float a0, float a1, float c, float thick, float y0, float y1)
    {
        Bounds b = new Bounds();
        if (alongX) b.SetMinMax(new Vector3(a0, y0, c - thick * 0.5f), new Vector3(a1, y1, c + thick * 0.5f));
        else b.SetMinMax(new Vector3(c - thick * 0.5f, y0, a0), new Vector3(c + thick * 0.5f, y1, a1));
        return b;
    }
    static Bounds Square(Vector2 c, float size, float y0, float y1)
    {
        Bounds b = new Bounds();
        b.SetMinMax(new Vector3(c.x - size * 0.5f, y0, c.y - size * 0.5f), new Vector3(c.x + size * 0.5f, y1, c.y + size * 0.5f));
        return b;
    }
    // box with size 'along' in direction d (an x or z axis), 'across' sideways and 'height' up
    static Bounds Oriented(Vector3 centre, Vector3 d, float along, float across, float height)
    {
        bool x = Mathf.Abs(d.x) > 0.5f;
        return new Bounds(centre, x ? new Vector3(along, height, across) : new Vector3(across, height, along));
    }
    // floor stone texture at real size; each face starts somewhere else in the texture so the stones do not repeat
    static int stoneVary;
    static Rect StoneWorld(int face, float w, float h)
    {
        stoneVary = (stoneVary + 7) % 13;
        return new Rect(stoneVary * 0.0769f, (stoneVary % 4) * 0.25f + 0.05f, w / TileWorldSize, h / TileWorldSize);
    }
    static Rect NoUV(int face, float w, float h) { return new Rect(0.4f, 0.4f, 0.1f, 0.1f); }

    class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> col = new List<Color>();
        public readonly List<int> t = new List<int>();

        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect r, Color colour)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(normal); col.Add(colour); }
            uv.Add(new Vector2(r.xMin, r.yMin)); uv.Add(new Vector2(r.xMin, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMin));
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        // faces: 0 top, 1 bottom, 2 +z, 3 -z, 4 -x, 5 +x. uvRect(face, faceWidth, faceHeight)
        public void Box(Bounds bb, Func<int, float, float, Rect> uvRect, bool top, bool bottom)
        {
            Vector3 mn = bb.min, mx = bb.max;
            float x0 = mn.x, y0 = mn.y, z0 = mn.z, x1 = mx.x, y1 = mx.y, z1 = mx.z;
            float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
            Color w = Color.white;
            if (top) Face(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up, uvRect(0, dx, dz), w);
            if (bottom) Face(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), Vector3.down, uvRect(1, dx, dz), w);
            Face(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward, uvRect(2, dx, dy), w);
            Face(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back, uvRect(3, dx, dy), w);
            Face(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left, uvRect(4, dz, dy), w);
            Face(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, uvRect(5, dz, dy), w);
        }

        // flat square on the floor, facing up, uv 0..1, with a vertex colour (for the lamp light)
        public void FlatQuad(Vector3 c, float half, Color colour)
        {
            Face(c + new Vector3(-half, 0, -half), c + new Vector3(-half, 0, half), c + new Vector3(half, 0, half), c + new Vector3(half, 0, -half),
                 Vector3.up, new Rect(0f, 0f, 1f, 1f), colour);
        }

        public Mesh ToMesh(bool tangents)
        {
            Mesh m = new Mesh();
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(t, 0);
            if (tangents) m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }

    // ------------------------------------------------------------------ floor meshes

    static Mesh SaveMesh(Mesh m, string name, HideFlags flags)
    {
        m.name = name;
        if (flags != HideFlags.None) { m.hideFlags = HideFlags.HideAndDontSave; return m; }   // preview only
        string path = OutDir + "/" + name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) { EditorUtility.CopySerialized(m, existing); existing.name = name; EditorUtility.SetDirty(existing); return existing; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // stone slab: top face at y = 0, sides down to -thick. UVs in world metres / TileWorldSize.
    static Mesh MakeSlabMesh(float x0, float x1, float z0, float z1, float thick)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float yb = -thick;
        Func<float, float> U = s => (s + TileWorldSize * 0.125f) / TileWorldSize;   // a stone (not a joint) in the middle
        Quad(v, n, uv, t, new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), Vector3.up,
             new Vector2(U(x0), U(z0)), new Vector2(U(x0), U(z1)), new Vector2(U(x1), U(z1)), new Vector2(U(x1), U(z0)));
        Quad(v, n, uv, t, new Vector3(x1, yb, z1), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), new Vector3(x0, yb, z1), Vector3.forward,
             new Vector2(U(x1), U(yb)), new Vector2(U(x1), U(0)), new Vector2(U(x0), U(0)), new Vector2(U(x0), U(yb)));
        Quad(v, n, uv, t, new Vector3(x0, yb, z0), new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, yb, z0), Vector3.back,
             new Vector2(U(x0), U(yb)), new Vector2(U(x0), U(0)), new Vector2(U(x1), U(0)), new Vector2(U(x1), U(yb)));
        Quad(v, n, uv, t, new Vector3(x0, yb, z1), new Vector3(x0, 0, z1), new Vector3(x0, 0, z0), new Vector3(x0, yb, z0), Vector3.left,
             new Vector2(U(z1), U(yb)), new Vector2(U(z1), U(0)), new Vector2(U(z0), U(0)), new Vector2(U(z0), U(yb)));
        Quad(v, n, uv, t, new Vector3(x1, yb, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x1, yb, z1), Vector3.right,
             new Vector2(U(z0), U(yb)), new Vector2(U(z0), U(0)), new Vector2(U(z1), U(0)), new Vector2(U(z1), U(yb)));
        Mesh m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    // a, b, c, d go clockwise when looked at from the side the face shows
    static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
                     Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
        uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    static Mesh MakeSunQuad(float size)
    {
        float r = size * 0.5f;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Quad(v, n, uv, t, new Vector3(-r, 0, -r), new Vector3(-r, 0, r), new Vector3(r, 0, r), new Vector3(r, 0, -r), Vector3.up,
             new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
        Mesh m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    // soft dark band on the floor around the parts that stand on it: a grid whose vertex alpha fades with the
    // distance to the nearest part outline (black, so it only darkens)
    static Mesh MakeShadowMesh(List<Rect> parts, float y, float width, float strength)
    {
        Rect all = parts[0];
        foreach (Rect p in parts) all = Rect.MinMaxRect(Mathf.Min(all.xMin, p.xMin), Mathf.Min(all.yMin, p.yMin), Mathf.Max(all.xMax, p.xMax), Mathf.Max(all.yMax, p.yMax));
        const float cell = 0.2f;
        float x0 = all.xMin - width, z0 = all.yMin - width;
        int nx = Mathf.CeilToInt((all.width + 2f * width) / cell) + 1, nz = Mathf.CeilToInt((all.height + 2f * width) / cell) + 1;
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var nn = new List<Vector3>();
        var alpha = new float[nx * nz];
        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = x0 + ix * cell, z = z0 + iz * cell;
                float d = float.MaxValue;
                foreach (Rect p in parts)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(p.xMin - x, x - p.xMax));
                    float dz = Mathf.Max(0f, Mathf.Max(p.yMin - z, z - p.yMax));
                    d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dz * dz));
                }
                float k = 1f - Mathf.Clamp01(d / width);
                float a = strength * k * k;
                alpha[iz * nx + ix] = a;
                v.Add(new Vector3(x, y, z)); c.Add(new Color(0, 0, 0, a)); nn.Add(Vector3.up);
            }
        for (int iz = 0; iz < nz - 1; iz++)
            for (int ix = 0; ix < nx - 1; ix++)
            {
                int i00 = iz * nx + ix, i10 = i00 + 1, i01 = i00 + nx, i11 = i01 + 1;
                if (alpha[i00] + alpha[i10] + alpha[i01] + alpha[i11] < 0.004f) continue;   // nothing to darken here
                t.Add(i00); t.Add(i01); t.Add(i11);
                t.Add(i00); t.Add(i11); t.Add(i10);
            }
        Mesh m = new Mesh();
        m.SetVertices(v); m.SetColors(c); m.SetNormals(nn); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // stone block (sides + top) from yBottom to yTop over rect r; each side shows one stone of the floor texture
    static Mesh MakeBlockMesh(Rect r, float yBottom, float yTop)
    {
        var mb = new MeshBuilder();
        Bounds b = new Bounds();
        b.SetMinMax(new Vector3(r.xMin, yBottom, r.yMin), new Vector3(r.xMax, yTop, r.yMax));
        mb.Box(b, (face, w, h) => new Rect(0.03f, 0.06f, 0.19f, 0.13f), true, false);
        return mb.ToMesh(true);
    }

    // ------------------------------------------------------------------ textures + materials

    static GroundAssets MakeAssets(bool makeTextures)
    {
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder(Root.TrimEnd('/'), "TempleGround");
        string albedoPath = OutDir + "/TG_StoneTiles.png", normalPath = OutDir + "/TG_StoneTiles_Normal.png", sunPath = OutDir + "/TG_SunInFloor.png";
        string panelPath = OutDir + "/TG_WallPanel.png", panelNormalPath = OutDir + "/TG_WallPanel_Normal.png", poolPath = OutDir + "/TG_LampLight.png";

        if (makeTextures || AssetDatabase.LoadAssetAtPath<Texture2D>(panelPath) == null)
        {
            Color[] albedo, normal;
            MakeTileTextures(TileTex, out albedo, out normal);
            WritePng(albedoPath, albedo, TileTex, TileTex);
            WritePng(normalPath, normal, TileTex, TileTex);
            WritePng(sunPath, MakeSunTexture(SunTex), SunTex, SunTex);
            MakePanelTextures(PanelW, PanelH, out albedo, out normal);
            WritePng(panelPath, albedo, PanelW, PanelH);
            WritePng(panelNormalPath, normal, PanelW, PanelH);
            WritePng(poolPath, MakeGlowTexture(128), 128, 128);
            SetupImporter(albedoPath, false, false, true);
            SetupImporter(normalPath, true, false, true);
            SetupImporter(sunPath, false, true, false);
            SetupImporter(panelPath, false, false, true);
            SetupImporter(panelNormalPath, true, false, true);
            SetupImporter(poolPath, false, true, false);
        }
        Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        Texture2D sunTex = AssetDatabase.LoadAssetAtPath<Texture2D>(sunPath);
        Texture2D panelTex = AssetDatabase.LoadAssetAtPath<Texture2D>(panelPath);
        Texture2D panelNormalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(panelNormalPath);
        Texture2D poolTex = AssetDatabase.LoadAssetAtPath<Texture2D>(poolPath);

        var a = new GroundAssets();
        Shader standard = Shader.Find("Standard");

        a.floor = LoadOrMakeMaterial(OutDir + "/TG_StoneFloor.mat", standard);
        SetStandardStone(a.floor, albedoTex, normalTex, FloorTint, 0.18f);

        a.sun = LoadOrMakeMaterial(OutDir + "/TG_SunInFloor.mat", standard);
        a.sun.SetFloat("_Mode", 1f);
        a.sun.SetOverrideTag("RenderType", "TransparentCutout");
        a.sun.SetInt("_SrcBlend", (int)BlendMode.One);
        a.sun.SetInt("_DstBlend", (int)BlendMode.Zero);
        a.sun.SetInt("_ZWrite", 1);
        a.sun.EnableKeyword("_ALPHATEST_ON");
        a.sun.DisableKeyword("_ALPHABLEND_ON");
        a.sun.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        a.sun.renderQueue = (int)RenderQueue.AlphaTest;
        a.sun.SetFloat("_Cutoff", 0.5f);
        a.sun.SetTexture("_MainTex", sunTex);
        a.sun.SetColor("_Color", Color.white);
        a.sun.SetFloat("_Metallic", 0f);
        a.sun.SetFloat("_Glossiness", 0.5f);
        a.sun.SetFloat("_GlossyReflections", 0f);
        a.sun.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        SetEmission(a.sun, new Color(0.45f, 0.30f, 0.08f), sunTex);
        EditorUtility.SetDirty(a.sun);

        // Level 3: same look, but lit by Level 1's sun and sky colours set on the material
        Shader fixedLight = Shader.Find("TempleGround/Stone Fixed Light");
        if (fixedLight == null) throw new Exception("shader TempleGround/Stone Fixed Light not found (TempleGround/TG_StoneFixedLight.shader)");
        a.floorL1 = LoadOrMakeMaterial(OutDir + "/TG_StoneFloor_Level1Light.mat", fixedLight);
        SetFixedLight(a.floorL1, albedoTex, normalTex, FloorTint);
        a.sunL1 = LoadOrMakeMaterial(OutDir + "/TG_SunInFloor_Level1Light.mat", fixedLight);
        SetFixedLight(a.sunL1, sunTex, null, Color.white);
        a.sunL1.SetFloat("_AlphaTest", 1f);
        a.sunL1.EnableKeyword("_ALPHATEST_ON");
        a.sunL1.SetFloat("_Cutoff", 0.5f);
        a.sunL1.renderQueue = (int)RenderQueue.AlphaTest;
        a.sunL1.SetOverrideTag("RenderType", "TransparentCutout");
        a.sunL1.SetTexture("_EmissionMap", sunTex);
        a.sunL1.SetColor("_EmissionColor", new Color(0.45f, 0.30f, 0.08f));
        a.sunL1.SetFloat("_Sheen", 0.3f);
        EditorUtility.SetDirty(a.sunL1);

        Shader sh = Shader.Find("Mobile/Particles/Alpha Blended");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        a.shadow = LoadOrMakeMaterial(OutDir + "/TG_TempleShadow.mat", sh);
        a.shadow.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(a.shadow);

        // boundary wall (Level 1, 2)
        a.wall = LoadOrMakeMaterial(OutDir + "/TG_BoundaryWall.mat", standard);
        SetStandardStone(a.wall, panelTex, panelNormalTex, WallTint, 0.15f);

        a.lampMetal = LoadOrMakeMaterial(OutDir + "/TG_LampMetal.mat", standard);
        a.lampMetal.SetColor("_Color", new Color(0.26f, 0.17f, 0.09f));
        a.lampMetal.SetFloat("_Metallic", 0.2f);
        a.lampMetal.SetFloat("_Glossiness", 0.45f);
        a.lampMetal.SetFloat("_GlossyReflections", 0f);
        a.lampMetal.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        SetEmission(a.lampMetal, new Color(0.06f, 0.035f, 0.01f), null);
        EditorUtility.SetDirty(a.lampMetal);

        a.lampGlow = LoadOrMakeMaterial(OutDir + "/TG_LampGlow.mat", standard);
        a.lampGlow.SetColor("_Color", new Color(1f, 0.8f, 0.5f));
        a.lampGlow.SetFloat("_Metallic", 0f);
        a.lampGlow.SetFloat("_Glossiness", 0.6f);
        a.lampGlow.SetFloat("_GlossyReflections", 0f);
        a.lampGlow.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        SetEmission(a.lampGlow, new Color(1f, 0.68f, 0.3f), null);
        EditorUtility.SetDirty(a.lampGlow);

        // boundary with Level 1 light (for Level 3)
        a.wallL1 = LoadOrMakeMaterial(OutDir + "/TG_BoundaryWall_Level1Light.mat", fixedLight);
        SetFixedLight(a.wallL1, panelTex, panelNormalTex, WallTint);
        a.lampMetalL1 = LoadOrMakeMaterial(OutDir + "/TG_LampMetal_Level1Light.mat", fixedLight);
        SetFixedLight(a.lampMetalL1, null, null, new Color(0.26f, 0.17f, 0.09f));
        a.lampMetalL1.SetTexture("_EmissionMap", null);
        a.lampMetalL1.SetColor("_EmissionColor", new Color(0.06f, 0.035f, 0.01f));
        a.lampMetalL1.SetFloat("_Sheen", 0.12f);
        EditorUtility.SetDirty(a.lampMetalL1);

        Shader add = Shader.Find("Mobile/Particles/Additive");
        if (add == null) add = Shader.Find("Legacy Shaders/Particles/Additive");
        a.lampPool = LoadOrMakeMaterial(OutDir + "/TG_LampLightOnFloor.mat", add);
        a.lampPool.SetTexture("_MainTex", poolTex);
        a.lampPool.renderQueue = (int)RenderQueue.Transparent + 1;
        EditorUtility.SetDirty(a.lampPool);

        a.sunQuad = SaveMesh(MakeSunQuad(SunDiameter), "TG_SunQuad", HideFlags.None);
        AssetDatabase.SaveAssets();
        Log("assets ready in " + OutDir + "  (shadow shader: " + sh.name + ", lamp light shader: " + add.name + ")");
        return a;
    }

    static void SetStandardStone(Material m, Texture albedo, Texture normal, Color tint, float smooth)
    {
        m.SetTexture("_MainTex", albedo);
        m.SetColor("_Color", tint);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_GlossyReflections", 0f);
        m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        SetEmission(m, Color.black, null);
        EditorUtility.SetDirty(m);
    }

    static void SetFixedLight(Material m, Texture albedo, Texture normal, Color tint)
    {
        m.SetTexture("_MainTex", albedo);
        m.SetColor("_Color", tint);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.SetVector("_SunDirection", L1SunDir.normalized);
        m.SetColor("_SunColor", L1SunColor);
        m.SetColor("_SkyColor", L1Sky);
        m.SetColor("_HorizonColor", L1Horizon);
        m.SetColor("_GroundColor", L1Ground);
        m.SetFloat("_Diffuse", 0.78f);
        m.SetFloat("_Sheen", 0.2f);
        m.SetColor("_EmissionColor", Color.black);
        EditorUtility.SetDirty(m);
    }

    static void SetEmission(Material m, Color c, Texture tex)
    {
        m.SetColor("_EmissionColor", c);
        m.SetTexture("_EmissionMap", tex);
        if (c.maxColorComponent > 0.001f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;   // does not change baked lighting
    }

    static Material LoadOrMakeMaterial(string path, Shader shader)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    static void WritePng(string path, Color[] px, int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void SetupImporter(string path, bool normalMap, bool alpha, bool repeat)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normalMap) ti.sRGBTexture = true;
        ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        bool cutout = path.EndsWith("TG_SunInFloor.png");
        ti.mipMapsPreserveCoverage = cutout;
        if (cutout) ti.alphaTestReferenceValue = 0.5f;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = repeat ? 8 : 2;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
    }

    // ---- noise helpers (all tile seamlessly) ----
    static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
    static int Wrap(int a, int p) { int r = a % p; return r < 0 ? r + p : r; }
    static float Noise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        int ax = Wrap(x0, period), bx = Wrap(x0 + 1, period), ay = Wrap(y0, period), by = Wrap(y0 + 1, period);
        return Mathf.Lerp(Mathf.Lerp(Hash01(ax, ay, seed), Hash01(bx, ay, seed), fx),
                          Mathf.Lerp(Hash01(ax, by, seed), Hash01(bx, by, seed), fx), fy);
    }
    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * Noise(u * period, v * period, period, seed + o * 101);
            norm += amp; amp *= 0.5f; period *= 2;
        }
        return sum / norm;
    }

    static Color[] NormalsFromHeight(float[] h, int w, int hh, float strength, bool wrapY)
    {
        var normal = new Color[w * hh];
        for (int y = 0; y < hh; y++)
            for (int x = 0; x < w; x++)
            {
                int yd = wrapY ? Wrap(y - 1, hh) : Mathf.Max(0, y - 1), yu = wrapY ? Wrap(y + 1, hh) : Mathf.Min(hh - 1, y + 1);
                float hl = h[y * w + Wrap(x - 1, w)], hr = h[y * w + Wrap(x + 1, w)];
                float hd = h[yd * w + x], hu = h[yu * w + x];
                Vector3 nn = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normal[y * w + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
            }
        return normal;
    }

    // 4 x 4 big sandstone slabs with uneven joints, colour clouds, grain and dirt; plus a matching normal map
    static void MakeTileTextures(int n, out Color[] albedo, out Color[] normal)
    {
        const int perSide = 4;
        int tilePx = n / perSide;
        float[] h = new float[n * n];
        albedo = new Color[n * n];
        Color stoneA = new Color(0.80f, 0.55f, 0.34f), stoneB = new Color(0.92f, 0.70f, 0.47f);
        Color joint = new Color(0.33f, 0.22f, 0.14f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                int tx = x / tilePx, ty = y / tilePx;
                float lx = x % tilePx + 0.5f, ly = y % tilePx + 0.5f;
                float edge = Mathf.Min(Mathf.Min(lx, tilePx - lx), Mathf.Min(ly, tilePx - ly));
                float jw = 3f + 4.5f * Fbm(u, v, 16, 3, 7);                // uneven, chipped joints
                float rnd = Hash01(tx, ty, 3);
                float big = Fbm(u, v, 4, 3, 21 + (tx * perSide + ty) * 5);    // colour clouds, different per stone
                float fine = Fbm(u, v, 64, 3, 50);                            // sand grain
                float stain = Fbm(u, v, 3, 4, 90);                            // dirt patches over several stones
                Color c = Color.Lerp(stoneA, stoneB, 0.1f + 0.8f * rnd);
                c *= 0.86f + 0.28f * big;
                c *= 0.90f + 0.20f * fine;
                c *= Mathf.Lerp(1f, 0.80f, Mathf.Clamp01((stain - 0.55f) * 3f));
                float bevel = Mathf.Clamp01((edge - jw) / 9f);
                bevel = bevel * bevel * (3f - 2f * bevel);
                float hh;
                if (edge < jw) { c = joint * (0.85f + 0.3f * fine); hh = 0f; }
                else { c *= Mathf.Lerp(0.70f, 1f, bevel); hh = 0.35f + 0.65f * bevel + 0.10f * (fine - 0.5f) + 0.08f * (big - 0.5f); }
                c.a = 1f;
                albedo[y * n + x] = c;
                h[y * n + x] = hh;
            }
        normal = NormalsFromHeight(h, n, n, 5f, true);
    }

    // carved wall panel: two square sub-panels side by side, each with a raised border, an inner frame line and
    // nested diamonds with a round boss (like the reference picture). Tiles left-right.
    static void MakePanelTextures(int w, int h, out Color[] albedo, out Color[] normal)
    {
        int sub = w / 2;                       // 512 x 512 sub-panel
        float[] hm = new float[w * h];
        const float border = 30f, frameIn = 44f, frameW = 9f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x % sub + 0.5f, py = y + 0.5f;
                float e = Mathf.Min(Mathf.Min(px, sub - px), Mathf.Min(py, h - py));
                float hv;
                if (e < border) hv = 1f;
                else if (e < frameIn) hv = 0.42f;
                else if (e < frameIn + frameW) hv = 0.85f;
                else
                {
                    hv = 0.42f;
                    float d = (Mathf.Abs(px - sub * 0.5f) + Mathf.Abs(py - h * 0.5f)) / (sub * 0.5f - 70f);   // 1 = big diamond edge
                    float s = sub * 0.5f - 70f;
                    if (Mathf.Abs(d - 1f) * s < 10f) hv = 0.95f;                 // big diamond
                    else if (Mathf.Abs(d - 0.66f) * s < 8f) hv = 0.9f;           // inner diamond
                    else if (d < 0.66f) hv = 0.6f;                                // raised field inside it
                    if (d < 0.3f) hv = Mathf.Lerp(1f, 0.75f, d / 0.3f);           // round-ish boss in the middle
                }
                hm[y * w + x] = hv;
            }
        hm = Blur(Blur(hm, w, h, 2), w, h, 2);    // soft carved edges

        albedo = new Color[w * h];
        Color sandA = new Color(0.84f, 0.60f, 0.38f), sandB = new Color(0.93f, 0.72f, 0.48f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float big = Fbm(u, v, 4, 3, 300), fine = Fbm(u, v, 64, 3, 310), stain = Fbm(u, v, 3, 3, 320);
                Color c = Color.Lerp(sandA, sandB, big);
                c *= 0.9f + 0.2f * fine;
                c *= Mathf.Lerp(1f, 0.85f, Mathf.Clamp01((stain - 0.55f) * 3f));
                float hv = hm[y * w + x];
                c *= Mathf.Lerp(0.72f, 1.04f, Mathf.InverseLerp(0.42f, 1f, hv));   // recesses darker
                c.a = 1f;
                albedo[y * w + x] = c;
            }
        normal = NormalsFromHeight(hm, w, h, 6f, false);
    }

    static float[] Blur(float[] src, int w, int h, int r)
    {
        var tmp = new float[w * h]; var dst = new float[w * h];
        float k = 1f / (2 * r + 1);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int i = -r; i <= r; i++) s += src[y * w + Wrap(x + i, w)];
                tmp[y * w + x] = s * k;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int i = -r; i <= r; i++) s += tmp[Mathf.Clamp(y + i, 0, h - 1) * w + x];
                dst[y * w + x] = s * k;
            }
        return dst;
    }

    // round soft spot (white, alpha fades out) for the lamp light on the floor
    static Color[] MakeGlowTexture(int n)
    {
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = 1f - r; a = a * a * (3f - 2f * a); a *= a;
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        return px;
    }

    // golden sun for the floor: centre disc, 16 long/short rays, two rings (transparent elsewhere)
    static Color[] MakeSunTexture(int n)
    {
        Color[] px = new Color[n * n];
        Color light = new Color(1f, 0.83f, 0.42f), dark = new Color(0.66f, 0.40f, 0.12f);
        const int ss = 3;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int cov = 0; float shadeSum = 0f;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        float fx = (x + (sx + 0.5f) / ss) / n * 2f - 1f;
                        float fy = (y + (sy + 0.5f) / ss) / n * 2f - 1f;
                        float s;
                        if (SunShape(fx, fy, out s)) { cov++; shadeSum += s; }
                    }
                float shade = cov > 0 ? shadeSum / cov : 0.6f;
                Color c = Color.Lerp(dark, light, shade);
                c.a = cov / (float)(ss * ss);
                px[y * n + x] = c;
            }
        return px;
    }

    static bool SunShape(float x, float y, out float shade)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        shade = 0.6f;
        if (Mathf.Abs(d - 0.935f) < 0.035f) { shade = 1f - Mathf.Abs(d - 0.935f) / 0.035f * 0.55f; return true; }   // outer ring
        if (Mathf.Abs(d - 0.835f) < 0.013f) { shade = 0.5f; return true; }                                           // thin inner ring
        if (d < 0.25f)
        {
            if (d > 0.215f) { shade = 0.3f; return true; }       // dark rim of the centre disc
            shade = 1f - d * 1.6f; return true;                 // bright dome
        }
        const int rays = 16;
        float ang = Mathf.Atan2(y, x);
        float k = (ang / (2f * Mathf.PI) + 1f) * rays;
        int idx = Mathf.RoundToInt(k);
        float side = k - idx;
        bool longRay = (idx % 2) == 0;
        float r0 = 0.25f, r1 = longRay ? 0.78f : 0.6f;
        if (d >= r0 && d <= r1)
        {
            float t = (d - r0) / (r1 - r0);
            float halfW = (longRay ? 0.42f : 0.34f) * (1f - t);
            if (Mathf.Abs(side) < halfW) { shade = side > 0f ? 0.95f - 0.25f * t : 0.5f - 0.15f * t; return true; }   // ridge: one face lit
        }
        return false;
    }

    // ------------------------------------------------------------------ preview pictures (active scene only)

    static void RenderPreviews(string tag, bool hideGround)
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform gate = FindGate(scene);
        Vector3 c = gate != null ? gate.position : Vector3.zero;
        var hidden = new List<Renderer>();
        if (hideGround)
            foreach (GameObject g in scene.GetRootGameObjects())
                if (g.name == GroundName)
                    foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { r.enabled = false; hidden.Add(r); }

        var views = new[]
        {
            new View("player", new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x, 3.6f, c.z - 2f), 90f),
            new View("left",   new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x - 20f, 2.2f, c.z + 2f), 90f),
            new View("behind", new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x + 4f, 2.5f, 40f), 90f),
            new View("wide",   new Vector3(c.x + 17f, 10f, 34f), new Vector3(c.x, 2f, c.z + 6f), 70f),
            new View("closeL", new Vector3(c.x - 11f, 1.4f, 9f), new Vector3(c.x - 5.3f, 0.3f, 1f), 60f),
            new View("closeR", new Vector3(c.x + 11f, 1.4f, 9f), new Vector3(c.x + 4.6f, 0.3f, 1f), 60f),
        };
        try { RenderViews(views, tag, scene.name); }
        finally { foreach (Renderer r in hidden) if (r != null) r.enabled = true; }
    }

    // the boundary is only in Level 1 / 2: if the open scene has none, show it with a temporary (never saved) copy
    static void RenderBoundaryPreview(GroundAssets a)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject ground = scene.GetRootGameObjects().FirstOrDefault(g => g.name == GroundName);
        bool hasBoundary = ground != null && ground.transform.Find("TG_Boundary") != null;
        GameObject temp = null;
        var hidden = new List<Renderer>();
        try
        {
            if (!hasBoundary)
            {
                if (ground != null)
                    foreach (Renderer r in ground.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { r.enabled = false; hidden.Add(r); }
                temp = BuildGround(scene, new LevelPlan { path = scene.path, boundary = true, level1Light = false }, a, HideFlags.HideAndDontSave);
            }
            Transform gate = FindGate(scene);
            Vector3 c = gate != null ? gate.position : Vector3.zero;
            var views = new[]
            {
                new View("player", new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x, 3.0f, c.z - 2f), 100f),
                new View("left",   new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x - 20f, 1.5f, c.z + 4f), 90f),
                new View("behind", new Vector3(c.x, 4.85f, 10.94f), new Vector3(c.x + 3f, 1.5f, 40f), 90f),
                new View("wide",   new Vector3(c.x + 9f, 13f, 40f), new Vector3(c.x, 0f, c.z + 8f), 70f),
                new View("lamp",   new Vector3(c.x - 10f, 2.2f, 14f), new Vector3(c.x - 15.5f, 1.2f, 10f), 60f),
            };
            RenderViews(views, "boundary", scene.name + (hasBoundary ? "" : " + temporary boundary copy, never saved"));
        }
        finally
        {
            if (temp != null) UnityEngine.Object.DestroyImmediate(temp);
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        }
    }

    struct View
    {
        public string name; public Vector3 pos, look; public float fov;
        public View(string n, Vector3 p, Vector3 l, float f) { name = n; pos = p; look = l; fov = f; }
    }

    static void RenderViews(View[] views, string tag, string what)
    {
        const int W = 1280, H = 960;
        GameObject go = EditorUtility.CreateGameObjectWithHideFlags("TG_PreviewCam", HideFlags.HideAndDontSave);
        Camera cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000f;
        cam.allowHDR = false;
        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            foreach (View view in views)
            {
                go.transform.position = view.pos;
                go.transform.LookAt(view.look);
                cam.fieldOfView = view.fov;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                string file = "Temp/TG_" + tag + "_" + view.name + ".png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Log("picture " + file + "  (" + what + ")");
            }
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // ------------------------------------------------------------------ small helpers

    static string V(Vector3 v) { return "(" + v.x.ToString("0.00") + ", " + v.y.ToString("0.00") + ", " + v.z.ToString("0.00") + ")"; }

    static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}

using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Editor-only (nothing here runs in the game).
// Level 2, Hall of Odd and Even (Scene4_HallOfOddEven): golden lighting like the reference picture.
// It only ADDS one new root object "Scene4_HallGoldenLight" in Level2. Nothing that is already in the scene is changed
// (no existing light, material, ambient or lightmap is touched), so no other place in the level looks different.
//   - 1 golden light in front of the wheel (bright warm centre on the wheel)
//   - 1 warm light over the pedestal and 2 torch lights on the front pillars (Auto, so they stay cheap on Quest)
//   - warm torch light on the 2 front pillars, gold tint on the wheel, soft golden glow: halo behind the wheel, glow on the wheel face, glowing pedestal edges and top,
//     golden light pool on the floor, glow around the 2 torch flames
//   - everything else from the reference picture (Editor/Scene4HallImage3Dressing.cs): 2 small lamps beside the centre
//     arch, gold line on the centre door, stone tiles + gold strips + gold star on the floor, gold pedestal, gold wheel ring,
//     darker wooden side doors, hanging vines
// Running it again replaces the old Scene4_HallGoldenLight. To remove it: Tools/Level 2 Hall Of Odd Even/Remove Golden Light
// (or just delete / switch off Scene4_HallGoldenLight). Assets: secene 2/Scene4/HallGoldenLight.
public static class Scene4HallGoldenLightBuilder
{
    internal const string Dir = "Assets/_THE LOST TREASURE OF NUMBERS/secene 2/Scene4/HallGoldenLight";
    public const string RootName = "Scene4_HallGoldenLight";
    const string HallName = "Scene4_HallOfOddEven";
    public const string LogPath = "Temp/HGL_log.txt";

    // ---- measured in Level2 (world metres) ----
    internal const float FloorY = 0.96f;
    internal static readonly Vector3 Pedestal = new Vector3(-0.30f, 0f, -113.13f);     // centre of the round stepped pedestal
    internal static readonly Vector3 Wheel = new Vector3(-0.38f, 4.11f, -114.94f);     // centre of the ODD / EVEN wheel
    const float WheelFaceZ = -114.88f;                                         // just in front of the wheel disc (between the spokes)
    static readonly Vector3 TorchL = new Vector3(2.96f, 5.50f, -107.83f);     // flame "Level 2 Hall Torch Fire - Inner Left"
    static readonly Vector3 TorchR = new Vector3(-3.37f, 5.50f, -107.83f);    // flame "Level 2 Hall Torch Fire - Inner Right"

    // ---- look (all editable later on the materials / lights) ----
    static readonly Color Gold = new Color(1f, 0.78f, 0.36f);
    static readonly Color DeepGold = new Color(1f, 0.52f, 0.14f);
    internal static readonly Color Fire = new Color(1f, 0.50f, 0.16f);

    static StringBuilder log = new StringBuilder();
    internal static void Log(string s) { log.AppendLine(s); Debug.Log("[Hall Golden Light] " + s); }

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Level 2 Hall Of Odd Even/Add Golden Light")]
    public static void Build()
    {
        log.Length = 0;
        try
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Scene scene = SceneManager.GetActiveScene();
            GameObject hall = FindInScene(scene, HallName);
            if (hall == null) { Log("Open Level2 first (" + HallName + " not found in " + scene.name + ")."); return; }
            bool wasDirty = scene.isDirty;

            RemoveOld(scene);
            Assets a = MakeAssets();

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = hall.transform.position;

            // lights
            AddLight(root, "Light_WheelGold", new Vector3(Wheel.x, Wheel.y, -113.35f), new Color(1f, 0.64f, 0.24f), 3.0f, 3.4f, LightRenderMode.ForcePixel);
            AddLight(root, "Light_PedestalWarm", new Vector3(Pedestal.x, 3.25f, -111.5f), new Color(1f, 0.70f, 0.32f), 0.8f, 4.6f, LightRenderMode.Auto);
            AddLight(root, "Light_TorchLeft", TorchL + new Vector3(-0.35f, -0.1f, 0f), Fire, 2.0f, 2.8f, LightRenderMode.Auto);
            AddLight(root, "Light_TorchRight", TorchR + new Vector3(0.35f, -0.1f, 0f), Fire, 2.0f, 2.8f, LightRenderMode.Auto);

            // wheel
            Glow(root, "Wheel_HaloBehind", a.quad, a.wheelHalo, new Vector3(Wheel.x, Wheel.y, -115.25f), Quaternion.identity, new Vector3(5.6f, 5.6f, 1f));
            Glow(root, "Wheel_GoldTint", a.quad, a.wheelTint, new Vector3(Wheel.x, Wheel.y, -114.76f), Quaternion.identity, new Vector3(3.5f, 3.5f, 1f));
            Glow(root, "Wheel_FaceGlow", a.quad, a.wheelFace, new Vector3(Wheel.x, Wheel.y, WheelFaceZ), Quaternion.identity, new Vector3(2.9f, 2.9f, 1f));

            // pedestal (round, stepped): glowing edges + glowing top dish
            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Glow(root, "Pedestal_TopDish", a.quad, a.dish, new Vector3(Pedestal.x, 2.105f, Pedestal.z), flat, new Vector3(1.62f, 1.62f, 1f));
            Glow(root, "Pedestal_TopRim", a.ringTop, a.rim, new Vector3(Pedestal.x, 2.207f, Pedestal.z), Quaternion.identity, Vector3.one);
            Glow(root, "Pedestal_TopSide", a.bandTop, a.rim, new Vector3(Pedestal.x, 1.78f, Pedestal.z), Quaternion.identity, Vector3.one);
            Glow(root, "Pedestal_MidRim", a.ringMid, a.rim, new Vector3(Pedestal.x, 1.806f, Pedestal.z), Quaternion.identity, Vector3.one);
            Glow(root, "Pedestal_MidSide", a.bandMid, a.rim, new Vector3(Pedestal.x, 1.545f, Pedestal.z), Quaternion.identity, Vector3.one);
            Glow(root, "Pedestal_LowRim", a.ringLow, a.rim, new Vector3(Pedestal.x, 1.547f, Pedestal.z), Quaternion.identity, Vector3.one);
            Glow(root, "Pedestal_LowSide", a.bandLow, a.rimSoft, new Vector3(Pedestal.x, FloorY, Pedestal.z), Quaternion.identity, Vector3.one);

            // floor
            Glow(root, "Floor_GoldPool", a.quad, a.floorPool, new Vector3(Pedestal.x, FloorY + 0.003f, Pedestal.z), flat, new Vector3(6.6f, 12.0f, 1f));
            Glow(root, "Floor_RingAroundPedestal", a.ringFloor, a.floorRing, new Vector3(Pedestal.x, FloorY + 0.005f, Pedestal.z), Quaternion.identity, Vector3.one);

            // torches
            Glow(root, "TorchLeft_LightOnPillar", a.quad, a.torchWall, new Vector3(3.45f, 5.2f, -107.27f), Quaternion.identity, new Vector3(1.6f, 2.8f, 1f));
            Glow(root, "TorchRight_LightOnPillar", a.quad, a.torchWall, new Vector3(-3.92f, 5.2f, -107.27f), Quaternion.identity, new Vector3(1.6f, 2.8f, 1f));
            Glow(root, "TorchLeft_Halo", a.billboard, a.torchHalo, TorchL, Quaternion.identity, new Vector3(1.5f, 1.7f, 1f));
            Glow(root, "TorchLeft_Core", a.billboard, a.torchCore, TorchL, Quaternion.identity, new Vector3(0.55f, 0.65f, 1f));
            Glow(root, "TorchRight_Halo", a.billboard, a.torchHalo, TorchR, Quaternion.identity, new Vector3(1.5f, 1.7f, 1f));
            Glow(root, "TorchRight_Core", a.billboard, a.torchCore, TorchR, Quaternion.identity, new Vector3(0.55f, 0.65f, 1f));

            // the rest of the reference picture (image 3): lamps, gold lines, tiled floor, gold pedestal, vines ...
            Scene4HallImage3Dressing.Add(root, a, scene);

            Undo.RegisterCreatedObjectUndo(root, "Add Hall Golden Light");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) { EditorSceneManager.SaveScene(scene); Log("scene saved"); }
            else Log("scene had unsaved changes before, NOT saved - press Ctrl+S");
            Log("added " + RootName + " with " + root.transform.childCount + " parts at " + root.transform.position);
        }
        catch (System.Exception e) { Log("ERROR " + e); }
        finally { File.WriteAllText(LogPath, log.ToString()); }
    }

    [MenuItem("Tools/Level 2 Hall Of Odd Even/Remove Golden Light")]
    public static void Remove()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (RemoveOld(scene)) EditorSceneManager.MarkSceneDirty(scene);
    }

    [MenuItem("Tools/Level 2 Hall Of Odd Even/Render Before-After Pictures (Temp folder)")]
    public static void Preview()
    {
        log.Length = 0;
        try
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = FindInScene(scene, RootName);
            View[] views =
            {
                new View("image3", new Vector3(-0.40f, 3.74f, -102.3f), new Vector3(-0.38f, 4.6f, -114.9f), 64f),
                new View("far", new Vector3(-0.40f, 3.74f, -100.0f), new Vector3(-0.38f, 3.4f, -114.9f), 60f),
                new View("user", new Vector3(-0.40f, 4.60f, -101.2f), new Vector3(-0.38f, 4.0f, -114.9f), 60f),
                new View("mid", new Vector3(-0.40f, 3.74f, -104.5f), new Vector3(-0.38f, 3.1f, -114.9f), 62f),
                new View("close", new Vector3(-0.40f, 3.74f, -107.9f), new Vector3(-0.35f, 2.9f, -114.9f), 70f),
            };
            bool was = root != null && root.activeSelf;
            bool wasDirty = scene.isDirty;
            if (root != null) { root.SetActive(false); RenderViews(views, "before"); root.SetActive(true); RenderViews(views, "after"); root.SetActive(was); }
            else RenderViews(views, "now");
            if (!wasDirty && scene.isDirty) EditorSceneManager.SaveScene(scene);   // nothing really changed
        }
        catch (System.Exception e) { Log("ERROR " + e); }
        finally { File.AppendAllText(LogPath, log.ToString()); }
    }

    // ------------------------------------------------------------------ scene

    internal static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject g in scene.GetRootGameObjects()) if (g.name == name) return g;
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t.gameObject;
        return null;
    }

    static bool RemoveOld(Scene scene)
    {
        bool any = false;
        foreach (GameObject g in scene.GetRootGameObjects())
            if (g.name == RootName) { Undo.DestroyObjectImmediate(g); any = true; Log("removed old " + RootName); }
        return any;
    }

    internal static void AddLight(GameObject root, string name, Vector3 pos, Color c, float intensity, float range, LightRenderMode mode)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.lightmapBakeType = LightmapBakeType.Realtime;   // never baked: other places stay exactly as they are
        l.color = c; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = mode;
        l.bounceIntensity = 0f;
    }

    internal static GameObject Glow(GameObject root, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos; go.transform.rotation = rot; go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.allowOcclusionWhenDynamic = false;
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        return go;
    }

    // ------------------------------------------------------------------ assets

    internal class Assets
    {
        public Mesh quad, billboard, ringTop, ringMid, ringLow, ringFloor, bandTop, bandMid, bandLow;
        public Material wheelHalo, wheelTint, wheelFace, dish, rim, rimSoft, floorPool, floorRing, torchHalo, torchCore, torchWall;
    }

    static Assets MakeAssets()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_THE LOST TREASURE OF NUMBERS/secene 2/Scene4", "HallGoldenLight");
        AssetDatabase.ImportAsset(Dir + "/HallGlowAdditive.shader");
        AssetDatabase.ImportAsset(Dir + "/HallShadeMultiply.shader");
        Shader add = Shader.Find("HallGoldenLight/Additive Glow");
        Shader mul = Shader.Find("HallGoldenLight/Multiply Shade");
        if (add == null || mul == null) throw new System.Exception("HallGoldenLight shaders not found");

        Texture2D glow = MakeTexture("HG_Glow", 256, 256, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return Mathf.Exp(-3.2f * r * r) * (1f - Smooth(0.7f, 1f, r));
        });
        Texture2D pool = MakeTexture("HG_Pool", 256, 256, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return Mathf.Pow(1f - Smooth(0.35f, 1f, r), 1.6f);
        });
        Texture2D halo = MakeTexture("HG_HaloRing", 256, 256, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;      // ring of the wheel ends at r = 0.62
            float d = Mathf.Max(0f, r - 0.6f) / 0.17f;
            return Mathf.Exp(-d * d) * (1f - Smooth(0.85f, 1f, r));
        });
        Texture2D disc = MakeTexture("HG_SoftDisc", 256, 256, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;      // the wheel fills r < 0.985
            return 1f - Smooth(0.95f, 1f, r);
        });
        Texture2D ramp = MakeTexture("HG_Ramp", 4, 128, (u, v) => Mathf.Pow(v, 3f) * 0.8f + Smooth(0.86f, 1f, v) * 0.2f);
        Texture2D rampSoft = MakeTexture("HG_RampSoft", 4, 128, (u, v) => Mathf.Pow(v, 1.6f));
        Texture2D rect = MakeTexture("HG_SoftRect", 128, 128, (u, v) =>
            Smooth(0f, 0.25f, Mathf.Min(u, 1f - u)) * Smooth(0f, 0.25f, Mathf.Min(v, 1f - v)));

        var a = new Assets();
        a.quad = SaveMesh(Quad(false), "HG_Quad");
        a.billboard = SaveMesh(Quad(true), "HG_QuadFacingCamera");
        a.ringTop = SaveMesh(Ring(0.80f, 1.165f, true), "HG_Ring_PedestalTop");
        a.ringMid = SaveMesh(Ring(1.17f, 2.35f, true), "HG_Ring_PedestalMid");
        a.ringLow = SaveMesh(Ring(2.40f, 2.945f, true), "HG_Ring_PedestalLow");
        a.ringFloor = SaveMesh(Ring(2.99f, 4.2f, false), "HG_Ring_FloorAroundPedestal");
        a.bandTop = SaveMesh(Band(1.168f, 0.43f), "HG_Band_PedestalTop");
        a.bandMid = SaveMesh(Band(2.355f, 0.26f), "HG_Band_PedestalMid");
        a.bandLow = SaveMesh(Band(2.99f, 0.585f), "HG_Band_PedestalLow");

        a.wheelHalo = Mat("HG_WheelHaloBehind", add, halo, DeepGold, 0.75f);
        a.wheelTint = Mat("HG_WheelGoldTint", mul, disc, new Color(1f, 0.72f, 0.40f), 1f);
        a.wheelFace = Mat("HG_WheelFaceGlow", add, glow, new Color(1f, 0.66f, 0.26f), 0.9f);
        a.dish = Mat("HG_PedestalTopGlow", add, glow, new Color(1f, 0.78f, 0.38f), 0.55f);
        a.rim = Mat("HG_PedestalEdgeGlow", add, ramp, Gold, 0.5f);
        a.rimSoft = Mat("HG_PedestalBaseGlow", add, rampSoft, Gold, 0.3f);
        a.floorPool = Mat("HG_FloorGoldPool", add, pool, DeepGold, 0.55f);
        a.floorRing = Mat("HG_FloorGlowAroundPedestal", add, ramp, Gold, 0.6f);
        a.torchWall = Mat("HG_TorchLightOnPillar", add, glow, Fire, 0.45f);
        a.torchHalo = Mat("HG_TorchHalo", add, glow, Fire, 0.7f);
        a.torchHalo.EnableKeyword("_FACE_CAMERA"); a.torchHalo.SetFloat("_FaceCamera", 1f); a.torchHalo.SetFloat("_Pull", 0.3f);
        a.torchCore = Mat("HG_TorchCore", add, glow, new Color(1f, 0.80f, 0.45f), 0.8f);
        a.torchCore.EnableKeyword("_FACE_CAMERA"); a.torchCore.SetFloat("_FaceCamera", 1f); a.torchCore.SetFloat("_Pull", 0.35f);
        AssetDatabase.SaveAssets();
        return a;
    }

    internal static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

    internal static Texture2D MakeTexture(string name, int w, int h, System.Func<float, float, float> f)
    {
        string path = Dir + "/" + name + ".png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = Mathf.Clamp01(f((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color(1f, 1f, 1f, v);
            }
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.SingleChannel;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.singleChannelComponent = TextureImporterSingleChannelComponent.Alpha;
        s.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.SetTextureSettings(s);
        ti.sRGBTexture = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static Material Mat(string name, Shader shader, Texture tex, Color c, float strength)
    {
        string path = Dir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Color", c);
        if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", strength);
        if (m.HasProperty("_Strength")) m.SetFloat("_Strength", strength);
        if (m.HasProperty("_FaceCamera")) { m.SetFloat("_FaceCamera", 0f); m.DisableKeyword("_FACE_CAMERA"); }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static Mesh SaveMesh(Mesh m, string name)
    {
        string path = Dir + "/" + name + ".asset";
        m.name = name;
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); EditorUtility.SetDirty(old); return old; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh Quad(bool billboard)
    {
        var m = new Mesh();
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        if (billboard) m.bounds = new Bounds(Vector3.zero, Vector3.one);
        else m.RecalculateBounds();
        return m;
    }

    // flat ring in the XZ plane; uv.y = 1 at the bright edge (outer or inner)
    static Mesh Ring(float rIn, float rOut, bool brightOuter, int segs = 128)
    {
        var v = new Vector3[(segs + 1) * 2]; var uv = new Vector2[v.Length]; var n = new Vector3[v.Length]; var t = new int[segs * 6];
        for (int i = 0; i <= segs; i++)
        {
            float ang = i * Mathf.PI * 2f / segs, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            v[i * 2] = new Vector3(cs * rIn, 0, sn * rIn); v[i * 2 + 1] = new Vector3(cs * rOut, 0, sn * rOut);
            uv[i * 2] = new Vector2(i / (float)segs, brightOuter ? 0f : 1f); uv[i * 2 + 1] = new Vector2(i / (float)segs, brightOuter ? 1f : 0f);
            n[i * 2] = n[i * 2 + 1] = Vector3.up;
            if (i < segs) { int k = i * 6, b = i * 2; t[k] = b; t[k + 1] = b + 2; t[k + 2] = b + 1; t[k + 3] = b + 1; t[k + 4] = b + 2; t[k + 5] = b + 3; }
        }
        var m = new Mesh { vertices = v, uv = uv, normals = n, triangles = t }; m.RecalculateBounds(); return m;
    }

    // upright ring (side of a round step); uv.y = 0 at the bottom, 1 at the top (bright)
    static Mesh Band(float r, float height, int segs = 128)
    {
        var v = new Vector3[(segs + 1) * 2]; var uv = new Vector2[v.Length]; var n = new Vector3[v.Length]; var t = new int[segs * 6];
        for (int i = 0; i <= segs; i++)
        {
            float ang = i * Mathf.PI * 2f / segs, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            v[i * 2] = new Vector3(cs * r, 0, sn * r); v[i * 2 + 1] = new Vector3(cs * r, height, sn * r);
            uv[i * 2] = new Vector2(i / (float)segs, 0f); uv[i * 2 + 1] = new Vector2(i / (float)segs, 1f);
            n[i * 2] = n[i * 2 + 1] = new Vector3(cs, 0, sn);
            if (i < segs) { int k = i * 6, b = i * 2; t[k] = b; t[k + 1] = b + 1; t[k + 2] = b + 2; t[k + 3] = b + 1; t[k + 4] = b + 3; t[k + 5] = b + 2; }
        }
        var m = new Mesh { vertices = v, uv = uv, normals = n, triangles = t }; m.RecalculateBounds(); return m;
    }

    // ------------------------------------------------------------------ preview pictures

    struct View
    {
        public string name; public Vector3 pos, look; public float fov;
        public View(string n, Vector3 p, Vector3 l, float f) { name = n; pos = p; look = l; fov = f; }
    }

    static void RenderViews(View[] views, string tag)
    {
        const int W = 1280, H = 960;
        GameObject go = EditorUtility.CreateGameObjectWithHideFlags("HGL_PreviewCam", HideFlags.HideAndDontSave);
        Camera cam = go.AddComponent<Camera>();
        cam.enabled = false; cam.clearFlags = CameraClearFlags.Skybox; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000f; cam.allowHDR = false;
        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            foreach (View view in views)
            {
                go.transform.position = view.pos; go.transform.LookAt(view.look); cam.fieldOfView = view.fov;
                cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = null;
                string file = "Temp/HGL_" + view.name + "_" + tag + ".png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Log("picture " + file);
            }
        }
        finally
        {
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        }
    }
}

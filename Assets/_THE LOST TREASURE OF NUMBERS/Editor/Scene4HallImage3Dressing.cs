using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using B = Scene4HallGoldenLightBuilder;

// Editor-only (nothing here runs in the game). Part 2 of Scene4HallGoldenLightBuilder (menu Tools/Level 2 Hall Of Odd Even).
// Makes the Level 2 Hall of Odd and Even look like the reference picture (image 3). Everything is ADDED under
// Scene4_HallGoldenLight; nothing that is already in the scene is changed:
//   - 2 small wall lamps (bronze holder + fire + glow + light) on the pillars beside the centre arch
//   - a gold line down the centre door with 2 glowing points
//   - darker wooden look on the 2 side doors (warm shade in front of them)
//   - stone tiles on the hall floor, 2 gold strips along the floor, a gold 8-point star in front of the hall
//   - gold pedestal (gold tint over its steps) and a gold wheel ring with an orange disc, gold gear
//   - green vines hanging from the front arch
// Positions are measured from the scene's own meshes when it runs (rays), so the parts sit on the real walls.
public static class Scene4HallImage3Dressing
{
    const string Dir = B.Dir;
    static readonly Color GoldLight = new Color(0.98f, 0.79f, 0.38f, 1f);
    static readonly Color GoldDark = new Color(0.74f, 0.50f, 0.20f, 1f);
    static readonly Color GoldLine = new Color(0.90f, 0.68f, 0.30f, 1f);
    static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    internal static void Add(GameObject root, B.Assets a, Scene scene)
    {
        foreach (string sh in new[] { "HallFloorTiles", "HallGoldInlay", "HallVine" }) AssetDatabase.ImportAsset(Dir + "/" + sh + ".shader");
        CollectTris(scene, new Bounds(new Vector3(-0.4f, 5f, -111f), new Vector3(16f, 12f, 26f)), root);

        Lamps(root, a, scene);
        DoorLine(root, a, scene);
        SideDoors(root);
        Floor(root, a);
        PedestalGold(root, a);
        WheelAndGear(root, a, scene);
        Vines(root);
        GoldBorders(root, scene);
        AssetDatabase.SaveAssets();
        tris = null;
    }

    // ------------------------------------------------------------------ lamps beside the centre arch

    static void Lamps(GameObject root, B.Assets a, Scene scene)
    {
        Mesh holder = B.SaveMesh(Sconce(), "HG_LampHolder");
        Material bronze = StandardMat("HG_LampBronze", new Color(0.46f, 0.32f, 0.16f), 0.35f, 0.45f);
        GameObject fireSrc = B.FindInScene(scene, "Level 2 Hall Torch Fire - Inner Left");
        string[,] sides = { { "LampLeft", "separated_04 2" }, { "LampRight", "separated_06 2" } };   // gate pillars beside the centre door
        for (int i = 0; i < 2; i++)
        {
            string name = sides[i, 0];
            Renderer pillar = FindRenderer(scene, sides[i, 1], B.Wheel, 8f);
            if (pillar == null) { B.Log(name + ": pillar " + sides[i, 1] + " not found, skipped"); continue; }
            Bounds pb = pillar.bounds;
            float y = pb.max.y - 0.42f;
            float faceZ = pb.max.z;
            float d; string who;
            if (Ray(new Vector3(pb.center.x, y, -106f), Vector3.back, out d, out who) && who == pillar.name) faceZ = -106f - d;
            Vector3 mount = new Vector3(pb.center.x, y, faceZ);
            const float S = 1.7f;                                   // lamp size
            Vector3 flame = mount + new Vector3(0f, 0.2f, 0.22f) * S;

            B.Glow(root, name + "_Holder", holder, bronze, mount, Quaternion.identity, Vector3.one * S);
            if (fireSrc != null)
            {
                GameObject f = Object.Instantiate(fireSrc);
                f.name = name + "_Fire";
                SceneManager.MoveGameObjectToScene(f, scene);
                f.transform.SetParent(root.transform, false);
                f.transform.position = flame - new Vector3(0f, 0.06f, 0f);
                f.transform.rotation = fireSrc.transform.rotation;
                f.transform.localScale = fireSrc.transform.lossyScale * 0.8f;
            }
            B.Glow(root, name + "_LightOnPillar", a.quad, a.torchWall, new Vector3(mount.x, mount.y + 0.3f, faceZ + 0.012f), Quaternion.identity, new Vector3(1.5f, 2.0f, 1f));
            B.Glow(root, name + "_Halo", a.billboard, a.torchHalo, flame, Quaternion.identity, new Vector3(1.35f, 1.5f, 1f));
            B.Glow(root, name + "_Core", a.billboard, a.torchCore, flame, Quaternion.identity, new Vector3(0.5f, 0.62f, 1f));
            B.AddLight(root, name + "_Light", flame + new Vector3(0f, 0f, 0.25f), B.Fire, 1.8f, 2.6f, LightRenderMode.Auto);
            B.Log(name + " on " + pillar.name + " at " + mount + (fireSrc != null ? " with fire" : " (no fire found)"));
        }
    }

    // wall lamp holder: back plate on the wall (z = 0), arm out to +z, cup on top
    static Mesh Sconce()
    {
        var mb = new MB();
        mb.Box(new Vector3(0f, 0f, 0.015f), new Vector3(0.14f, 0.34f, 0.03f));
        mb.Box(new Vector3(0f, -0.07f, 0.12f), new Vector3(0.045f, 0.045f, 0.19f));
        mb.Box(new Vector3(0f, -0.01f, 0.22f), new Vector3(0.045f, 0.12f, 0.045f));
        mb.Cup(new Vector3(0f, 0.04f, 0.22f), 0.045f, 0.115f, 0.13f, 20);
        return mb.ToMesh();
    }

    // ------------------------------------------------------------------ gold line on the centre door

    static void DoorLine(GameObject root, B.Assets a, Scene scene)
    {
        Renderer door = FindRenderer(scene, "Wood_Door 3", B.Wheel, 8f);
        if (door == null) { B.Log("centre door not found, gold line skipped"); return; }
        Bounds db = door.bounds;
        float x = db.center.x, faceZ = db.max.z, d; string who;
        if (Ray(new Vector3(x, 6.6f, -106f), Vector3.back, out d, out who)) faceZ = -106f - d;
        float top = db.max.y - 0.3f, bottom = B.FloorY + 0.05f;
        Texture2D solid = MakeColorTexture("HG_SolidWhite", 4, 4, false, false, (u, v) => Color.white);
        Material line = InlayMat("HG_DoorGoldLine", solid, GoldLine, 1.05f);
        B.Glow(root, "CentreDoor_GoldLine", a.quad, line, new Vector3(x, (top + bottom) * 0.5f, faceZ + 0.02f), Quaternion.identity, new Vector3(0.06f, top - bottom, 1f));
        Material dot = B.Mat("HG_DoorGlowPoint", Shader.Find("HallGoldenLight/Additive Glow"),
            AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/HG_Glow.png"), new Color(1f, 0.78f, 0.38f), 1.2f);
        B.Glow(root, "CentreDoor_GlowTop", a.quad, dot, new Vector3(x, top - 0.15f, faceZ + 0.03f), Quaternion.identity, new Vector3(0.55f, 0.55f, 1f));
        B.Glow(root, "CentreDoor_GlowMiddle", a.quad, dot, new Vector3(x, 6.35f, faceZ + 0.03f), Quaternion.identity, new Vector3(0.4f, 0.4f, 1f));
        B.Log("centre door gold line at x " + x.ToString("0.00") + " z " + faceZ.ToString("0.00") + " from y " + bottom.ToString("0.00") + " to " + top.ToString("0.00"));
    }

    // ------------------------------------------------------------------ darker wooden side doors

    static void SideDoors(GameObject root)
    {
        Material shade = B.Mat("HG_SideDoorShade", Shader.Find("HallGoldenLight/Multiply Shade"),
            AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/HG_SoftRect.png"), new Color(0.60f, 0.46f, 0.34f), 1f);
        shade.SetFloat("_TexColor", 0f);
        var sides = new[] { new { name = "SideDoorLeft_WoodShade", dir = 1f, parts = new[] { "Wood_Door 5", "extracted_06" } },
                            new { name = "SideDoorRight_WoodShade", dir = -1f, parts = new[] { "Wood_Door 4", "extracted_05" } } };
        foreach (var s in sides)
        {
            var pts = new List<Vector3>();
            for (float y = 1.25f; y <= 7.76f; y += 0.5f)
                for (float z = -112.0f; z >= -118.01f; z -= 0.25f)
                {
                    float d; string who;
                    if (Ray(new Vector3(-0.4f, y, z), new Vector3(s.dir, 0f, 0f), out d, out who) && s.parts.Contains(who))
                        pts.Add(new Vector3(-0.4f + s.dir * d, y, z));
                }
            if (pts.Count < 12) { B.Log(s.name + ": door not found (" + pts.Count + " hits), skipped"); continue; }
            // door line seen from above: x = k0 + k1 * z
            float mz = pts.Average(p => p.z), mx = pts.Average(p => p.x);
            float szz = pts.Sum(p => (p.z - mz) * (p.z - mz)), szx = pts.Sum(p => (p.z - mz) * (p.x - mx));
            float k1 = szz > 1e-4f ? szx / szz : 0f, k0 = mx - k1 * mz;
            float z0 = pts.Min(p => p.z) - 0.25f, z1 = pts.Max(p => p.z) + 0.25f;
            float y0 = Mathf.Max(B.FloorY + 0.02f, pts.Min(p => p.y) - 0.5f), y1 = pts.Max(p => p.y) + 0.4f;
            float inset = -s.dir * 0.04f;
            var v = new[]
            {
                new Vector3(k0 + k1 * z0 + inset, y0, z0), new Vector3(k0 + k1 * z1 + inset, y0, z1),
                new Vector3(k0 + k1 * z1 + inset, y1, z1), new Vector3(k0 + k1 * z0 + inset, y1, z0)
            };
            var m = new Mesh { vertices = v, uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            m.RecalculateNormals(); m.RecalculateBounds();
            Mesh saved = B.SaveMesh(m, "HG_" + s.name);
            GameObject go = B.Glow(root, s.name, saved, shade, Vector3.zero, Quaternion.identity, Vector3.one);
            go.transform.position = Vector3.zero;   // mesh is in world space
            B.Log(s.name + ": " + pts.Count + " hits, z " + z0.ToString("0.0") + ".." + z1.ToString("0.0") + " y " + y0.ToString("0.0") + ".." + y1.ToString("0.0"));
        }
    }

    // ------------------------------------------------------------------ floor: tiles, gold strips, gold star

    static void Floor(GameObject root, B.Assets a)
    {
        Quaternion flat = Quaternion.Euler(90f, 0f, 0f);   // quad lies on the floor, its v runs towards +z (the player)
        const float W = 11f, L = 18f, Cx = -0.2f, Cz = -110.5f, TileTex = 2.8f;   // 2 x 2 tiles of 1.4 m in one picture
        Texture2D tiles = MakeColorTexture("HG_FloorTiles", 512, 512, true, false, TilePixel);
        Texture2D mask = B.MakeTexture("HG_FloorArea", 128, 256, (u, v) =>
            B.Smooth(0f, 0.05f, Mathf.Min(u, 1f - u)) * B.Smooth(0f, 0.03f, v) * B.Smooth(0f, 0.2f, 1f - v));
        Material tm = MatWith("HG_FloorTiles", "HallGoldenLight/Multiply Tiles");
        tm.SetTexture("_MainTex", tiles); tm.SetTexture("_Mask", mask);
        tm.SetVector("_TileScale", new Vector4(W / TileTex, L / TileTex, 0, 0)); tm.SetFloat("_Strength", 1f);
        B.Glow(root, "Floor_StoneTiles", a.quad, tm, new Vector3(Cx, B.FloorY + 0.001f, Cz), flat, new Vector3(W, L, 1f));
        Shader add = Shader.Find("HallGoldenLight/Additive Glow");
        Material fill = B.Mat("HG_FloorWarmFill", add, mask, new Color(1f, 0.70f, 0.40f), 0.14f);
        B.Glow(root, "Floor_WarmLight", a.quad, fill, new Vector3(Cx, B.FloorY + 0.002f, Cz), flat, new Vector3(W, L, 1f));
        Material shine = B.Mat("HG_FloorShine", add, AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/HG_Glow.png"), new Color(1f, 0.62f, 0.22f), 0.4f);
        B.Glow(root, "Floor_ShineInFrontOfPedestal", a.quad, shine, new Vector3(B.Pedestal.x, B.FloorY + 0.006f, -108.4f), flat, new Vector3(2.6f, 4.0f, 1f));

        // gold strips along the walkway, just inside the low side walls
        const float SZ0 = -101.5f, SZ1 = -110.6f, Repeat = 0.42f;
        Texture2D strip = MakeColorTexture("HG_FloorGoldStrip", 64, 256, true, true, StripPixel);
        Material sm = InlayMat("HG_FloorGoldStrip", strip, Color.white, 1f);
        sm.mainTextureScale = new Vector2(1f, (SZ0 - SZ1) / Repeat);
        foreach (float x in new[] { 2.85f, -3.35f })
            B.Glow(root, x > 0 ? "Floor_GoldStripLeft" : "Floor_GoldStripRight", a.quad, sm,
                new Vector3(x, B.FloorY + 0.004f, (SZ0 + SZ1) * 0.5f), flat, new Vector3(0.3f, SZ0 - SZ1, 1f));

        // gold 8-point star in a circle, in front of the hall
        Texture2D star = MakeColorTexture("HG_FloorGoldStar", 1024, 1024, false, true, StarPixel);
        Material stm = InlayMat("HG_FloorGoldStar", star, Color.white, 1f);
        B.Glow(root, "Floor_GoldStar", a.quad, stm, new Vector3(B.Wheel.x, B.FloorY + 0.005f, -105.9f), flat, new Vector3(2.6f, 2.6f, 1f));
        B.Log("floor: tiles, 2 gold strips, gold star");
    }

    static Color TilePixel(float u, float v)
    {
        float tu = u * 2f, tv = v * 2f; int ix = Mathf.Min(1, (int)tu), iy = Mathf.Min(1, (int)tv);
        float fx = tu - ix, fy = tv - iy;
        float j = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
        float h = Mathf.Repeat(Mathf.Sin(ix * 12.9898f + iy * 78.233f) * 43758.5453f, 1f);
        Color c = Color.Lerp(new Color(0.89f, 0.78f, 0.64f), new Color(0.97f, 0.87f, 0.73f), h);
        float n = Mathf.PerlinNoise(u * 7f + ix * 3.1f, v * 7f + iy * 1.7f) * 0.12f - 0.06f;
        c *= 1f + n;
        Color joint = new Color(0.58f, 0.47f, 0.36f);
        if (j < 0.007f) c = joint;
        else if (j < 0.03f) c = Color.Lerp(joint * 1.3f, c, (j - 0.007f) / 0.023f);
        c.a = 1f;
        return c;
    }

    static Color StripPixel(float u, float v)
    {
        Color dark = new Color(0.50f, 0.31f, 0.12f, 0.9f);
        float e = Mathf.Min(u, 1f - u);
        if (e < 0.11f) return GoldLight;
        if (e < 0.16f) return dark;
        float d = Mathf.Abs(u - 0.5f) / 0.34f + Mathf.Abs(v - 0.5f) / 0.5f;   // diamond chain, one per repeat
        if (d < 0.32f) return GoldLight;
        if (d > 0.62f && d < 0.86f) return GoldDark;
        return dark;
    }

    static Color StarPixel(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, r = Mathf.Sqrt(x * x + y * y);
        if (r > 0.975f) return Clear;
        if (r > 0.925f) return GoldLight;                     // outer ring
        if (r > 0.865f && r < 0.89f) return GoldLine;         // thin ring
        if (r < 0.065f) return new Color(1f, 0.9f, 0.55f, 1f);
        float ang = Mathf.Repeat(Mathf.Atan2(y, x), Mathf.PI * 2f);
        int k = Mathf.FloorToInt(ang / (Mathf.PI / 4f)) % 8;
        float rot = -k * Mathf.PI / 4f, cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
        Vector2 p = new Vector2(x * cs - y * sn, x * sn + y * cs);   // point inside sector 0..45 deg
        float startLen = (k % 2 == 0) ? 0.84f : 0.52f, endLen = (k % 2 == 0) ? 0.52f : 0.84f;
        Vector2 t0 = new Vector2(startLen, 0f);
        Vector2 val = new Vector2(Mathf.Cos(Mathf.PI / 8f), Mathf.Sin(Mathf.PI / 8f)) * 0.14f;
        Vector2 t1 = new Vector2(Mathf.Cos(Mathf.PI / 4f), Mathf.Sin(Mathf.PI / 4f)) * endLen;
        if (InTri(p, Vector2.zero, t0, val)) return GoldLight;     // one half of each point light ...
        if (InTri(p, Vector2.zero, val, t1)) return GoldDark;      // ... the other half darker (like carved metal)
        return Clear;
    }

    static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
        float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    // ------------------------------------------------------------------ gold pedestal

    static void PedestalGold(GameObject root, B.Assets a)
    {
        Shader mul = Shader.Find("HallGoldenLight/Multiply Shade");
        Color gold = new Color(1f, 0.92f, 0.66f);
        Material g = B.Mat("HG_PedestalGoldTint", mul, B.MakeTexture("HG_Solid", 4, 4, (u, v) => 1f), gold, 1f);
        Material gd = B.Mat("HG_PedestalTopGoldTint", mul, AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/HG_SoftDisc.png"), gold, 1f);
        g.SetFloat("_TexColor", 0f); gd.SetFloat("_TexColor", 0f);
        Vector3 c = B.Pedestal;
        Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
        B.Glow(root, "Pedestal_Gold_TopDish", a.quad, gd, new Vector3(c.x, 2.104f, c.z), flat, new Vector3(1.66f, 1.66f, 1f));
        B.Glow(root, "Pedestal_Gold_TopRim", a.ringTop, g, new Vector3(c.x, 2.206f, c.z), Quaternion.identity, Vector3.one);
        B.Glow(root, "Pedestal_Gold_TopSide", a.bandTop, g, new Vector3(c.x, 1.72f, c.z), Quaternion.identity, new Vector3(1f, 1.14f, 1f));
        B.Glow(root, "Pedestal_Gold_MidTop", a.ringMid, g, new Vector3(c.x, 1.805f, c.z), Quaternion.identity, Vector3.one);
        B.Glow(root, "Pedestal_Gold_MidSide", a.bandMid, g, new Vector3(c.x, 1.545f, c.z), Quaternion.identity, Vector3.one);
        B.Glow(root, "Pedestal_Gold_LowTop", a.ringLow, g, new Vector3(c.x, 1.546f, c.z), Quaternion.identity, Vector3.one);
        B.Glow(root, "Pedestal_Gold_LowSide", a.bandLow, g, new Vector3(c.x, B.FloorY, c.z), Quaternion.identity, Vector3.one);
    }

    // ------------------------------------------------------------------ gold wheel ring + orange disc, gold gear

    static void WheelAndGear(GameObject root, B.Assets a, Scene scene)
    {
        // the wheel tint (made by the builder) gets a picture: gold ring outside, orange disc inside
        Texture2D wt = MakeColorTexture("HG_WheelColours", 256, 256, false, true, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;   // ring of the wheel: r 0.81 .. 0.985
            Color c = Color.Lerp(new Color(1f, 0.62f, 0.30f), new Color(1f, 0.88f, 0.55f), B.Smooth(0.79f, 0.83f, r));
            c.a = 1f - B.Smooth(0.955f, 0.995f, r);
            return c;
        });
        a.wheelTint.SetTexture("_MainTex", wt);
        a.wheelTint.SetColor("_Color", Color.white);
        a.wheelTint.SetFloat("_TexColor", 1f);
        EditorUtility.SetDirty(a.wheelTint);

        Renderer gear = FindRenderer(scene, "pCylinder5", B.Wheel, 4f);
        if (gear == null) { B.Log("gear not found, gold gear skipped"); return; }
        Bounds gb = gear.bounds;
        Material gm = B.Mat("HG_GearGoldTint", Shader.Find("HallGoldenLight/Multiply Shade"),
            AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/HG_SoftDisc.png"), new Color(1f, 0.84f, 0.50f), 1f);
        gm.SetFloat("_TexColor", 0f);
        float size = Mathf.Max(gb.size.x, gb.size.y) + 0.08f;
        B.Glow(root, "Gear_GoldTint", a.quad, gm, new Vector3(gb.center.x, gb.center.y, gb.max.z + 0.02f), Quaternion.identity, new Vector3(size, size, 1f));
    }

    // ------------------------------------------------------------------ gold borders on the ODD / EVEN plaques and the 2 boards

    static void GoldBorders(GameObject root, Scene scene)
    {
        GameObject hall = B.FindInScene(scene, "Scene4_HallOfOddEven");
        if (hall == null) return;
        Material gold = StandardMat("HG_GoldTrim", new Color(1f, 0.78f, 0.36f), 0.5f, 0.55f);
        int n = 0;
        foreach (MeshRenderer r in hall.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.name != "ODD_Plaque" && r.name != "EVEN_Plaque" && r.name != "Slab") continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh frame = B.SaveMesh(FrameOnFrontFace(mf.sharedMesh.bounds, r.transform, 0.045f, 0.02f), "HG_GoldBorder_" + r.transform.parent.name + "_" + r.name);
            GameObject go = B.Glow(root, "GoldBorder_" + r.transform.parent.name, frame, gold, r.transform.position, r.transform.rotation, Vector3.one);
            go.transform.rotation = r.transform.rotation;
            go.transform.localScale = r.transform.lossyScale;
            n++;
        }
        B.Log("gold borders: " + n);
    }

    // 4 bars around the face of a box that looks most towards the player (+z), in the box's own space
    static Mesh FrameOnFrontFace(Bounds b, Transform t, float barWorld, float depthWorld)
    {
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        int best = 2; float bestDot = -2f, sign = 1f;
        for (int i = 0; i < 3; i++)
            for (int sg = -1; sg <= 1; sg += 2)
            {
                float d = t.TransformDirection(axes[i] * sg).normalized.z;
                if (d > bestDot) { bestDot = d; best = i; sign = sg; }
            }
        int ua = (best + 1) % 3, va = (best + 2) % 3;
        Vector3 sc = t.lossyScale;
        float su = Mathf.Abs(sc[ua]) > 1e-4f ? Mathf.Abs(sc[ua]) : 1f, sv = Mathf.Abs(sc[va]) > 1e-4f ? Mathf.Abs(sc[va]) : 1f, sn = Mathf.Abs(sc[best]) > 1e-4f ? Mathf.Abs(sc[best]) : 1f;
        float bu = barWorld / su, bv = barWorld / sv, dn = depthWorld / sn;
        float face = sign > 0 ? b.max[best] : b.min[best];
        var mb = new MB();
        System.Action<float, float, float, float> bar = (u0, u1, v0, v1) =>
        {
            Vector3 c = Vector3.zero, size = Vector3.zero;
            c[ua] = (u0 + u1) * 0.5f; c[va] = (v0 + v1) * 0.5f; c[best] = face + sign * dn * 0.5f;
            size[ua] = u1 - u0; size[va] = v1 - v0; size[best] = dn;
            mb.Box(c, size);
        };
        float umin = b.min[ua], umax = b.max[ua], vmin = b.min[va], vmax = b.max[va];
        bar(umin, umax, vmin, vmin + bv); bar(umin, umax, vmax - bv, vmax);
        bar(umin, umin + bu, vmin + bv, vmax - bv); bar(umax - bu, umax, vmin + bv, vmax - bv);
        return mb.ToMesh();
    }

    // ------------------------------------------------------------------ vines

    static void Vines(GameObject root)
    {
        Texture2D tex = MakeColorTexture("HG_HangingVine", 256, 1024, false, true, null, VinePixels(256, 1024));
        Material m = MatWith("HG_HangingVine", "HallGoldenLight/Vine");
        m.SetTexture("_MainTex", tex); m.SetColor("_Color", new Color(1f, 0.97f, 0.86f)); m.SetFloat("_Cutoff", 0.45f);
        Mesh card = B.SaveMesh(VineCard(), "HG_VineCard");
        // x, length, width, turn  (hanging from the top of the front arch, like the reference picture)
        float[,] vines = { { 3.9f, 3.6f, 1.1f, 8f }, { 2.8f, 2.2f, 0.85f, -6f }, { 0.9f, 1.4f, 0.75f, 5f },
                           { -0.9f, 2.0f, 0.8f, -5f }, { -2.7f, 1.7f, 0.8f, 7f }, { -4.2f, 3.8f, 1.1f, -8f } };
        for (int i = 0; i < vines.GetLength(0); i++)
        {
            float x = vines[i, 0], z = -107.05f, d; string who;
            if (Ray(new Vector3(x, 8.4f, -103f), Vector3.back, out d, out who) && d < 6f) z = -103f - d + 0.07f;
            float flip = i % 2 == 0 ? 1f : -1f;
            B.Glow(root, "Vine_" + (i + 1), card, m, new Vector3(x, 9.0f, z), Quaternion.Euler(0f, vines[i, 3], 0f),
                new Vector3(vines[i, 2] * flip, vines[i, 1], 1f));
        }
        // over the centre arch (on the wall above the centre door)
        float[,] back = { { -2.5f, 1.8f, 0.8f }, { 1.7f, 1.4f, 0.7f } };
        for (int i = 0; i < 2; i++)
        {
            float x = back[i, 0], z = -117.55f, d; string who;
            if (Ray(new Vector3(x, 8.6f, -109f), Vector3.back, out d, out who) && d < 10f) z = -109f - d + 0.07f;
            B.Glow(root, "Vine_CentreArch_" + (i + 1), card, m, new Vector3(x, 9.0f, z), Quaternion.identity, new Vector3(back[i, 2] * (i == 0 ? 1f : -1f), back[i, 1], 1f));
        }
        B.Log("vines: " + (vines.GetLength(0) + 2));
    }

    static Mesh VineCard()   // hangs down from its top edge
    {
        var m = new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, -1f, 0), new Vector3(0.5f, -1f, 0), new Vector3(0.5f, 0f, 0), new Vector3(-0.5f, 0f, 0) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            triangles = new[] { 0, 2, 1, 0, 3, 2 }
        };
        m.RecalculateBounds();
        return m;
    }

    // painted vine: 3 hanging stems with pointed leaves, lighter on top
    static Color[] VinePixels(int W, int H)
    {
        var px = new Color[W * H];
        var rnd = new System.Random(11);
        for (int s = 0; s < 4; s++)
        {
            float cx = W * (0.2f + 0.2f * s), amp = 9f + (float)rnd.NextDouble() * 8f, ph = (float)rnd.NextDouble() * 6f;
            float end = H * (0.04f + 0.3f * (float)rnd.NextDouble());
            System.Func<float, float> stemX = yy => cx + amp * Mathf.Sin((H - yy) / 70f + ph);
            for (float y = H - 1; y > end; y -= 0.5f) Disc(px, W, H, stemX(y), y, 2.4f, new Color(0.24f, 0.33f, 0.12f, 1f));
            int side = s % 2 == 0 ? 1 : -1;
            for (float y = H - 8; y > end + 8; y -= 20f + (float)rnd.NextDouble() * 10f)
            {
                float t = (H - y) / (H - end);
                float sc = Mathf.Lerp(1.15f, 0.55f, t) * (0.85f + 0.3f * (float)rnd.NextDouble());
                float ang = side * (35f + 30f * (float)rnd.NextDouble()) * Mathf.Deg2Rad;
                Vector2 axis = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
                Vector2 basePt = new Vector2(stemX(y), y);
                float tone = (float)rnd.NextDouble();
                Leaf(px, W, H, basePt + axis * 3f, axis, 17f * sc, 31f * sc, tone);
                side = -side;
            }
        }
        return px;
    }

    static void Disc(Color[] px, int W, int H, float cx, float cy, float r, Color c)
    {
        for (int y = Mathf.Max(0, (int)(cy - r - 1)); y <= Mathf.Min(H - 1, (int)(cy + r + 1)); y++)
            for (int x = Mathf.Max(0, (int)(cx - r - 1)); x <= Mathf.Min(W - 1, (int)(cx + r + 1)); x++)
            {
                float cov = Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)));
                if (cov > 0) Over(px, y * W + x, c, cov);
            }
    }

    static void Leaf(Color[] px, int W, int H, Vector2 basePt, Vector2 axis, float halfW, float len, float tone)
    {
        Vector2 side = new Vector2(axis.y, -axis.x);
        Color dark = Color.Lerp(new Color(0.20f, 0.42f, 0.12f), new Color(0.28f, 0.50f, 0.14f), tone);
        Color light = Color.Lerp(new Color(0.52f, 0.74f, 0.24f), new Color(0.66f, 0.82f, 0.30f), tone);
        float R = len + 2f;
        for (int y = Mathf.Max(0, (int)(basePt.y - R)); y <= Mathf.Min(H - 1, (int)(basePt.y + R)); y++)
            for (int x = Mathf.Max(0, (int)(basePt.x - R)); x <= Mathf.Min(W - 1, (int)(basePt.x + R)); x++)
            {
                Vector2 q = new Vector2(x + 0.5f, y + 0.5f) - basePt;
                float l = Vector2.Dot(q, axis), w = Vector2.Dot(q, side);
                if (l < 0 || l > len) continue;
                float t = l / len;                                   // 0 at the stem, 1 at the tip
                float half = halfW * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * (1f - 0.25f * t);
                float cov = Mathf.Clamp01(half - Mathf.Abs(w) + 0.5f);
                if (cov <= 0) continue;
                Color c = Color.Lerp(dark, light, Mathf.Clamp01(0.5f + 0.5f * (w / Mathf.Max(1f, half)) + 0.25f * (1f - t)));
                if (Mathf.Abs(w) < 0.7f && t < 0.9f) c = Color.Lerp(c, dark * 0.8f, 0.6f);   // middle vein
                c.a = 1f;
                Over(px, y * W + x, c, cov);
            }
    }

    static void Over(Color[] px, int i, Color c, float cov)
    {
        Color d = px[i];
        float a = cov + d.a * (1f - cov);
        if (a <= 0) return;
        Color o = (c * cov + d * d.a * (1f - cov)) / a;
        o.a = a;
        px[i] = o;
    }

    // ------------------------------------------------------------------ helpers

    static Material InlayMat(string name, Texture tex, Color c, float brightness)
    {
        Material m = MatWith(name, "HallGoldenLight/Gold Inlay");
        m.SetTexture("_MainTex", tex); m.SetColor("_Color", c); m.SetFloat("_Brightness", brightness);
        return m;
    }

    static Material MatWith(string name, string shader)
    {
        string path = Dir + "/" + name + ".mat";
        Shader sh = Shader.Find(shader);
        if (sh == null) throw new System.Exception("shader " + shader + " not found");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh; m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material StandardMat(string name, Color c, float metallic, float smooth)
    {
        Material m = MatWith(name, "Standard");
        m.SetColor("_Color", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Glossiness", smooth);
        return m;
    }

    // colour picture with transparency; f is sampled 2 x 2 per pixel for smooth edges (or pixels are given directly)
    static Texture2D MakeColorTexture(string name, int w, int h, bool repeat, bool alpha, System.Func<float, float, Color> f, Color[] given = null)
    {
        string path = Dir + "/" + name + ".png";
        var px = given ?? new Color[w * h];
        if (given == null)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color sum = Clear; float aSum = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            Color c = f((x + 0.25f + 0.5f * sx) / w, (y + 0.25f + 0.5f * sy) / h);
                            sum += c * c.a; aSum += c.a;
                        }
                    Color o = aSum > 0 ? sum / aSum : Clear;
                    o.a = aSum / 4f;
                    px[y * w + x] = o;
                }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Default;
        ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Renderer FindRenderer(Scene scene, string name, Vector3 near, float maxDist)
    {
        Renderer best = null; float bd = maxDist;
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != name) continue;
                float d = Vector3.Distance(r.bounds.center, near);
                if (d < bd) { bd = d; best = r; }
            }
        return best;
    }

    // ---- rays against the hall's own meshes (no colliders needed)
    class Tri { public Vector3 a, b, c; public string who; }
    static List<Tri> tris;

    static void CollectTris(Scene scene, Bounds area, GameObject skip)
    {
        tris = new List<Tri>();
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (g == skip) continue;
            foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.bounds.Intersects(area) || r.name.StartsWith("TMP")) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                Mesh m = mf.sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 M = r.transform.localToWorldMatrix;
                var w = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) w[i] = M.MultiplyPoint3x4(v[i]);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Bounds tb = new Bounds(w[t[i]], Vector3.zero); tb.Encapsulate(w[t[i + 1]]); tb.Encapsulate(w[t[i + 2]]);
                    if (tb.Intersects(area)) tris.Add(new Tri { a = w[t[i]], b = w[t[i + 1]], c = w[t[i + 2]], who = r.name });
                }
            }
        }
    }

    static bool Ray(Vector3 o, Vector3 d, out float best, out string who)
    {
        best = -1; who = "";
        foreach (Tri t in tris)
        {
            Vector3 e1 = t.b - t.a, e2 = t.c - t.a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-7f) continue;
            float inv = 1f / det; Vector3 tv = o - t.a; float u = Vector3.Dot(tv, p) * inv; if (u < 0 || u > 1) continue;
            Vector3 q = Vector3.Cross(tv, e1); float v = Vector3.Dot(d, q) * inv; if (v < 0 || u + v > 1) continue;
            float dist = Vector3.Dot(e2, q) * inv;
            if (dist > 0.001f && (best < 0 || dist < best)) { best = dist; who = t.who; }
        }
        return best > 0;
    }

    // ---- tiny mesh builder for the lamp holder
    class MB
    {
        List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count;
            v.AddRange(new[] { a, b, c, d }); n.AddRange(new[] { nn, nn, nn, nn });
            uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        public void Box(Vector3 c, Vector3 s)
        {
            Vector3 h = s * 0.5f;
            Vector3 p000 = c + new Vector3(-h.x, -h.y, -h.z), p100 = c + new Vector3(h.x, -h.y, -h.z), p110 = c + new Vector3(h.x, h.y, -h.z), p010 = c + new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = c + new Vector3(-h.x, -h.y, h.z), p101 = c + new Vector3(h.x, -h.y, h.z), p111 = c + new Vector3(h.x, h.y, h.z), p011 = c + new Vector3(-h.x, h.y, h.z);
            Quad(p000, p010, p110, p100); Quad(p101, p111, p011, p001);   // back, front
            Quad(p001, p011, p010, p000); Quad(p100, p110, p111, p101);   // left, right
            Quad(p010, p011, p111, p110); Quad(p001, p000, p100, p101);   // top, bottom
        }

        // open cup: narrow bottom (r0) at c, wide top (r1) at c + h, outside and inside walls + bottom
        public void Cup(Vector3 c, float r0, float r1, float h, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = c + d0 * r0, b1 = c + d1 * r0, u0 = c + d0 * r1 + Vector3.up * h, u1 = c + d1 * r1 + Vector3.up * h;
                Quad(b0, u0, u1, b1);                       // outside
                Quad(b1, u1, u0, b0);                       // inside
                Quad(c, b0, b1, b1);                        // bottom (triangle)
            }
        }

        public Mesh ToMesh()
        {
            var m = new Mesh { vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
            m.RecalculateBounds();
            return m;
        }
    }
}

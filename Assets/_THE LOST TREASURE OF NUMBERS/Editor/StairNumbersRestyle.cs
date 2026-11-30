using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only (nothing here runs in the game).
// Gives the Scene 6 stair numbers a better look, like the reference: a wide sandstone plate with a gold bevel on each
// step, dark bold number, soft golden glow when lit. Only the look of the existing plate objects (S6_StairNumbers and
// S6_Step21) changes – the timeline, the tracks and every other object stay exactly as they are.
public static class StairNumbersRestyle
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string PlatePath = "Assets/_THE LOST TREASURE OF NUMBERS/Level3_UI/S6_NumberPlate.png";
    const string GlowPath  = "Assets/_THE LOST TREASURE OF NUMBERS/Level3_UI/S6_PlaqueGlow.png";

    [MenuItem("Tools/Scene 6/Restyle Stair Numbers (Level3) %#&n")]   // Ctrl+Shift+Alt+N
    static void Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        GameObject numbers = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_StairNumbers");
        GameObject step21 = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "S6_Step21");
        Transform stair = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Stair" && t.parent != null && t.parent.name == "Sun_Stair_Arch");
        if (numbers == null) { Debug.LogError("[StairRestyle] S6_StairNumbers not found."); return; }

        // plate sprite: 400 px per metre so the 40 px gold border is 10 cm on the step
        var imp = AssetImporter.GetAtPath(PlatePath) as TextureImporter;
        if (imp == null) { Debug.LogError("[StairRestyle] " + PlatePath + " not found (click into Unity so it imports)."); return; }
        var st = new TextureImporterSettings(); imp.ReadTextureSettings(st);
        if (imp.textureType != TextureImporterType.Sprite || imp.spritePixelsPerUnit != 400f || st.spriteMeshType != SpriteMeshType.FullRect)
        {
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 400f; imp.spriteBorder = new Vector4(40, 40, 40, 40);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp;
            imp.ReadTextureSettings(st); st.spriteMeshType = SpriteMeshType.FullRect; imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }
        Sprite plate = AssetDatabase.LoadAssetAtPath<Sprite>(PlatePath);
        Sprite glow = AssetDatabase.LoadAssetAtPath<Sprite>(GlowPath);
        Material spriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

        // sizes from the staircase: half the step width, 80 % of a step height
        Transform[] steps = numbers.transform.Cast<Transform>().OrderBy(t => t.position.y).ToArray();
        float rise = steps.Length > 1 ? (steps.Last().position.y - steps[0].position.y) / (steps.Length - 1) : 0.48f;
        float stairWidth = 2.4f;
        if (stair != null)
        {
            Renderer[] rs = stair.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0) { Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds); stairWidth = b.size.x; }
        }
        Vector2 size = new Vector2(stairWidth * 0.6f, rise * 0.95f);

        int n = 0;
        foreach (Transform p in steps.Concat(step21 != null ? new[] { step21.transform } : new Transform[0]))
        {
            Style(p.Find("Plaque")?.GetComponent<SpriteRenderer>(), plate, spriteMat, size, new Color(0.8f, 0.76f, 0.7f, 1f));   // dim until lit
            Style(p.Find("Lit/PlaqueLit")?.GetComponent<SpriteRenderer>(), plate, spriteMat, size, new Color(1f, 0.93f, 0.72f, 1f));   // warm gold when lit
            SpriteRenderer g = p.Find("Lit/Glow")?.GetComponent<SpriteRenderer>();
            if (g != null && glow != null)
            {
                Undo.RecordObject(g, "Restyle"); Undo.RecordObject(g.transform, "Restyle");
                g.sprite = glow; g.sharedMaterial = spriteMat; g.drawMode = SpriteDrawMode.Simple;
                g.color = new Color(1f, 0.62f, 0.18f, 1f);
                g.transform.localScale = new Vector3(size.x * 1.7f / glow.bounds.size.x, size.y * 3.0f / glow.bounds.size.y, 1f);
            }
            TMP_Text t = p.Find("Number")?.GetComponent<TMP_Text>();
            if (t != null)
            {
                Undo.RecordObject(t, "Restyle"); Undo.RecordObject(t.rectTransform, "Restyle");
                t.rectTransform.sizeDelta = new Vector2(size.x * 0.8f, size.y * 0.78f);
                t.color = new Color32(0x2A, 0x16, 0x06, 0xFF);
                t.fontStyle = FontStyles.Bold;
                t.enableAutoSizing = true; t.fontSizeMin = 0.1f; t.fontSizeMax = 200f;
            }
            n++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[StairRestyle] Restyled {n} stair plates: {size.x:F2} x {size.y:F2} m (stair width {stairWidth:F2} m).");
    }

    static void Style(SpriteRenderer s, Sprite sp, Material m, Vector2 size, Color c)
    {
        if (s == null) return;
        Undo.RecordObject(s, "Restyle");
        s.sprite = sp; s.sharedMaterial = m; s.drawMode = SpriteDrawMode.Sliced; s.size = size; s.color = c;
    }
}

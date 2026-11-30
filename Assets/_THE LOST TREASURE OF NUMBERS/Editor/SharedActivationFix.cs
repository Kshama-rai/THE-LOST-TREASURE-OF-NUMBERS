using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

// Editor-only fix (nothing here runs in the game).
//
// Problem: when two Activation Tracks drive the SAME object, each track switches the object OFF outside its own
// clips, so they fight every frame. In Scene 6 that hid the stair numbers during S6_02 ("one, two, three...")
// and switched S6_StairLights (with its lighting-mood script) on/off every frame = flicker / dark frames.
//
// Fix: for every object driven by two or more Activation Tracks, ADD clips (named "shared fix") on each of those
// tracks so they all cover the same time (the union). Existing clips, tracks and objects are not changed or removed.
// Running it again first removes its own "shared fix" clips, then recomputes.
//
// Also: the three warm stair lights (S6_StairLights, made by the Scene 6 builder) are made brighter / warmer.
public static class SharedActivationFix
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string FixLabel = "shared fix";

    [MenuItem("Tools/Scene 6/Fix Shared Activation Tracks + Stair Light (Level3) %#&j")]   // Ctrl+Shift+Alt+J
    static void Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);
        if (director == null) { Debug.LogError("[SharedFix] No timeline director in Level3."); return; }
        var timeline = (TimelineAsset)director.playableAsset;

        var tracks = timeline.GetOutputTracks().OfType<ActivationTrack>().ToList();
        foreach (ActivationTrack t in tracks)
            foreach (TimelineClip c in t.GetClips().ToList())
                if (c.displayName == FixLabel) timeline.DeleteClip(c);

        var byObject = tracks.Where(t => director.GetGenericBinding(t) is GameObject)
            .GroupBy(t => (GameObject)director.GetGenericBinding(t))
            .Where(g => g.Count() > 1).ToList();

        int added = 0;
        foreach (var g in byObject)
        {
            List<double[]> union = Merge(g.SelectMany(t => t.GetClips()).Select(c => new[] { c.start, c.end }));
            foreach (ActivationTrack t in g)
            {
                List<double[]> own = Merge(t.GetClips().Select(c => new[] { c.start, c.end }));
                foreach (double[] gap in Subtract(union, own))
                {
                    if (gap[1] - gap[0] < 0.005) continue;
                    TimelineClip clip = t.CreateDefaultClip();
                    clip.start = gap[0];
                    clip.duration = gap[1] - gap[0];
                    clip.displayName = FixLabel;
                    added++;
                }
            }
            Debug.Log($"[SharedFix] '{g.Key.name}' is driven by {g.Count()} tracks ({string.Join(", ", g.Select(t => t.name))}); " +
                      $"now all ON during {string.Join(" + ", union.Select(u => $"{u[0]:F2}-{u[1]:F2}s"))}");
        }

        // warmer, brighter stair lights (only the builder's own three point lights)
        GameObject stairLights = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "S6_StairLights");
        if (stairLights != null)
        {
            foreach (Light l in stairLights.GetComponentsInChildren<Light>(true))
            {
                if (l.type != LightType.Point) continue;
                Undo.RecordObject(l, "Stair lights");
                l.color = new Color(1f, 0.66f, 0.34f);
                l.intensity = l.name == "Doorway_Glow" ? 3.2f : 2.8f;
                l.range = l.name == "Doorway_Glow" ? 8.5f : 8f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;   // never baked
            }
        }

        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[SharedFix] Done: {byObject.Count} shared objects, {added} '{FixLabel}' clips added. Stair lights brightened.");
    }

    static List<double[]> Merge(IEnumerable<double[]> spans)
    {
        var res = new List<double[]>();
        foreach (double[] s in spans.OrderBy(s => s[0]))
        {
            if (res.Count > 0 && s[0] <= res[res.Count - 1][1] + 0.12) res[res.Count - 1][1] = System.Math.Max(res[res.Count - 1][1], s[1]);
            else res.Add(new[] { s[0], s[1] });
        }
        return res;
    }

    static IEnumerable<double[]> Subtract(List<double[]> union, List<double[]> own)
    {
        foreach (double[] u in union)
        {
            double cur = u[0];
            foreach (double[] o in own.Where(o => o[1] > u[0] && o[0] < u[1]).OrderBy(o => o[0]))
            {
                if (o[0] > cur) yield return new[] { cur, o[0] };
                cur = System.Math.Max(cur, o[1]);
            }
            if (cur < u[1]) yield return new[] { cur, u[1] };
        }
    }
}

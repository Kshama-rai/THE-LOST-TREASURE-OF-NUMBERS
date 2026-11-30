using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

// Editor-only: adds "Discover the Magic Sum" to Level3 (Scene 5 magic square).
//  - Creates GridBoard/Tiles/TopRow_MagicSum (click zone + MagicSumInteraction).
//  - APPENDS the S5_03 prompt VO to the existing Audio Track after the last audio clip.
// Existing objects, tracks and clips are not modified.
public static class MagicSumBuilder
{
    const string ScenePath = "Assets/_THE LOST TREASURE OF NUMBERS/Scene/Level3.unity";
    const string Root      = "Assets/_THE LOST TREASURE OF NUMBERS/";
    const string ZoneName  = "TopRow_MagicSum";
    const string PromptVO  = Root + "VoiceOvers/Scene_5/S5_03_PromptTopRow.mp3";

    [MenuItem("Tools/Scene 5/Build Discover the Magic Sum (Level3)")]
    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        GameObject square = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Scene5_MagicSquare");
        Transform tiles = square != null ? square.transform.Find("GridBoard/Tiles") : null;
        Transform topMid = tiles != null ? tiles.Find("Tile_R1C2") : null;
        PlayableDirector director = Object.FindObjectsOfType<PlayableDirector>()
            .FirstOrDefault(d => d.gameObject.scene == scene && d.playableAsset is TimelineAsset);

        if (square == null || tiles == null || topMid == null || director == null)
        {
            Debug.LogError($"[MagicSum] Missing: Scene5_MagicSquare={square != null} Tiles={tiles != null} " +
                           $"Tile_R1C2={topMid != null} director={director != null}");
            return;
        }

        Transform existing = tiles.Find(ZoneName);
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("Magic Sum",
                    "Discover the Magic Sum is already built in Level3.\n\nRebuild it with the latest default settings? " +
                    "(The timeline prompt clip is kept.)", "Rebuild", "Cancel"))
                return;
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        var timeline = (TimelineAsset)director.playableAsset;
        AudioTrack audioTrack = timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault(t => t.name == "Audio Track")
                                ?? timeline.GetOutputTracks().OfType<AudioTrack>().FirstOrDefault();

        AudioClip voPrompt = AssetDatabase.LoadAssetAtPath<AudioClip>(PromptVO);
        AudioClip voMagic  = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "VoiceOvers/Scene_5/S5_04_MagicSumExplanation.mp3");
        AudioClip vo45     = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "VoiceOvers/Scene_5/S5_05_FortyFiveSecret.mp3");
        AudioClip click    = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "bg sound/click sound (2).mp3");
        AudioClip shine    = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "bg sound/right.mp3");

        if (audioTrack == null || voPrompt == null || voMagic == null || vo45 == null)
        {
            Debug.LogError($"[MagicSum] Missing audio: track={audioTrack != null} S5_03={voPrompt != null} " +
                           $"S5_04={voMagic != null} S5_05={vo45 != null}");
            return;
        }

        // ------------------------------------------------------------------
        // 1. TIMELINE – prompt VO after the last existing audio clip
        // ------------------------------------------------------------------
        bool promptExists = audioTrack.GetClips().Any(c => c.asset is AudioPlayableAsset a && a.clip == voPrompt);
        TimelineClip promptClip;
        if (promptExists)
        {
            promptClip = audioTrack.GetClips().First(c => ((AudioPlayableAsset)c.asset).clip == voPrompt);
        }
        else
        {
            double lastAudioEnd = audioTrack.GetClips().Select(c => c.end).DefaultIfEmpty(0).Max();
            promptClip = audioTrack.CreateClip(voPrompt);
            promptClip.start = lastAudioEnd + 0.5;
            promptClip.displayName = "S5_03_PromptTopRow";
        }

        double tStart = promptClip.start;
        // Pause a hair before the clip end: the director stops (WrapMode None) when it reaches
        // the end of the timeline, so the pause must happen while it is still playing.
        double tPause = promptClip.end - 0.08;

        // ------------------------------------------------------------------
        // 2. CLICK ZONE over the top row + interaction script
        // ------------------------------------------------------------------
        var zone = new GameObject(ZoneName);
        Undo.RegisterCreatedObjectUndo(zone, "Build Magic Sum");
        zone.transform.SetParent(tiles, false);
        zone.transform.localPosition = topMid.localPosition;
        zone.transform.localRotation = Quaternion.identity;
        zone.transform.localScale = Vector3.one;

        var box = zone.AddComponent<BoxCollider>();
        box.size = new Vector3(3.36f, 1.06f, 0.4f);

        var audio = zone.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;

        var magic = zone.AddComponent<MagicSumInteraction>();
        magic.timeline = director;
        magic.interactionStartTime = (float)tStart;
        magic.pauseAtTime = (float)tPause;
        magic.audioSource = audio;
        magic.clickSound = click;
        magic.shineSound = shine;
        magic.magicSumVoiceOver = voMagic;
        magic.fortyFiveVoiceOver = vo45;

        Transform board = square.transform.Find("GridBoard");
        Transform platform = square.transform.Find("Platform");
        magic.gridBoard = board;
        magic.topRowTiles      = Find(tiles, "Tile_R1C1", "Tile_R1C2", "Tile_R1C3");
        magic.bottomRowTiles   = Find(tiles, "Tile_R3C1", "Tile_R3C2", "Tile_R3C3");
        magic.firstColumnTiles = Find(tiles, "Tile_R1C1", "Tile_R2C1", "Tile_R3C1");
        magic.platformMarkings = platform != null
            ? Find(platform, "Marking_0", "Marking_1", "Marking_2", "Marking_3", "Marking_4")
            : new Transform[0];
        Transform glow = square.transform.Find("Emblem_15/Emblem_Glow");
        magic.emblemGlow = glow != null ? glow.gameObject : null;

        // ------------------------------------------------------------------
        // SAVE
        // ------------------------------------------------------------------
        EditorUtility.SetDirty(timeline);
        EditorUtility.SetDirty(magic);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = zone;

        Debug.Log($"[MagicSum] Built. Prompt VO {tStart:F2}s, pause {tPause:F2}s. " +
                  "Click the top row in Play mode (or use the component's 'Test: Simulate Top Row Click').");
    }

    static Transform[] Find(Transform parent, params string[] names)
    {
        return names.Select(n => parent.Find(n)).Where(t => t != null).ToArray();
    }
}

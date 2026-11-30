using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Playables;

// Level 3 / Scene 5 – "Discover the Magic Sum".
//
// Sits on a click zone covering the TOP ROW of the magic square board.
// Flow:
//   1. Timeline reaches interactionStartTime (S5_03 prompt VO starts) -> instruction banner
//      appears, the top row gently pulses and becomes clickable.
//   2. Timeline reaches pauseAtTime (end of the prompt) -> timeline pauses and waits.
//   3. Learner clicks the top row -> 8, 1, 6 light up one after another while the banner
//      builds "8 + 1 + 6 = 15", the whole row glows and the carved line on the platform lights.
//      Bottom row (4 + 9 + 2 = 15) and first column (8 + 3 + 4 = 15) follow with side panels,
//      all synced to S5_04. Then the 15 emblem shines brighter and S5_05 plays.
//   4. Timeline resumes (only if this script paused it) and onComplete fires.
//
// All visuals are generated at runtime with Sprites/Default (unlit, always in builds),
// nothing in the existing scene is modified except a runtime copy of Emblem_Glow.
public class MagicSumInteraction : MonoBehaviour,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    enum State { Idle, Waiting, Playing, Done }

    [Header("Timeline")]
    public PlayableDirector timeline;
    [Tooltip("Timeline time when the S5_03 prompt starts: banner shows and the row becomes clickable.")]
    public float interactionStartTime = 13.65f;
    [Tooltip("Timeline time when the timeline pauses to wait for the click (end of the prompt).")]
    public float pauseAtTime = 17.2f;
    public bool autoStartFromTimeline = true;
    [Tooltip("Resume the timeline after the sequence (only if this script paused it).")]
    public bool resumeTimeline = true;

    [Header("Magic Square (auto-found under Scene5_MagicSquare if empty)")]
    public Transform gridBoard;
    [Tooltip("Top row, left to right as the learner sees it (8, 1, 6).")]
    public Transform[] topRowTiles;
    [Tooltip("Bottom row, left to right (4, 9, 2).")]
    public Transform[] bottomRowTiles;
    [Tooltip("First column, top to bottom (8, 3, 4).")]
    public Transform[] firstColumnTiles;
    [Tooltip("Carved line markings on the platform front edge, left to right.")]
    public Transform[] platformMarkings;
    [Tooltip("Existing Emblem_15/Emblem_Glow. A runtime copy is used so the timeline does not switch it off.")]
    public GameObject emblemGlow;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip clickSound;
    public AudioClip shineSound;
    [Range(0f, 1f)] public float sfxVolume = 0.6f;
    [Tooltip("Only played by this script when no timeline is assigned (testing).")]
    public AudioClip promptVoiceOver;
    public AudioClip magicSumVoiceOver;     // S5_04
    public AudioClip fortyFiveVoiceOver;    // S5_05

    [Header("Timing (seconds into S5_04)")]
    public float voDelayAfterClick = 0.15f;
    public float[] numberCueTimes = { 0.05f, 0.75f, 1.45f };
    public float equalsCueTime = 2.05f;
    public float bottomRowCueTime = 3.5f;
    public float columnCueTime = 5.5f;
    public float tileLightInterval = 0.22f;
    public float carvedLineDuration = 1.3f;
    public float emblemShineDuration = 1.4f;
    public float gapBeforeFortyFive = 0.4f;
    public float delayAfterLastVO = 0.6f;

    [Header("Text")]
    public string instructionText = "CLICK THE TOP ROW TO FIND ITS SUM.";
    public string rowLabel = "Row:";
    public string columnLabel = "Column:";

    [Header("Layout (board space, as the learner sees it: +x right, +y up)")]
    public Vector2 bannerPosition = new Vector2(0f, 2.2f);
    public Vector2 bannerSize = new Vector2(3.4f, 0.64f);
    public Vector2 rowPanelPosition = new Vector2(2.8f, 0.9f);
    public Vector2 columnPanelPosition = new Vector2(2.8f, -0.15f);
    public Vector2 panelSize = new Vector2(1.6f, 0.88f);
    public float labelsForwardOffset = 0.35f;

    [Header("Colours")]
    public Color glowColor = new Color(1f, 0.62f, 0.12f, 1f);
    public Color frameColor = new Color(1f, 0.84f, 0.38f, 1f);
    public Color plaqueColor = new Color(0.13f, 0.075f, 0.035f, 0.94f);
    public Color plaqueRimColor = new Color(0.93f, 0.7f, 0.26f, 1f);
    public Color textColor = new Color(1f, 0.87f, 0.45f, 1f);
    public Color litNumberColor = new Color(0.12f, 0.05f, 0.0f, 1f);

    [Header("Emblem Shine")]
    public float emblemLightMultiplier = 2.2f;
    public float emblemHaloScaleMultiplier = 1.25f;

    [Header("Events")]
    public UnityEvent onInteractionStart;
    public UnityEvent onComplete;

    // ------------------------------------------------------------------
    State state = State.Idle;
    bool pausedByUs;
    bool hovered;
    bool built;

    BoxCollider clickCollider;
    AudioSource sfxSource;
    Shader spriteShader;
    Texture2D softRectTex, softCircleTex, tileTex;

    Transform fxRoot;          // child of gridBoard, rotated 180° so +x = learner's right, -z = towards learner
    Transform platformFxRoot;  // flat effects on the platform
    float tileFrontZ = 0.28f;  // board-space z of the tile front faces
    float boardFrontZ = 0.15f; // board-space z of the board stone front face

    readonly List<Object> createdObjects = new List<Object>();
    readonly List<Pulse> pulses = new List<Pulse>();
    readonly Dictionary<Transform, TileFx> tileFx = new Dictionary<Transform, TileFx>();
    readonly List<Renderer> topRowHint = new List<Renderer>();

    Plaque banner, rowPanel, columnPanel;
    GameObject emblemCopy;
    float voStartTime;

    class Pulse { public Renderer r; public Color baseColor; public float speed; public float depth; public float phase; }
    class TileFx { public Renderer overlay; public TMP_Text number; public Vector3 numberScale; public Color numberColor; public bool lit; }
    class Plaque { public Transform root; public TMP_Text text; }

    // ==================================================================
    // SETUP
    // ==================================================================

    void Awake()
    {
        AutoFindReferences();

        clickCollider = GetComponent<BoxCollider>();
        if (clickCollider == null)
        {
            clickCollider = gameObject.AddComponent<BoxCollider>();
            clickCollider.size = new Vector3(3.36f, 1.06f, 0.4f);
        }
        clickCollider.enabled = false;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        // Separate source so click / shine sounds don't cut the voice-over.
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        spriteShader = Shader.Find("Sprites/Default");
    }

    void AutoFindReferences()
    {
        GameObject rootGo = GameObject.Find("Scene5_MagicSquare");
        Transform root = rootGo != null ? rootGo.transform : null;

        if (gridBoard == null && root != null) gridBoard = root.Find("GridBoard");
        Transform tiles = gridBoard != null ? gridBoard.Find("Tiles") : null;

        if (tiles != null)
        {
            if (IsEmpty(topRowTiles)) topRowTiles = FindTiles(tiles, "Tile_R1C1", "Tile_R1C2", "Tile_R1C3");
            if (IsEmpty(bottomRowTiles)) bottomRowTiles = FindTiles(tiles, "Tile_R3C1", "Tile_R3C2", "Tile_R3C3");
            if (IsEmpty(firstColumnTiles)) firstColumnTiles = FindTiles(tiles, "Tile_R1C1", "Tile_R2C1", "Tile_R3C1");
        }

        if (root != null)
        {
            Transform platform = root.Find("Platform");
            if (IsEmpty(platformMarkings) && platform != null)
                platformMarkings = FindTiles(platform, "Marking_0", "Marking_1", "Marking_2", "Marking_3", "Marking_4");

            if (emblemGlow == null)
            {
                Transform glow = root.Find("Emblem_15/Emblem_Glow");
                if (glow != null) emblemGlow = glow.gameObject;
            }
        }

        if (timeline == null)
        {
            PlayableDirector[] directors = FindObjectsOfType<PlayableDirector>();
            if (directors.Length == 1) timeline = directors[0];
        }
    }

    static bool IsEmpty(Transform[] arr)
    {
        if (arr == null || arr.Length == 0) return true;
        foreach (Transform t in arr) if (t == null) return true;
        return false;
    }

    static Transform[] FindTiles(Transform parent, params string[] names)
    {
        var list = new List<Transform>();
        foreach (string n in names)
        {
            Transform t = parent.Find(n);
            if (t != null) list.Add(t);
        }
        return list.ToArray();
    }

    void BuildVisuals()
    {
        if (built) return;
        built = true;

        if (spriteShader == null) spriteShader = Shader.Find("Sprites/Default");
        softRectTex = MakeSoftTexture(64, true, 0.42f);
        softCircleTex = MakeSoftTexture(64, false, 0.5f);
        tileTex = MakeSoftTexture(64, true, 0.16f);
        createdObjects.Add(softRectTex);
        createdObjects.Add(softCircleTex);
        createdObjects.Add(tileTex);

        if (gridBoard == null)
        {
            Debug.LogError("[MagicSum] GridBoard not found.");
            return;
        }

        Transform boardStone = gridBoard.Find("Board_Stone");
        if (boardStone != null) boardFrontZ = boardStone.localPosition.z + boardStone.localScale.z * 0.5f;

        Transform anyTile = !IsEmpty(topRowTiles) ? topRowTiles[0] : null;
        if (anyTile != null)
        {
            Transform stone = anyTile.Find("Stone");
            float half = stone != null ? stone.localScale.z * 0.5f : 0.08f;
            tileFrontZ = gridBoard.InverseTransformPoint(anyTile.position).z + half;
        }

        fxRoot = NewChild("MagicSum_FX", gridBoard);
        fxRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Transform platformParent = gridBoard.parent != null ? gridBoard.parent : gridBoard;
        platformFxRoot = NewChild("MagicSum_PlatformFX", platformParent);

        // Tile overlays for every tile we might light.
        foreach (Transform t in AllTiles())
        {
            if (t == null || tileFx.ContainsKey(t)) continue;

            Vector3 p = FxPoint(t.position);
            var fx = new TileFx();
            fx.overlay = MakeQuad("Glow_" + t.name, fxRoot, new Vector3(p.x, p.y, -(tileFrontZ + 0.006f)),
                new Vector2(1.04f, 1.04f), Transparent(glowColor), tileTex, 2995);
            fx.number = t.GetComponentInChildren<TMP_Text>(true);
            if (fx.number != null)
            {
                fx.numberScale = fx.number.transform.localScale;
                fx.numberColor = fx.number.color;
            }
            tileFx[t] = fx;
        }

        foreach (Transform t in topRowTiles)
            if (t != null && tileFx.ContainsKey(t)) topRowHint.Add(tileFx[t].overlay);

        TMP_Text fontSource = !IsEmpty(topRowTiles) ? topRowTiles[0].GetComponentInChildren<TMP_Text>(true) : null;

        banner = MakePlaque("Banner", new Vector3(bannerPosition.x, bannerPosition.y, -labelsForwardOffset), bannerSize, fontSource, 5f);
        rowPanel = MakePlaque("RowPanel", new Vector3(rowPanelPosition.x, rowPanelPosition.y, -labelsForwardOffset), panelSize, fontSource, 3.4f);
        columnPanel = MakePlaque("ColumnPanel", new Vector3(columnPanelPosition.x, columnPanelPosition.y, -labelsForwardOffset), panelSize, fontSource, 3.4f);
    }

    IEnumerable<Transform> AllTiles()
    {
        if (topRowTiles != null) foreach (Transform t in topRowTiles) yield return t;
        if (bottomRowTiles != null) foreach (Transform t in bottomRowTiles) yield return t;
        if (firstColumnTiles != null) foreach (Transform t in firstColumnTiles) yield return t;
    }

    Vector3 FxPoint(Vector3 world)
    {
        return fxRoot.InverseTransformPoint(world);
    }

    // ==================================================================
    // TIMELINE DRIVEN START / PAUSE
    // ==================================================================

    void Update()
    {
        switch (state)
        {
            case State.Idle:
                if (autoStartFromTimeline && timeline != null &&
                    timeline.state == PlayState.Playing &&
                    timeline.time >= interactionStartTime)
                {
                    BeginInteraction();
                }
                break;

            case State.Waiting:
                if (!pausedByUs && timeline != null &&
                    timeline.state == PlayState.Playing &&
                    timeline.time >= pauseAtTime)
                {
                    PauseTimeline();
                }

                if (!clickCollider.enabled && (timeline == null || timeline.state != PlayState.Playing))
                    clickCollider.enabled = true;

                // Keep the 15 glowing once the timeline's own glow clip ends.
                if (emblemCopy == null && emblemGlow != null && !emblemGlow.activeInHierarchy)
                    ShowEmblemCopy();

                float a = hovered ? 0.5f : (0.08f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f)));
                foreach (Renderer r in topRowHint) SetAlpha(r, a);
                break;
        }

        float time = Time.time;
        foreach (Pulse p in pulses)
        {
            if (p.r == null) continue;
            Color c = p.baseColor;
            c.a *= 1f - p.depth + p.depth * (0.5f + 0.5f * Mathf.Sin(time * p.speed + p.phase));
            p.r.sharedMaterial.color = c;
        }
    }

    // Public so it can also be called from a Signal Receiver.
    public void BeginInteraction()
    {
        if (state != State.Idle) return;

        BuildVisuals();
        state = State.Waiting;

        // The row only becomes clickable once the prompt has finished (timeline paused),
        // so a gaze/pointer resting on the board cannot skip the prompt.
        clickCollider.enabled = timeline == null || timeline.state != PlayState.Playing;

        ShowPlaque(banner, instructionText, true);
        Debug.Log("[MagicSum] Interaction started at timeline " + TimelineTime());

        if (timeline == null && promptVoiceOver != null)
            PlayVoice(promptVoiceOver);

        onInteractionStart.Invoke();
    }

    public void PauseTimeline()
    {
        if (timeline == null || pausedByUs) return;
        if (timeline.state != PlayState.Playing) return;
        timeline.Pause();
        pausedByUs = true;
        Debug.Log("[MagicSum] Timeline paused at " + TimelineTime() + ", waiting for top row click");
    }

    string TimelineTime()
    {
        return timeline != null ? timeline.time.ToString("F2") + "s (" + timeline.state + ")" : "none";
    }

    // ==================================================================
    // POINTER
    // ==================================================================

    public void OnPointerClick(PointerEventData eventData)
    {
        if (state != State.Waiting || !clickCollider.enabled) return;
        Debug.Log("[MagicSum] Top row clicked at timeline " + TimelineTime());
        StartCoroutine(MagicSumSequence());
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; }

    // ==================================================================
    // MAIN SEQUENCE
    // ==================================================================

    IEnumerator MagicSumSequence()
    {
        state = State.Playing;
        clickCollider.enabled = false;
        hovered = false;
        PauseTimeline(); // clicked before the prompt finished
        foreach (Renderer r in topRowHint) SetAlpha(r, 0f);

        PlaySfx(clickSound);

        // Banner switches from the instruction to the growing calculation.
        SetPlaqueText(banner, "");
        StartCoroutine(PopIn(banner.root, 0.25f));

        yield return new WaitForSeconds(voDelayAfterClick);
        PlayVoice(magicSumVoiceOver);
        voStartTime = Time.time;

        // --- 8, 1, 6 light up one after another ---------------------------
        string expr = "";
        for (int i = 0; i < topRowTiles.Length; i++)
        {
            float cue = numberCueTimes != null && i < numberCueTimes.Length ? numberCueTimes[i] : i * 0.7f;
            yield return WaitForVoTime(cue);

            LightTile(topRowTiles[i], 0.78f, true);
            expr += (i == 0 ? "" : " + ") + NumberOf(topRowTiles[i]);
            SetPlaqueText(banner, expr);
        }

        yield return WaitForVoTime(equalsCueTime);
        SetPlaqueText(banner, Equation(topRowTiles, ""));
        StartCoroutine(PopIn(banner.root, 0.3f));

        // --- whole row glows + carved line lights ---------------------------
        GlowGroup("TopRow", topRowTiles, true, 0.95f);
        StartCoroutine(CarvedLine());

        // --- bottom row ------------------------------------------------------
        yield return WaitForVoTime(bottomRowCueTime);
        yield return LightTilesInOrder(bottomRowTiles);
        GlowGroup("BottomRow", bottomRowTiles, true, 0.7f);
        ShowPlaque(rowPanel, RichLabel(rowLabel, Equation(bottomRowTiles, "")), true);

        // --- first column ----------------------------------------------------
        yield return WaitForVoTime(columnCueTime);
        yield return LightTilesInOrder(firstColumnTiles);
        GlowGroup("Column", firstColumnTiles, false, 0.7f);
        ShowPlaque(columnPanel, RichLabel(columnLabel, Equation(firstColumnTiles, "")), true);

        // --- wait for S5_04 to finish ---------------------------------------
        float voLen = magicSumVoiceOver != null ? magicSumVoiceOver.length : 8f;
        yield return WaitForVoTime(voLen + 0.2f);

        // --- the 15 shines more brightly --------------------------------------
        PlaySfx(shineSound);
        yield return EmblemShine();

        yield return new WaitForSeconds(gapBeforeFortyFive);

        // --- 1..9 = 45 secret -------------------------------------------------
        if (fortyFiveVoiceOver != null)
        {
            PlayVoice(fortyFiveVoiceOver);
            yield return new WaitForSeconds(fortyFiveVoiceOver.length);
        }

        yield return new WaitForSeconds(delayAfterLastVO);

        state = State.Done;
        onComplete.Invoke();
        Debug.Log("[MagicSum] Sequence complete. Timeline " + TimelineTime() + ", pausedByUs=" + pausedByUs);

        if (resumeTimeline && pausedByUs && timeline != null)
        {
            pausedByUs = false;
            timeline.Play(); // resumes from the paused time
        }
    }

    IEnumerator WaitForVoTime(float t)
    {
        while (Time.time - voStartTime < t) yield return null;
    }

    IEnumerator LightTilesInOrder(Transform[] tiles)
    {
        foreach (Transform t in tiles)
        {
            LightTile(t, 0.62f, true);
            yield return new WaitForSeconds(tileLightInterval);
        }
    }

    // ==================================================================
    // TILE / GROUP EFFECTS
    // ==================================================================

    void LightTile(Transform tile, float alpha, bool popNumber)
    {
        TileFx fx;
        if (tile == null || !tileFx.TryGetValue(tile, out fx)) return;

        if (!fx.lit || alpha > fx.overlay.sharedMaterial.color.a)
        {
            fx.lit = true;
            StartCoroutine(FadeAlpha(fx.overlay, alpha, 0.3f));
        }

        if (popNumber && fx.number != null)
        {
            fx.number.color = litNumberColor;
            StartCoroutine(PunchScale(fx.number.transform, fx.numberScale, 1.32f, 1.1f, 0.45f));
        }
    }

    // Soft glow behind the tiles + thin golden frame around them.
    void GlowGroup(string name, Transform[] tiles, bool horizontal, float alpha)
    {
        if (tiles == null || tiles.Length == 0) return;

        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        foreach (Transform t in tiles)
        {
            Vector3 p = FxPoint(t.position);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        Vector3 c = (min + max) * 0.5f;
        Vector2 size = new Vector2(max.x - min.x + 1.0f, max.y - min.y + 1.0f);

        // Back glow, sits on the board stone so it shines out between/around the tiles.
        Renderer back = MakeQuad(name + "_BackGlow", fxRoot, new Vector3(c.x, c.y, -(boardFrontZ + 0.01f)),
            size + new Vector2(0.75f, 0.75f), Transparent(glowColor), softRectTex, 2990);
        StartCoroutine(FadeAlpha(back, alpha, 0.45f, () => AddPulse(back, 2.4f, 0.25f)));

        // Frame lines just outside the tiles.
        Vector2 f = size + new Vector2(0.12f, 0.12f);
        float th = 0.035f, z = -(tileFrontZ + 0.012f);
        var parts = new[]
        {
            MakeQuad(name + "_FrameTop", fxRoot, new Vector3(c.x, c.y + f.y * 0.5f, z), new Vector2(f.x + th, th), Transparent(frameColor), null, 2997),
            MakeQuad(name + "_FrameBottom", fxRoot, new Vector3(c.x, c.y - f.y * 0.5f, z), new Vector2(f.x + th, th), Transparent(frameColor), null, 2997),
            MakeQuad(name + "_FrameLeft", fxRoot, new Vector3(c.x - f.x * 0.5f, c.y, z), new Vector2(th, f.y + th), Transparent(frameColor), null, 2997),
            MakeQuad(name + "_FrameRight", fxRoot, new Vector3(c.x + f.x * 0.5f, c.y, z), new Vector2(th, f.y + th), Transparent(frameColor), null, 2997),
        };
        foreach (Renderer r in parts) StartCoroutine(FadeAlpha(r, 1f, 0.35f));
    }

    // Glowing groove that runs across the platform markings, left to right.
    IEnumerator CarvedLine()
    {
        if (IsEmpty(platformMarkings) || platformFxRoot == null) yield break;

        // Order the markings left -> right as the learner sees them.
        var ordered = new List<Transform>(platformMarkings);
        ordered.Sort((a, b) => FxPoint(a.position).x.CompareTo(FxPoint(b.position).x));

        Vector3[] pts = new Vector3[ordered.Count];
        for (int i = 0; i < pts.Length; i++)
        {
            Transform m = ordered[i];
            Vector3 lp = platformFxRoot.InverseTransformPoint(m.position);
            pts[i] = new Vector3(lp.x, lp.y + m.lossyScale.y + 0.004f, lp.z);
        }

        Vector3 start = pts[0], end = pts[pts.Length - 1];
        Vector3 dir = end - start;
        float length = dir.magnitude;
        if (length < 0.01f) yield break;
        dir /= length;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg - 90f;
        Quaternion flat = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);

        Renderer line = MakeQuad("CarvedLine", platformFxRoot, start, new Vector2(0.001f, 0.05f), Transparent(frameColor), null, 2996);
        Renderer lineGlow = MakeQuad("CarvedLine_Glow", platformFxRoot, start + Vector3.up * -0.002f, new Vector2(0.001f, 0.32f), Transparent(glowColor), softRectTex, 2994);
        line.transform.localRotation = flat;
        lineGlow.transform.localRotation = flat;
        SetAlpha(line, 1f);
        SetAlpha(lineGlow, 0.8f);

        Renderer[] dots = new Renderer[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            dots[i] = MakeQuad("CarvedDot_" + i, platformFxRoot, pts[i] + Vector3.up * 0.002f, new Vector2(0.5f, 0.5f), Transparent(glowColor), softCircleTex, 2995);
            dots[i].transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        float t = 0f;
        int nextDot = 0;
        while (t < carvedLineDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / carvedLineDuration));
            float len = Mathf.Max(0.001f, length * k);
            Vector3 mid = start + dir * (len * 0.5f);

            line.transform.localPosition = mid;
            line.transform.localScale = new Vector3(len, 0.05f, 1f);
            lineGlow.transform.localPosition = mid + Vector3.up * -0.002f;
            lineGlow.transform.localScale = new Vector3(len + 0.2f, 0.32f, 1f);

            while (nextDot < dots.Length && Vector3.Dot(pts[nextDot] - start, dir) <= len + 0.01f)
            {
                Renderer d = dots[nextDot];
                StartCoroutine(FadeAlpha(d, 0.95f, 0.25f, () => AddPulse(d, 2.8f, 0.3f)));
                nextDot++;
            }
            yield return null;
        }
        AddPulse(lineGlow, 2.4f, 0.3f);
    }

    // ==================================================================
    // EMBLEM 15
    // ==================================================================

    void ShowEmblemCopy()
    {
        if (emblemGlow == null || emblemCopy != null) return;

        emblemCopy = Instantiate(emblemGlow, emblemGlow.transform.parent);
        emblemCopy.name = "Emblem_Glow_MagicSum";
        emblemCopy.transform.localPosition = emblemGlow.transform.localPosition;
        emblemCopy.transform.localRotation = emblemGlow.transform.localRotation;
        emblemCopy.transform.localScale = emblemGlow.transform.localScale;
        createdObjects.Add(emblemCopy);

        if (emblemGlow.activeSelf) emblemGlow.SetActive(false); // timeline is paused or past the glow clip
        emblemCopy.SetActive(true);
    }

    IEnumerator EmblemShine()
    {
        ShowEmblemCopy();
        if (emblemCopy == null) yield break;

        Light light = emblemCopy.GetComponentInChildren<Light>(true);
        Transform halo = emblemCopy.transform.Find("Emblem_Halo");
        TMP_Text lit = emblemCopy.GetComponentInChildren<TMP_Text>(true);

        float l0 = light != null ? light.intensity : 0f;
        Vector3 h0 = halo != null ? halo.localScale : Vector3.one;
        Vector3 n0 = lit != null ? lit.transform.localScale : Vector3.one;
        Color c0 = lit != null ? lit.color : Color.white;
        Color c1 = Color.Lerp(c0, new Color(1f, 0.97f, 0.8f, 1f), 0.6f);

        Renderer burst = null;
        if (lit != null)
        {
            // Just behind the lit number (+z faces the learner here).
            burst = MakeQuad("Emblem_Burst", emblemCopy.transform, lit.transform.localPosition + new Vector3(0f, 0f, -0.02f),
                new Vector2(3.2f, 3.2f), Transparent(glowColor), softCircleTex, 2990);
        }

        float t = 0f;
        while (t < emblemShineDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / emblemShineDuration);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            float punch = Mathf.Sin(k * Mathf.PI); // 0 -> 1 -> 0

            if (light != null) light.intensity = Mathf.Lerp(l0, l0 * emblemLightMultiplier, ease) + punch * l0 * 0.6f;
            if (halo != null) halo.localScale = Vector3.Lerp(h0, h0 * emblemHaloScaleMultiplier, ease) + h0 * (0.08f * punch);
            if (lit != null)
            {
                lit.transform.localScale = n0 * (1f + 0.18f * punch + 0.06f * ease);
                lit.color = Color.Lerp(c0, c1, ease);
            }
            if (burst != null) SetAlpha(burst, 0.75f * ease);
            yield return null;
        }

        if (burst != null) AddPulse(burst, 2.0f, 0.3f);
    }

    // ==================================================================
    // PLAQUES (banner + side panels)
    // ==================================================================

    Plaque MakePlaque(string name, Vector3 pos, Vector2 size, TMP_Text fontSource, float maxFont)
    {
        var p = new Plaque();
        p.root = NewChild("MagicSum_" + name, fxRoot);
        p.root.localPosition = pos;

        MakeQuad("Glow", p.root, new Vector3(0f, 0f, 0.03f), size + new Vector2(0.7f, 0.7f), WithAlpha(glowColor, 0.45f), softRectTex, 2980);
        MakeQuad("Rim", p.root, new Vector3(0f, 0f, 0.015f), size + new Vector2(0.07f, 0.07f), plaqueRimColor, null, 2985);
        MakeQuad("Plate", p.root, Vector3.zero, size, plaqueColor, null, 2986);

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(p.root, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        createdObjects.Add(textGo);

        var tmp = textGo.AddComponent<TextMeshPro>();
        if (fontSource != null)
        {
            tmp.font = fontSource.font;
            tmp.fontSharedMaterial = fontSource.fontSharedMaterial;
        }
        tmp.rectTransform.sizeDelta = size - new Vector2(0.16f, 0.1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.5f;
        tmp.fontSizeMax = maxFont;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = textColor;
        tmp.richText = true;
        tmp.text = "";
        p.text = tmp;

        p.root.gameObject.SetActive(false);
        return p;
    }

    void ShowPlaque(Plaque p, string text, bool pop)
    {
        if (p == null) return;
        SetPlaqueText(p, text);
        p.root.gameObject.SetActive(true);
        if (pop) StartCoroutine(PopIn(p.root, 0.35f));
    }

    void SetPlaqueText(Plaque p, string text)
    {
        if (p != null && p.text != null) p.text.text = text;
    }

    string RichLabel(string label, string equation)
    {
        return "<size=78%><color=#FFF3D6>" + label + "</color></size>\n" + equation;
    }

    // "8 + 1 + 6 = 15" read from the tiles themselves.
    string Equation(Transform[] tiles, string prefix)
    {
        var parts = new List<string>();
        int sum = 0;
        bool allNumbers = true;
        foreach (Transform t in tiles)
        {
            string n = NumberOf(t);
            parts.Add(n);
            int v;
            if (int.TryParse(n, out v)) sum += v; else allNumbers = false;
        }
        return prefix + string.Join(" + ", parts.ToArray()) + (allNumbers ? " = " + sum : "");
    }

    string NumberOf(Transform tile)
    {
        TileFx fx;
        if (tile != null && tileFx.TryGetValue(tile, out fx) && fx.number != null) return fx.number.text.Trim();
        TMP_Text t = tile != null ? tile.GetComponentInChildren<TMP_Text>(true) : null;
        return t != null ? t.text.Trim() : "?";
    }

    // ==================================================================
    // SMALL ANIMATION HELPERS
    // ==================================================================

    IEnumerator FadeAlpha(Renderer r, float target, float duration, System.Action done = null)
    {
        if (r == null) yield break;
        float from = r.sharedMaterial.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetAlpha(r, Mathf.Lerp(from, target, Mathf.Clamp01(t / duration)));
            yield return null;
        }
        SetAlpha(r, target);
        if (done != null) done();
    }

    IEnumerator PunchScale(Transform t, Vector3 baseScale, float peak, float settle, float duration)
    {
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            float s = k < 0.4f ? Mathf.Lerp(1f, peak, k / 0.4f) : Mathf.Lerp(peak, settle, (k - 0.4f) / 0.6f);
            t.localScale = baseScale * s;
            yield return null;
        }
        t.localScale = baseScale * settle;
    }

    IEnumerator PopIn(Transform t, float duration)
    {
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            float s = k < 0.7f ? Mathf.Lerp(0.6f, 1.08f, k / 0.7f) : Mathf.Lerp(1.08f, 1f, (k - 0.7f) / 0.3f);
            t.localScale = Vector3.one * s;
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    void AddPulse(Renderer r, float speed, float depth)
    {
        if (r == null) return;
        pulses.Add(new Pulse { r = r, baseColor = r.sharedMaterial.color, speed = speed, depth = depth, phase = Random.value * 6.28f });
    }

    // ==================================================================
    // AUDIO
    // ==================================================================

    void PlayVoice(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.volume = 1f;
        audioSource.Play();
    }

    void PlaySfx(AudioClip clip)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, sfxVolume);
    }

    // ==================================================================
    // MESH / MATERIAL HELPERS
    // ==================================================================

    Transform NewChild(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        createdObjects.Add(go);
        return go.transform;
    }

    Renderer MakeQuad(string name, Transform parent, Vector3 localPos, Vector2 size, Color color, Texture tex, int queue)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        col.enabled = false;
        Destroy(col);

        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        var mat = new Material(spriteShader);
        mat.name = "MagicSum_" + name;
        if (tex != null) mat.mainTexture = tex;
        mat.color = color;
        mat.renderQueue = queue;
        mr.sharedMaterial = mat;

        createdObjects.Add(go);
        createdObjects.Add(mat);
        return mr;
    }

    static void SetAlpha(Renderer r, float a)
    {
        if (r == null) return;
        Color c = r.sharedMaterial.color;
        c.a = a;
        r.sharedMaterial.color = c;
    }

    static Color Transparent(Color c) { c.a = 0f; return c; }
    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    // Soft-edged rounded rectangle or circle, white with alpha falloff.
    static Texture2D MakeSoftTexture(int size, bool rect, float falloff)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float inner = 0.5f - falloff;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f;
                float v = (y + 0.5f) / size - 0.5f;
                float d;
                if (rect)
                {
                    float dx = Mathf.Max(Mathf.Abs(u) - inner, 0f);
                    float dy = Mathf.Max(Mathf.Abs(v) - inner, 0f);
                    d = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Max(falloff, 0.0001f);
                }
                else
                {
                    d = Mathf.Sqrt(u * u + v * v) / 0.5f;
                }
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d));
                if (!rect) a *= a;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // ==================================================================
    // CLEANUP / TESTING
    // ==================================================================

    public void HideAll()
    {
        StopAllCoroutines();
        pulses.Clear();
        topRowHint.Clear();

        foreach (KeyValuePair<Transform, TileFx> kv in tileFx)
        {
            if (kv.Value.number != null)
            {
                kv.Value.number.transform.localScale = kv.Value.numberScale;
                kv.Value.number.color = kv.Value.numberColor;
            }
        }
        tileFx.Clear();

        for (int i = createdObjects.Count - 1; i >= 0; i--)
            if (createdObjects[i] != null) Destroy(createdObjects[i]);
        createdObjects.Clear();

        emblemCopy = null;
        built = false;
        if (clickCollider != null) clickCollider.enabled = false;
    }

    void OnDestroy()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
            if (createdObjects[i] != null) Destroy(createdObjects[i]);
    }

    [ContextMenu("Test: Begin Interaction")]
    void TestBegin()
    {
        if (Application.isPlaying) BeginInteraction();
    }

    [ContextMenu("Test: Simulate Top Row Click")]
    void TestClick()
    {
        if (!Application.isPlaying) return;
        if (state == State.Idle) BeginInteraction();
        if (state == State.Waiting) StartCoroutine(MagicSumSequence());
    }
}

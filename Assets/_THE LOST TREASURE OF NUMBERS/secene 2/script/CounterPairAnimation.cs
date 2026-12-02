
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Playables;

public class CounterPairAnimation : MonoBehaviour,
    IPointerClickHandler
{
    [SerializeField] private PuzzleAppearAudio appearAudio;

    [Header("Timeline")]
    public PlayableDirector timeline;
    public bool resumeTimeline = true;

    [Header("Player Camera")]
    public Camera playerCamera;

    [Header("Arrow Points")]
    public Transform firstArrowPoint;
    public Transform secondArrowPoint;

    [Header("Arrow Settings")]
    public Color arrowColor =
        new Color(0.8f, 0.45f, 0.05f);

    public float arrowLength = 0.025f;
    public float arrowWidth = 0.003f;
    public float arrowHeadLength = 0.008f;
    public float arrowHeadWidth = 0.007f;
    public float arrowAppearDuration = 0.8f;

    [Header("Even Group - 4 Counters")]
    public GameObject[] evenCounters;

    [Header("Odd Group - 5 Counters")]
    public GameObject[] oddCounters;

    [Header("Automatic Pair Highlights")]
    public Color pairColor = Color.yellow;

    public Color unpairedColor =
        new Color(0.7f, 0.2f, 1f);

    public float borderWidth = 0.003f;
    public float borderPadding = 0.003f;
    public float borderCornerRadius = 0.008f;
    public float borderForwardOffset = 0.005f;

    [Range(8, 32)]
    public int cornerSegments = 12;

    [Header("Animation Settings")]
    public float counterAppearDuration = 0.4f;
    public float delayBetweenCounters = 0.2f;
    public float pairAppearDuration = 0.5f;
    public float delayBetweenPairs = 0.4f;
    public float delayBetweenRows = 0.5f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip clickAudio;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;
    public AudioClip pairAudio;
    public AudioClip explanationVoiceOver;

    [Header("Interaction")]
    public bool interactionEnabled = true;

    // =========================================
    // NEW TIMELINE ACTIVATION CONTROL
    // =========================================

    [Header("Timeline Activation Control")]
    public GameObject activationObject;
    public GameObject boardObject;
    public GameObject[] additionalBalls;

    public bool controlVisibilityWithTimeline = true;

    private bool wasActivationActive = false;

    private bool isPlaying;
    private bool completed;

    private Material arrowMaterial;
    private Material borderMaterial;

    private List<GameObject> generatedObjects =
        new List<GameObject>();

    private List<Mesh> generatedMeshes =
        new List<Mesh>();

    // Preserve scale if animation is interrupted

    private Dictionary<GameObject, Vector3> originalScales =
        new Dictionary<GameObject, Vector3>();

    // =========================================
    // INITIALIZATION
    // =========================================

    void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        Shader arrowShader =
            Shader.Find("Unlit/Color");

        if (arrowShader != null)
        {
            arrowMaterial =
                new Material(arrowShader);

            arrowMaterial.color = arrowColor;
        }

        Shader borderShader =
            Shader.Find("Sprites/Default");

        if (borderShader != null)
        {
            borderMaterial =
                new Material(borderShader);

            borderMaterial.color = Color.white;
            borderMaterial.renderQueue = 4000;
        }

        HideObjects(evenCounters);
        HideObjects(oddCounters);
    }

    // =========================================
    // TIMELINE ACTIVATION CONTROL
    // =========================================

    void LateUpdate()
    {
        if (!controlVisibilityWithTimeline)
            return;

        if (activationObject == null)
            return;

        bool isActive =
            activationObject.activeInHierarchy;

        if (isActive)
        {
            wasActivationActive = true;
            return;
        }

        // ACTIVATION TRACK ENDED

        if (wasActivationActive)
        {
            wasActivationActive = false;

            HideCompleteActivity();
        }
    }

    // =========================================
    // HIDE COMPLETE ACTIVITY
    // =========================================

    public void HideCompleteActivity()
    {
        StopAllCoroutines();

        isPlaying = false;
        completed = true;

        // RESTORE INTERRUPTED ANIMATION SCALES

        foreach (
            KeyValuePair<GameObject, Vector3> item
            in originalScales)
        {
            if (item.Key != null)
            {
                item.Key.transform.localScale =
                    item.Value;
            }
        }

        originalScales.Clear();

        // HIDE BOARD
        // Do not directly disable Timeline's bound object

        if (boardObject != null &&
            boardObject != activationObject)
        {
            boardObject.SetActive(false);
        }

        // HIDE ALL BALLS

        HideObjects(evenCounters);
        HideObjects(oddCounters);
        HideObjects(additionalBalls);

        // HIDE ALL ARROWS AND HIGHLIGHTS

        foreach (GameObject obj in generatedObjects)
        {
            if (obj != null)
            {
                obj.SetActive(false);
            }
        }

        Debug.Log("Complete Pair Activity Hidden");
    }

    // =========================================
    // BOARD CLICK
    // =========================================

    public void OnPointerClick(
        PointerEventData eventData)
    {
        StartPairAnimation();
    }

    public void StartPairAnimation()
    {
        if (!interactionEnabled ||
            isPlaying || completed)
            return;

        // DO NOT START OUTSIDE ACTIVATION TRACK

        if (controlVisibilityWithTimeline &&
            activationObject != null &&
            !activationObject.activeInHierarchy)
        {
            return;
        }

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerCamera == null)
        {
            Debug.LogError("Assign Player Camera.");
            return;
        }

        isPlaying = true;

        Debug.Log("Pair Animation Started");

        StartCoroutine(PairSequence());
    }

    // =========================================
    // MAIN ANIMATION SEQUENCE
    // =========================================

    IEnumerator PairSequence()
    {
        PlaySound(clickAudio, clickVolume);

        // FIRST ARROW

        GameObject firstArrow = CreateArrow(
            firstArrowPoint,
            evenCounters,
            "First Arrow"
        );

        yield return ScaleAppear(
            firstArrow,
            arrowAppearDuration
        );

        // FOUR COUNTERS

        yield return ShowCounters(evenCounters);

        // TWO GOLDEN PAIR BORDERS

        yield return ShowPairs(evenCounters);

        yield return new WaitForSecondsRealtime(
            delayBetweenRows
        );

        // SECOND ARROW

        GameObject secondArrow = CreateArrow(
            secondArrowPoint,
            oddCounters,
            "Second Arrow"
        );

        yield return ScaleAppear(
            secondArrow,
            arrowAppearDuration
        );

        // FIVE COUNTERS

        yield return ShowCounters(oddCounters);

        // TWO GOLDEN PAIR BORDERS
        // AND ONE PURPLE BORDER

        yield return ShowPairs(oddCounters);

        yield return new WaitForSecondsRealtime(0.5f);

        // EXPLANATION AUDIO

        if (audioSource != null &&
            explanationVoiceOver != null)
        {
            audioSource.Stop();

            audioSource.PlayOneShot(
                explanationVoiceOver
            );

            yield return new WaitForSecondsRealtime(
                explanationVoiceOver.length
            );
        }

        completed = true;
        isPlaying = false;

        // RESUME TIMELINE

        if (resumeTimeline && timeline != null)
        {
            timeline.Play();
        }
    }

    // =========================================
    // AUTOMATIC ARROW CREATION
    // =========================================

    GameObject CreateArrow(
        Transform arrowPoint,
        GameObject[] counters,
        string arrowName)
    {
        if (arrowPoint == null ||
            arrowMaterial == null)
        {
            Debug.LogWarning(
                "Arrow Point or Shader Missing."
            );

            return null;
        }

        Vector3 position = arrowPoint.position;

        Vector3 cameraRight =
            playerCamera.transform.right;

        Vector3 cameraUp =
            playerCamera.transform.up;

        Vector3 cameraForward =
            playerCamera.transform.forward;

        // AUTOMATIC DIRECTION TOWARDS BALLS

        Vector3 direction = cameraRight;

        if (counters != null &&
            counters.Length > 0 &&
            counters[0] != null)
        {
            Vector3 targetDirection =
                counters[0].transform.position -
                position;

            if (Vector3.Dot(
                targetDirection, cameraRight) < 0)
            {
                direction = -cameraRight;
            }
        }

        float length =
            Mathf.Max(arrowLength, 0.0001f);

        float headLength = Mathf.Clamp(
            arrowHeadLength,
            0.0001f,
            length * 0.9f
        );

        float halfWidth = arrowWidth * 0.5f;

        float halfHeadWidth =
            arrowHeadWidth * 0.5f;

        float headBase = length - headLength;

        GameObject arrow =
            new GameObject(arrowName);

        // NO PARENT SCALE OR ROTATION

        arrow.transform.position =
            position - cameraForward * 0.001f;

        arrow.transform.rotation =
            Quaternion.identity;

        arrow.transform.localScale =
            Vector3.one;

        arrow.layer = arrowPoint.gameObject.layer;

        Vector3[] vertices = new Vector3[]
        {
            cameraUp * halfWidth,

            -cameraUp * halfWidth,

            direction * headBase +
            cameraUp * halfWidth,

            direction * headBase -
            cameraUp * halfWidth,

            direction * headBase +
            cameraUp * halfHeadWidth,

            direction * headBase -
            cameraUp * halfHeadWidth,

            direction * length
        };

        int[] triangles = new int[]
        {
            0, 1, 2,
            2, 1, 3,
            4, 5, 6,

            2, 1, 0,
            3, 1, 2,
            6, 5, 4
        };

        Mesh mesh = new Mesh();

        mesh.name = arrowName + " Mesh";

        mesh.vertices = vertices;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshFilter filter =
            arrow.AddComponent<MeshFilter>();

        filter.sharedMesh = mesh;

        MeshRenderer renderer =
            arrow.AddComponent<MeshRenderer>();

        renderer.sharedMaterial = arrowMaterial;

        renderer.shadowCastingMode =
            UnityEngine.Rendering
            .ShadowCastingMode.Off;

        renderer.receiveShadows = false;

        generatedMeshes.Add(mesh);
        generatedObjects.Add(arrow);

        arrow.SetActive(false);

        return arrow;
    }

    // =========================================
    // SHOW COUNTERS ONE BY ONE
    // =========================================

    IEnumerator ShowCounters(GameObject[] counters)
    {
        if (counters == null)
            yield break;

        foreach (GameObject counter in counters)
        {
            if (counter == null)
                continue;

            yield return ScaleAppear(
                counter,
                counterAppearDuration
            );

            yield return new WaitForSecondsRealtime(
                delayBetweenCounters
            );
        }
    }

    // =========================================
    // AUTOMATIC PAIR HIGHLIGHTS
    // =========================================

    IEnumerator ShowPairs(GameObject[] counters)
    {
        if (counters == null)
            yield break;

        for (int i = 0; i < counters.Length; i += 2)
        {
            GameObject first = counters[i];

            if (first == null)
                continue;

            GameObject second = null;

            if (i + 1 < counters.Length)
            {
                second = counters[i + 1];
            }

            bool isUnpaired = second == null;

            Color color = isUnpaired
                ? unpairedColor
                : pairColor;

            GameObject border = CreateBorder(
                first,
                second,
                color,
                isUnpaired
            );

            if (!isUnpaired)
            {
                PlaySound(pairAudio);
            }

            yield return ScaleAppear(
                border,
                pairAppearDuration
            );

            yield return new WaitForSecondsRealtime(
                delayBetweenPairs
            );
        }
    }

    // =========================================
    // CREATE AUTOMATIC BORDER
    // =========================================

    GameObject CreateBorder(
        GameObject first,
        GameObject second,
        Color color,
        bool isUnpaired)
    {
        if (first == null ||
            borderMaterial == null ||
            playerCamera == null)
        {
            Debug.LogWarning(
                "Cannot Create Pair Border."
            );

            return null;
        }

        Quaternion rotation =
            playerCamera.transform.rotation;

        Quaternion inverseRotation =
            Quaternion.Inverse(rotation);

        Vector3 origin =
            first.transform.position;

        Vector3 min = new Vector3(
            float.PositiveInfinity,
            float.PositiveInfinity,
            float.PositiveInfinity
        );

        Vector3 max = new Vector3(
            float.NegativeInfinity,
            float.NegativeInfinity,
            float.NegativeInfinity
        );

        IncludeBounds(
            first,
            origin,
            inverseRotation,
            ref min,
            ref max
        );

        if (second != null)
        {
            IncludeBounds(
                second,
                origin,
                inverseRotation,
                ref min,
                ref max
            );
        }

        float width = Mathf.Max(
            0.001f,
            max.x - min.x + borderPadding * 2f
        );

        float height = Mathf.Max(
            0.001f,
            max.y - min.y + borderPadding * 2f
        );

        // PLACE BORDER IN FRONT OF BALLS

        Vector3 center = new Vector3(
            (min.x + max.x) * 0.5f,
            (min.y + max.y) * 0.5f,
            min.z - Mathf.Abs(borderForwardOffset)
        );

        if (isUnpaired && !playerCamera.orthographic)
        {
            // Keep the ring on the ball's sightline when bringing it forward.
            Vector3 cameraLocal = inverseRotation *
                (playerCamera.transform.position - origin);
            float ballDepth = (min.z + max.z) * 0.5f - cameraLocal.z;
            float ringDepth = center.z - cameraLocal.z;

            if (ballDepth > 0f && ringDepth > 0f)
            {
                float depthRatio = ringDepth / ballDepth;
                center.x = Mathf.LerpUnclamped(cameraLocal.x, center.x, depthRatio);
                center.y = Mathf.LerpUnclamped(cameraLocal.y, center.y, depthRatio);
                width *= depthRatio;
                height *= depthRatio;
            }
        }

        GameObject border = new GameObject(
            isUnpaired
                ? "Purple Unpaired Border"
                : "Golden Pair Border"
        );

        border.transform.position =
            origin + rotation * center;

        border.transform.rotation = rotation;

        border.transform.localScale =
            Vector3.one;

        border.layer = first.layer;

        // AUTOMATIC LINE RENDERER

        LineRenderer line =
            border.AddComponent<LineRenderer>();

        line.sharedMaterial = borderMaterial;

        line.useWorldSpace = false;
        line.loop = true;

        line.startWidth = borderWidth;
        line.endWidth = borderWidth;

        line.startColor = color;
        line.endColor = color;

        line.numCornerVertices = 4;
        line.numCapVertices = 4;

        line.alignment = LineAlignment.View;

        line.sortingOrder = 100;

        line.shadowCastingMode =
            UnityEngine.Rendering
            .ShadowCastingMode.Off;

        line.receiveShadows = false;

        List<Vector3> points =
            new List<Vector3>();

        if (isUnpaired)
        {
            // PURPLE CIRCULAR BORDER

            float radius =
                Mathf.Max(width, height) * 0.5f;

            int segments = 64;

            for (int i = 0; i < segments; i++)
            {
                float angle =
                    i * Mathf.PI * 2f / segments;

                points.Add(new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius,
                    0
                ));
            }
        }
        else
        {
            // GOLDEN ROUNDED RECTANGLE

            float radius = Mathf.Clamp(
                borderCornerRadius,
                0.0001f,
                Mathf.Min(width, height) * 0.5f
            );

            float halfW = width * 0.5f;
            float halfH = height * 0.5f;

            AddCorner(
                points,
                new Vector2(
                    halfW - radius,
                    halfH - radius
                ),
                radius,
                0f
            );

            AddCorner(
                points,
                new Vector2(
                    -halfW + radius,
                    halfH - radius
                ),
                radius,
                90f
            );

            AddCorner(
                points,
                new Vector2(
                    -halfW + radius,
                    -halfH + radius
                ),
                radius,
                180f
            );

            AddCorner(
                points,
                new Vector2(
                    halfW - radius,
                    -halfH + radius
                ),
                radius,
                270f
            );
        }

        line.positionCount = points.Count;

        line.SetPositions(points.ToArray());

        generatedObjects.Add(border);

        border.SetActive(false);

        Debug.Log(border.name + " Created");

        return border;
    }

    // =========================================
    // CALCULATE ACTUAL BALL SIZE
    // =========================================

    void IncludeBounds(
        GameObject obj,
        Vector3 origin,
        Quaternion inverseRotation,
        ref Vector3 min,
        ref Vector3 max)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            Vector3 point =
                inverseRotation *
                (obj.transform.position - origin);

            Vector3 fallbackSize =
                Vector3.one * 0.005f;

            min = Vector3.Min(
                min, point - fallbackSize
            );

            max = Vector3.Max(
                max, point + fallbackSize
            );

            return;
        }

        foreach (Renderer renderer in renderers)
        {
            Bounds bounds = renderer.bounds;

            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 worldPoint =
                            new Vector3(
                                x == 0
                                    ? bounds.min.x
                                    : bounds.max.x,

                                y == 0
                                    ? bounds.min.y
                                    : bounds.max.y,

                                z == 0
                                    ? bounds.min.z
                                    : bounds.max.z
                            );

                        Vector3 point =
                            inverseRotation *
                            (worldPoint - origin);

                        min = Vector3.Min(min, point);
                        max = Vector3.Max(max, point);
                    }
                }
            }
        }
    }

    // =========================================
    // ROUNDED CORNERS
    // =========================================

    void AddCorner(
        List<Vector3> points,
        Vector2 center,
        float radius,
        float startAngle)
    {
        int segments =
            Mathf.Max(1, cornerSegments);

        for (int i = 0; i <= segments; i++)
        {
            float angle =
                (startAngle +
                90f * i / segments) *
                Mathf.Deg2Rad;

            points.Add(new Vector3(
                center.x +
                Mathf.Cos(angle) * radius,

                center.y +
                Mathf.Sin(angle) * radius,

                0
            ));
        }
    }

    // =========================================
    // SMOOTH SCALE APPEARANCE
    // =========================================

    IEnumerator ScaleAppear(
        GameObject obj,
        float duration)
    {
        if (obj == null)
            yield break;

        Vector3 originalScale =
            obj.transform.localScale;

        originalScales[obj] = originalScale;

        obj.transform.localScale = Vector3.zero;

        obj.SetActive(true);
        if (obj.activeInHierarchy)
            appearAudio?.Play();

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / duration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            obj.transform.localScale =
                Vector3.Lerp(
                    Vector3.zero,
                    originalScale,
                    t
                );

            yield return null;
        }

        obj.transform.localScale = originalScale;

        originalScales.Remove(obj);
    }

    // =========================================
    // AUDIO
    // =========================================

    void PlaySound(AudioClip clip, float volume = 1f)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }

    // =========================================
    // HIDE COUNTERS
    // =========================================

    void HideObjects(GameObject[] objects)
    {
        if (objects == null)
            return;

        foreach (GameObject obj in objects)
        {
            if (obj != null &&
                obj != activationObject)
            {
                obj.SetActive(false);
            }
        }
    }

    // =========================================
    // INTERACTION CONTROL
    // =========================================

    public void EnableInteraction()
    {
        interactionEnabled = true;
    }

    public void DisableInteraction()
    {
        interactionEnabled = false;
    }

    // =========================================
    // TEST ANIMATION
    // =========================================

    [ContextMenu("Test Pair Animation")]
    public void TestPairAnimation()
    {
        if (Application.isPlaying)
        {
            StartPairAnimation();
        }
    }

    // =========================================
    // RESET ANIMATION
    // =========================================

    public void ResetAnimation()
    {
        if (isPlaying)
            return;

        completed = false;

        ClearGeneratedObjects();

        HideObjects(evenCounters);
        HideObjects(oddCounters);
    }

    // =========================================
    // TEST HIDE COMPLETE ACTIVITY
    // =========================================

    [ContextMenu("Hide Complete Activity")]
    public void TestHideCompleteActivity()
    {
        if (Application.isPlaying)
        {
            HideCompleteActivity();
        }
    }

    // =========================================
    // CLEANUP
    // =========================================

    void ClearGeneratedObjects()
    {
        foreach (GameObject obj in generatedObjects)
        {
            if (obj != null)
                Destroy(obj);
        }

        foreach (Mesh mesh in generatedMeshes)
        {
            if (mesh != null)
                Destroy(mesh);
        }

        generatedObjects.Clear();
        generatedMeshes.Clear();
    }

    void OnDestroy()
    {
        ClearGeneratedObjects();

        if (arrowMaterial != null)
            Destroy(arrowMaterial);

        if (borderMaterial != null)
            Destroy(borderMaterial);
    }
}

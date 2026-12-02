
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OddAdditionAnimation : MonoBehaviour
{
    [SerializeField] private PuzzleAppearAudio appearAudio;

    [Header("Board")]
    public GameObject firstBoard;

    [Header("Player Camera")]
    public Camera playerCamera;

    [Header("First Row - Odd + Odd")]
    public GameObject firstText;
    public GameObject[] firstOriginalBalls;
    public GameObject firstArrow;
    public GameObject[] firstRowBalls;

    [Header("Second Row - Odd + Odd + Odd")]
    public GameObject secondText;
    public GameObject[] secondOriginalBalls;
    public GameObject secondArrow;
    public GameObject[] secondRowBalls;

    public GameObject thirdOriginalBall;
    public GameObject thirdResultBall;

    [Header("Automatic Highlight Settings")]
    public Color highlightColor = Color.yellow;

    public float borderWidth = 0.015f;
    public float borderPadding = 0.025f;
    public float cornerRadius = 0.045f;
    public float forwardOffset = 0.05f;

    public float horizontalOffset = 0f;
    public float verticalOffset = 0f;

    [Header("Second Row Highlight Settings")]
    public float secondHorizontalOffset = 0f;
    public float secondVerticalOffset = 0f;
    public float secondForwardOffset = 0.1f;

    [Range(8, 32)]
    public int cornerSegments = 24;

    [Header("Animation Settings")]
    public float appearDuration = 0.4f;
    public float delayBetweenObjects = 0.3f;

    [Header("Second Activity Settings")]
    public bool autoStartSecondActivity = true;
    public float delayBeforeSecondActivity = 2f;
    public float delayAfterPairHighlight = 0.5f;

    [Header("Automatic Start")]
    public bool playOnStart = false;

    [Header("Timeline Activation Control")]
    public GameObject firstActivationObject;
    public GameObject secondActivationObject;

    public bool controlVisibilityWithTimeline = true;

    private bool isPlaying = false;
    private bool firstActivityCompleted = false;

    private bool firstArrowAppeared = false;
    private bool secondArrowAppeared = false;

    private Material highlightMaterial;

    private GameObject generatedHighlight;
    private GameObject generatedSecondHighlight;

    // =====================================
    // INITIALIZATION
    // =====================================

    void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        Shader shader =
            Shader.Find("Sprites/Default");

        if (shader != null)
        {
            highlightMaterial =
                new Material(shader);

            highlightMaterial.color = Color.white;
            highlightMaterial.renderQueue = 4000;
        }

        ResetAnimation();
    }

    void Start()
    {
        if (playOnStart)
        {
            StartAnimation();
        }
    }

    // =====================================
    // TIMELINE ACTIVATION CONTROL
    // ONLY SECOND BALL CONTROLS BOTH ROWS
    // =====================================

    void LateUpdate()
    {
        if (!controlVisibilityWithTimeline)
            return;

        if (secondActivationObject == null)
            return;

        bool activationActive =
            secondActivationObject.activeInHierarchy;

        if (!activationActive)
        {
            HideArrowsAndHighlights();
        }
    }

    // =====================================
    // HIDE BOTH ARROWS AND BOTH HIGHLIGHTS
    // =====================================

    public void HideArrowsAndHighlights()
    {
        HideObject(firstArrow);
        HideObject(secondArrow);

        HideObject(generatedHighlight);
        HideObject(generatedSecondHighlight);
    }

    // =====================================
    // START COMPLETE ANIMATION
    // =====================================

    public void StartAnimation()
    {
        if (isPlaying)
            return;

        ResetAnimation();

        isPlaying = true;

        StartCoroutine(AnimationSequence());
    }

    public void StartFirstBoard()
    {
        StartAnimation();
    }

    IEnumerator AnimationSequence()
    {
        yield return FirstActivitySequence();

        firstActivityCompleted = true;

        if (autoStartSecondActivity)
        {
            yield return new WaitForSecondsRealtime(
                delayBeforeSecondActivity
            );

            yield return SecondActivitySequence();
        }

        isPlaying = false;
    }

    // =====================================
    // FIRST ROW - ODD + ODD
    // UPDATED ANIMATION
    // =====================================

    IEnumerator FirstActivitySequence()
    {
        HideSecondRow();

        // BOARD APPEAR

        yield return Appear(firstBoard);

        // LEFT TWO BALLS APPEAR ONE BY ONE

        yield return AppearBalls(
            firstOriginalBalls
        );

        // FIRST ARROW

        firstArrowAppeared = true;

        yield return Appear(firstArrow);

        // RIGHT TWO BALLS APPEAR TOGETHER
        // NEW CHANGE

        yield return AppearBallsTogether(
            firstRowBalls
        );

        // FIRST GOLDEN HIGHLIGHT

        ShowFirstPairHighlight();

        yield return new WaitForSecondsRealtime(
            delayAfterPairHighlight
        );

        // FIRST TEXT

        yield return Appear(firstText);
    }

    // =====================================
    // START SECOND ROW MANUALLY
    // =====================================

    public void StartSecondActivity()
    {
        if (isPlaying)
            return;

        if (!firstActivityCompleted)
        {
            Debug.LogWarning(
                "Complete first row first."
            );

            return;
        }

        isPlaying = true;

        StartCoroutine(PlaySecondActivity());
    }

    IEnumerator PlaySecondActivity()
    {
        yield return SecondActivitySequence();

        isPlaying = false;
    }

    // =====================================
    // SECOND ROW - ODD + ODD + ODD
    // =====================================

    IEnumerator SecondActivitySequence()
    {
        // FIRST ROW REMAINS VISIBLE

        HideSecondRow();

        // FIRST TWO LEFT BALLS

        yield return AppearBalls(
            secondOriginalBalls
        );

        // THIRD LEFT BALL

        yield return Appear(
            thirdOriginalBall
        );

        // SECOND ARROW

        secondArrowAppeared = true;

        yield return Appear(secondArrow);

        // First two result balls appear together.
        yield return AppearBallsTogether(
            secondRowBalls
        );

        // WAIT FOR RENDERER BOUNDS UPDATE

        yield return null;

        // SECOND GOLDEN HIGHLIGHT

        ShowSecondPairHighlight();

        yield return new WaitForSecondsRealtime(
            delayAfterPairHighlight
        );

        // THIRD RIGHT BALL WITHOUT HIGHLIGHT

        yield return Appear(
            thirdResultBall
        );

        // SECOND TEXT

        yield return Appear(secondText);
    }

    // =====================================
    // BALLS APPEAR ONE BY ONE
    // =====================================

    IEnumerator AppearBalls(GameObject[] balls)
    {
        if (balls == null)
            yield break;

        foreach (GameObject ball in balls)
        {
            yield return Appear(ball);
        }
    }

    // =====================================
    // NEW FUNCTION
    // BOTH BALLS APPEAR TOGETHER
    // =====================================

    IEnumerator AppearBallsTogether(
        GameObject[] balls)
    {
        if (balls == null || balls.Length == 0)
            yield break;

        Vector3[] originalScales =
            new Vector3[balls.Length];

        // ACTIVATE ALL BALLS TOGETHER

        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i] == null)
                continue;

            originalScales[i] =
                balls[i].transform.localScale;

            balls[i].transform.localScale =
                Vector3.zero;

            ShowObject(balls[i]);
        }

        float elapsed = 0f;

        // SMOOTH SCALE ANIMATION TOGETHER

        while (elapsed < appearDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / appearDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i] == null)
                    continue;

                balls[i].transform.localScale =
                    Vector3.Lerp(
                        Vector3.zero,
                        originalScales[i],
                        t
                    );
            }

            yield return null;
        }

        // RESTORE ORIGINAL SCALE

        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i] != null)
            {
                balls[i].transform.localScale =
                    originalScales[i];
            }
        }

        yield return new WaitForSecondsRealtime(
            delayBetweenObjects
        );
    }

    // =====================================
    // SMOOTH APPEAR ANIMATION
    // =====================================

    IEnumerator Appear(GameObject obj)
    {
        if (obj == null)
            yield break;

        Vector3 originalScale =
            obj.transform.localScale;

        obj.transform.localScale = Vector3.zero;

        ShowObject(obj);

        float elapsed = 0f;

        while (elapsed < appearDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / appearDuration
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

        yield return new WaitForSecondsRealtime(
            delayBetweenObjects
        );
    }

    // =====================================
    // FIRST ROW INDIVIDUAL FUNCTIONS
    // =====================================

    public void ShowFirstBoard()
    {
        ShowObject(firstBoard);
    }

    public void ShowFirstText()
    {
        ShowObject(firstText);
    }

    public void ShowFirstArrow()
    {
        firstArrowAppeared = true;

        ShowObject(firstArrow);
    }

    public void ShowFirstOriginalBalls()
    {
        ShowObjects(firstOriginalBalls);
    }

    public void ShowFirstRowBalls()
    {
        ShowObjects(firstRowBalls);
    }

    public void ShowFirstRowBall(int index)
    {
        ShowBall(firstRowBalls, index);
    }

    // =====================================
    // SECOND ROW INDIVIDUAL FUNCTIONS
    // =====================================

    public void ShowSecondText()
    {
        ShowObject(secondText);
    }

    public void ShowSecondArrow()
    {
        secondArrowAppeared = true;

        ShowObject(secondArrow);
    }

    public void ShowSecondOriginalBalls()
    {
        ShowObjects(secondOriginalBalls);
    }

    public void ShowSecondRowBalls()
    {
        ShowObjects(secondRowBalls);
    }

    public void ShowSecondRowBall(int index)
    {
        ShowBall(secondRowBalls, index);
    }

    public void ShowThirdOriginalBall()
    {
        ShowObject(thirdOriginalBall);
    }

    public void ShowThirdResultBall()
    {
        ShowObject(thirdResultBall);
    }

    void ShowBall(GameObject[] balls, int index)
    {
        if (balls == null)
            return;

        if (index < 0 || index >= balls.Length)
            return;

        ShowObject(balls[index]);
    }

    // =====================================
    // FIRST AUTOMATIC HIGHLIGHT
    // =====================================

    public void ShowFirstPairHighlight()
    {
        if (generatedHighlight != null)
        {
            ShowObject(generatedHighlight);
            return;
        }

        generatedHighlight = CreatePairHighlight(
            firstRowBalls,
            "First Golden Pair Highlight",
            horizontalOffset,
            verticalOffset,
            forwardOffset
        );
        if (generatedHighlight != null && generatedHighlight.activeInHierarchy)
            appearAudio?.Play();
    }

    // =====================================
    // SECOND AUTOMATIC HIGHLIGHT
    // =====================================

    public void ShowSecondPairHighlight()
    {
        if (secondRowBalls == null ||
            secondRowBalls.Length < 2 ||
            secondRowBalls[0] == null ||
            secondRowBalls[1] == null)
        {
            Debug.LogError(
                "Assign Second Row Balls correctly!"
            );

            return;
        }

        if (generatedSecondHighlight != null)
        {
            generatedSecondHighlight.SetActive(false);

            Destroy(generatedSecondHighlight);

            generatedSecondHighlight = null;
        }

        generatedSecondHighlight =
            CreatePairHighlight(
                secondRowBalls,
                "Second Golden Pair Highlight",
                secondHorizontalOffset,
                secondVerticalOffset,
                secondForwardOffset
            );

        if (generatedSecondHighlight != null)
        {
            generatedSecondHighlight.SetActive(true);
            if (generatedSecondHighlight.activeInHierarchy)
                appearAudio?.Play();

            Debug.Log(
                "Second Row Highlight Created"
            );
        }
        else
        {
            Debug.LogError(
                "Second Row Highlight Failed"
            );
        }
    }

    // =====================================
    // CREATE AUTOMATIC GOLDEN HIGHLIGHT
    // =====================================

    GameObject CreatePairHighlight(
        GameObject[] balls,
        string highlightName,
        float xOffset,
        float yOffset,
        float depthOffset)
    {
        if (balls == null || balls.Length < 2)
        {
            Debug.LogWarning(
                "Assign two result balls."
            );

            return null;
        }

        if (balls[0] == null || balls[1] == null)
            return null;

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerCamera == null ||
            highlightMaterial == null)
        {
            Debug.LogWarning(
                "Camera or Material missing."
            );

            return null;
        }

        Quaternion rotation =
            playerCamera.transform.rotation;

        Quaternion inverseRotation =
            Quaternion.Inverse(rotation);

        Vector3 origin =
            balls[0].transform.position;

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

        // ONLY TWO BALLS GET HIGHLIGHTED

        IncludeBounds(
            balls[0],
            origin,
            inverseRotation,
            ref min,
            ref max
        );

        IncludeBounds(
            balls[1],
            origin,
            inverseRotation,
            ref min,
            ref max
        );

        float width = Mathf.Max(
            0.001f,
            max.x - min.x + borderPadding * 2f
        );

        float height = Mathf.Max(
            0.001f,
            max.y - min.y + borderPadding * 2f
        );

        Vector3 center = new Vector3(
            (min.x + max.x) * 0.5f + xOffset,
            (min.y + max.y) * 0.5f + yOffset,
            min.z - Mathf.Abs(depthOffset)
        );

        GameObject border =
            new GameObject(highlightName);

        border.transform.position =
            origin + rotation * center;

        border.transform.rotation = rotation;

        border.transform.localScale = Vector3.one;

        border.layer = balls[0].layer;

        // =================================
        // CREATE LINE RENDERER
        // =================================

        LineRenderer line =
            border.AddComponent<LineRenderer>();

        line.sharedMaterial = highlightMaterial;

        line.useWorldSpace = false;
        line.loop = true;

        line.startWidth = borderWidth;
        line.endWidth = borderWidth;

        line.startColor = highlightColor;
        line.endColor = highlightColor;

        line.numCornerVertices = 4;
        line.numCapVertices = 4;

        line.alignment = LineAlignment.View;
        line.sortingOrder = 100;

        line.shadowCastingMode =
            UnityEngine.Rendering
            .ShadowCastingMode.Off;

        line.receiveShadows = false;

        // =================================
        // CREATE ROUNDED RECTANGLE
        // =================================

        List<Vector3> points =
            new List<Vector3>();

        float radius = Mathf.Clamp(
            cornerRadius,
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

        line.positionCount = points.Count;

        line.SetPositions(points.ToArray());

        border.SetActive(true);

        return border;
    }

    // =====================================
    // CALCULATE BALL BOUNDS
    // =====================================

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

            Vector3 size = Vector3.one * 0.005f;

            min = Vector3.Min(min, point - size);
            max = Vector3.Max(max, point + size);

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

    // =====================================
    // ROUNDED CORNERS
    // =====================================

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

            points.Add(
                new Vector3(
                    center.x +
                    Mathf.Cos(angle) * radius,

                    center.y +
                    Mathf.Sin(angle) * radius,

                    0f
                )
            );
        }
    }

    // =====================================
    // SHOW OBJECTS
    // =====================================

    void ShowObject(GameObject obj)
    {
        if (obj == null)
            return;

        bool wasVisible = obj.activeInHierarchy;
        obj.SetActive(true);
        if (!wasVisible && obj.activeInHierarchy)
            appearAudio?.Play();
    }

    void ShowObjects(GameObject[] objects)
    {
        if (objects == null)
            return;

        foreach (GameObject obj in objects)
        {
            ShowObject(obj);
        }
    }

    // =====================================
    // HIDE OBJECTS
    // =====================================

    void HideObject(GameObject obj)
    {
        if (obj != null)
            obj.SetActive(false);
    }

    void HideObjects(GameObject[] objects)
    {
        if (objects == null)
            return;

        foreach (GameObject obj in objects)
        {
            HideObject(obj);
        }
    }

    // =====================================
    // HIDE SECOND ROW ONLY
    // =====================================

    void HideSecondRow()
    {
        secondArrowAppeared = false;

        HideObject(secondText);
        HideObject(secondArrow);

        HideObjects(secondOriginalBalls);
        HideObjects(secondRowBalls);

        HideObject(thirdOriginalBall);
        HideObject(thirdResultBall);

        if (generatedSecondHighlight != null)
        {
            generatedSecondHighlight.SetActive(false);

            Destroy(generatedSecondHighlight);

            generatedSecondHighlight = null;
        }
    }

    public void ResetSecondActivity()
    {
        if (isPlaying)
            return;

        HideSecondRow();
    }

    // =====================================
    // RESET COMPLETE ANIMATION
    // =====================================

    public void ResetAnimation()
    {
        if (isPlaying)
            return;

        firstActivityCompleted = false;

        firstArrowAppeared = false;
        secondArrowAppeared = false;

        HideObject(firstBoard);

        HideObject(firstText);
        HideObject(firstArrow);

        HideObjects(firstOriginalBalls);
        HideObjects(firstRowBalls);

        if (generatedHighlight != null)
        {
            generatedHighlight.SetActive(false);

            Destroy(generatedHighlight);

            generatedHighlight = null;
        }

        HideSecondRow();
    }

    // =====================================
    // TEST COMPLETE ANIMATION
    // =====================================

    [ContextMenu("Test Animation")]
    public void TestAnimation()
    {
        if (Application.isPlaying)
        {
            StartAnimation();
        }
    }

    // =====================================
    // TEST SECOND ACTIVITY
    // =====================================

    [ContextMenu("Test Second Activity")]
    public void TestSecondActivity()
    {
        if (Application.isPlaying)
        {
            StartSecondActivity();
        }
    }

    // =====================================
    // TEST SECOND HIGHLIGHT
    // =====================================

    [ContextMenu("Test Second Highlight")]
    public void TestSecondHighlight()
    {
        if (Application.isPlaying)
        {
            ShowSecondPairHighlight();
        }
    }

    // =====================================
    // TEST HIDE ARROWS AND HIGHLIGHTS
    // =====================================

    [ContextMenu("Hide Arrows And Highlights")]
    public void TestHideArrowsAndHighlights()
    {
        if (Application.isPlaying)
        {
            HideArrowsAndHighlights();
        }
    }

    // =====================================
    // CLEANUP
    // =====================================

    void OnDestroy()
    {
        if (generatedHighlight != null)
        {
            Destroy(generatedHighlight);
        }

        if (generatedSecondHighlight != null)
        {
            Destroy(generatedSecondHighlight);
        }

        if (highlightMaterial != null)
        {
            Destroy(highlightMaterial);
        }
    }
}

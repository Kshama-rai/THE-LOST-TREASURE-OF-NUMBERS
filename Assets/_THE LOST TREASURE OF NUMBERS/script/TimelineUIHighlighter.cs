using UnityEngine;
using UnityEngine.UI;

public class TimelineUIHighlighter : MonoBehaviour
{
    [Header("Highlight Settings")]
    public Color highlightColor = Color.yellow;

    [Range(1f, 3f)]
    public float brightness = 1.5f;

    public float pulseSpeed = 4f;

    [Header("Scale Effect")]
    public bool useScalePulse = true;

    public float scaleAmount = 1.08f;

    [SerializeField] private Graphic targetGraphic;

    private Graphic[] graphics;

    private Color[] originalColors;

    private Vector3 originalScale;

    private bool isHighlighting = false;

    private void Awake()
    {
        graphics = targetGraphic != null
            ? new[] { targetGraphic }
            : GetComponentsInChildren<Graphic>(true);

        originalColors = new Color[graphics.Length];

        for (int i = 0; i < graphics.Length; i++)
        {
            originalColors[i] = graphics[i].color;
        }

        originalScale = transform.localScale;
    }

    private void Update()
    {
        if (!isHighlighting)
            return;

        if (graphics == null || graphics.Length == 0)
            return;

        // Smooth pulse
        float pulse =
            (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        // Stronger highlight
        float highlightAmount =
            Mathf.Lerp(0.25f, 1f, pulse);

        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] == null)
                continue;

            Color original = originalColors[i];

            // Brighten original button color
            Color brightColor = Color.Lerp(
                original,
                highlightColor,
                highlightAmount
            );

            // Increase brightness
            brightColor.r *= brightness;
            brightColor.g *= brightness;
            brightColor.b *= brightness;

            // Keep original alpha
            brightColor.a = original.a;

            graphics[i].color = brightColor;
        }

        // Scale entire START button
        if (useScalePulse)
        {
            float scale =
                Mathf.Lerp(
                    1f,
                    scaleAmount,
                    pulse
                );

            transform.localScale =
                originalScale * scale;
        }
    }

    // =====================================================
    // TIMELINE
    // =====================================================

    public void StartHighlight()
    {
        Debug.Log("START BUTTON HIGHLIGHT STARTED");

        isHighlighting = true;
    }

    // =====================================================
    // TIMELINE
    // =====================================================

    public void StopHighlight()
    {
        Debug.Log("START BUTTON HIGHLIGHT STOPPED");

        isHighlighting = false;

        // Restore all original colors
        if (graphics != null)
        {
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null)
                {
                    graphics[i].color = originalColors[i];
                }
            }
        }

        // Restore original scale
        transform.localScale = originalScale;
    }

    // =====================================================
    // TEST
    // =====================================================

    [ContextMenu("TEST START HIGHLIGHT")]
    private void TestStartHighlight()
    {
        StartHighlight();
    }

    [ContextMenu("TEST STOP HIGHLIGHT")]
    private void TestStopHighlight()
    {
        StopHighlight();
    }
}
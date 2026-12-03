using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;

public sealed class WorldNumberWheel : MonoBehaviour
{
    [SerializeField] private PlayableDirector timeline;
    [SerializeField] private Transform wheel;
    [SerializeField] private Transform spokes;
    [SerializeField] private Transform disc;
    [SerializeField] private Canvas equationPanel;
    [SerializeField] private Collider clickZone;
    [SerializeField] private TMP_FontAsset numberFont;

    private readonly Transform[] rows = new Transform[4];
    private const float TurnDuration = 1.3f;
    private Quaternion originalSpokes;
    private Quaternion originalDisc;
    private TextMeshPro number;
    private bool clicked;
    private int visibleNumber;
    private float turnStarted;

    private void Awake()
    {
        originalSpokes = spokes.localRotation;
        originalDisc = disc.localRotation;

        Transform target = clickZone.transform;
        target.SetParent(wheel, false);
        target.localPosition = new Vector3(0f, 0f, 0.31f);
        target.localRotation = Quaternion.identity;
        target.localScale = Vector3.one;
        if (clickZone is BoxCollider box)
            box.size = new Vector3(2.7f, 2.7f, 0.12f);

        CacheTableRows();

        var label = new GameObject("Physical Wheel Number");
        label.transform.SetParent(wheel, false);
        label.transform.localPosition = new Vector3(0f, 0f, 0.27f);
        label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        number = label.AddComponent<TextMeshPro>();
        number.font = numberFont;
        number.text = "n";
        number.fontSize = 4.5f;
        number.fontStyle = FontStyles.Bold;
        number.color = new Color(0.29f, 0.095f, 0.025f);
        number.alignment = TextAlignmentOptions.Center;
        number.rectTransform.sizeDelta = Vector2.one;
        label.SetActive(false);
    }

    private void CacheTableRows()
    {
        equationPanel.enabled = false;
        for (int i = 0; i < rows.Length; i++)
            rows[i] = equationPanel.transform.Find($"Step_n{i + 1}");
    }

    public void SpinOnClick()
    {
        if (clicked)
            return;

        clicked = true;
        equationPanel.enabled = true;
        StartCoroutine(FirstTurn());
    }

    private IEnumerator FirstTurn()
    {
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < TurnDuration)
        {
            SetAngle(45f * Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - start) / TurnDuration));
            yield return null;
        }

        SetAngle(45f);
        timeline.Play();
    }

    private void LateUpdate()
    {
        bool showNumber = equationPanel.gameObject.activeInHierarchy;
        if (number.gameObject.activeSelf != showNumber)
            number.gameObject.SetActive(showNumber);
        if (!clicked || !showNumber)
            return;

        int step = 0;
        for (int i = 0; i < rows.Length; i++)
            if (rows[i] != null && rows[i].gameObject.activeInHierarchy)
                step = i + 1;

        if (step == 0)
            return;

        if (step != visibleNumber)
        {
            visibleNumber = step;
            number.text = step.ToString();
            turnStarted = Time.unscaledTime;
        }

        float angle = step * 45f;
        if (step < rows.Length)
            angle += 45f * Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((Time.unscaledTime - turnStarted) / TurnDuration));
        SetAngle(angle);
    }

    private void SetAngle(float angle)
    {
        Quaternion rotation = Quaternion.AngleAxis(-angle, Vector3.forward);
        spokes.localRotation = rotation * originalSpokes;
        disc.localRotation = rotation * originalDisc;
    }
}

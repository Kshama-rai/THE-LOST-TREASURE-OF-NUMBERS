
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.EventSystems;

public class Division3DQuestion : MonoBehaviour,
    IPointerClickHandler
{
    [Header("Answer Panels")]
    public GameObject option1;
    public GameObject option2;
    public GameObject option3;

    [Header("Correct Answer")]
    [Tooltip("0 = Left Door, 1 = Right Door")]
    [Range(0, 1)]
    public int correctAnswer = 1;

    [Header("Answer Colors")]
    public Color wrongColor = Color.red;
    public Color correctColor = Color.green;

    [Header("Automatic X Symbol")]
    public Camera playerCamera;

    public Color xColor = Color.red;
    public float xSize = 0.5f;
    public float xLineWidth = 0.08f;

    public float xHorizontalOffset = 0f;
    public float xVerticalOffset = 0f;
    public float xForwardOffset = 0.1f;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip wrongAudio;
    public AudioClip correctAudio;
    [SerializeField, Range(0f, 1f)]
    private float correctAnswerVolume = 1f;
    [SerializeField, Range(0f, 1f)]
    private float wrongAnswerVolume = 1f;

    [Header("Timeline")]
    public PlayableDirector nextTimeline;

    [Header("Interaction")]
    public bool interactionEnabled = true;

    private Renderer[] option1Renderers;
    private Renderer[] option2Renderers;
    private Renderer[] option3Renderers;

    private Color[][] option1OriginalColors;
    private Color[][] option2OriginalColors;
    private Color[][] option3OriginalColors;

    private GameObject wrongSymbol;
    private Material xMaterial;

    private bool answered = false;

    // =====================================
    // INITIALIZATION
    // =====================================

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        option1Renderers = GetRenderers(option1);
        option2Renderers = GetRenderers(option2);
        option3Renderers = GetRenderers(option3);

        option1OriginalColors =
            SaveOriginalColors(option1Renderers);

        option2OriginalColors =
            SaveOriginalColors(option2Renderers);

        option3OriginalColors =
            SaveOriginalColors(option3Renderers);

        Shader shader =
            Shader.Find("Sprites/Default");

        if (shader != null)
        {
            xMaterial = new Material(shader);
            xMaterial.color = Color.white;
            xMaterial.renderQueue = 4000;
        }
    }

    // =====================================
    // QWR POINTER CLICK
    // =====================================

    public void OnPointerClick(
        PointerEventData eventData)
    {
        if (!interactionEnabled || answered)
            return;

        GameObject clickedObject =
            eventData.pointerCurrentRaycast.gameObject;

        if (clickedObject == null)
        {
            clickedObject =
                eventData.pointerPressRaycast.gameObject;
        }

        if (clickedObject == null)
            return;

        // LEFT DOOR CLICK

        if (IsPartOfOption(clickedObject, option1))
        {
            SelectOption1();
            return;
        }

        // RIGHT DOOR CLICK

        if (IsPartOfOption(clickedObject, option2))
        {
            SelectOption2();
        }
    }

    private bool IsPartOfOption(
        GameObject clickedObject,
        GameObject option)
    {
        if (clickedObject == null || option == null)
            return false;

        return clickedObject == option ||
            clickedObject.transform.IsChildOf(
                option.transform
            );
    }

    // =====================================
    // START QUESTION
    // =====================================

    public void StartQuestion()
    {
        answered = false;
        interactionEnabled = true;

        ResetColors();
        RemoveWrongSymbol();

        Debug.Log("Division Question Started");
    }

    // =====================================
    // OPTION FUNCTIONS
    // =====================================

    public void SelectOption1()
    {
        CheckAnswer(0);
    }

    public void SelectOption2()
    {
        CheckAnswer(1);
    }

    public void SelectOption3()
    {
        CheckAnswer(2);
    }

    // =====================================
    // CHECK ANSWER
    // =====================================

    private void CheckAnswer(int selectedAnswer)
    {
        if (answered || !interactionEnabled)
            return;

        if (selectedAnswer < 0 ||
            selectedAnswer > 1)
            return;

        // WRONG ANSWER

        if (selectedAnswer != correctAnswer)
        {
            SetColor(
                selectedAnswer,
                wrongColor
            );

            CreateWrongSymbol(selectedAnswer);

            if (audioSource != null &&
                wrongAudio != null)
            {
                audioSource.PlayOneShot(wrongAudio, wrongAnswerVolume);
            }

            Debug.Log("Wrong Answer");

            return;
        }

        // CORRECT ANSWER

        answered = true;
        interactionEnabled = false;

        SetColor(
            selectedAnswer,
            correctColor
        );

        if (audioSource != null &&
            correctAudio != null)
        {
            audioSource.PlayOneShot(correctAudio, correctAnswerVolume);
        }

        Debug.Log("Correct Answer");

        // RESUME TIMELINE

        if (nextTimeline != null)
        {
            nextTimeline.Play();
        }
    }

    // =====================================
    // CREATE AUTOMATIC WRONG X SYMBOL
    // =====================================

    private void CreateWrongSymbol(int index)
    {
        RemoveWrongSymbol();

        GameObject selectedObject =
            GetSelectedObject(index);

        if (selectedObject == null ||
            xMaterial == null)
            return;

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerCamera == null)
        {
            Debug.LogWarning(
                "Assign Player Camera"
            );

            return;
        }

        Renderer[] renderers =
            GetSelectedRenderers(index);

        Bounds bounds = new Bounds(
            selectedObject.transform.position,
            Vector3.zero
        );

        bool boundsFound = false;

        foreach (Renderer rend in renderers)
        {
            if (rend == null ||
                !rend.gameObject.activeInHierarchy)
                continue;

            if (!boundsFound)
            {
                bounds = rend.bounds;
                boundsFound = true;
            }
            else
            {
                bounds.Encapsulate(rend.bounds);
            }
        }

        Vector3 right =
            playerCamera.transform.right;

        Vector3 up =
            playerCamera.transform.up;

        Vector3 forward =
            playerCamera.transform.forward;

        float frontDepth =
            Mathf.Abs(forward.x) * bounds.extents.x +
            Mathf.Abs(forward.y) * bounds.extents.y +
            Mathf.Abs(forward.z) * bounds.extents.z;

        Vector3 symbolPosition =
            bounds.center
            + right * xHorizontalOffset
            + up * xVerticalOffset
            - forward *
            (frontDepth + xForwardOffset);

        // CREATE X OBJECT

        wrongSymbol = new GameObject(
            "Automatic Wrong X Symbol"
        );

        wrongSymbol.transform.position =
            symbolPosition;

        wrongSymbol.transform.rotation =
            playerCamera.transform.rotation;

        wrongSymbol.layer = selectedObject.layer;

        float halfSize = xSize * 0.5f;

        // FIRST DIAGONAL

        CreateXLine(
            "X Line 1",
            new Vector3(-halfSize, halfSize, 0f),
            new Vector3(halfSize, -halfSize, 0f)
        );

        // SECOND DIAGONAL

        CreateXLine(
            "X Line 2",
            new Vector3(-halfSize, -halfSize, 0f),
            new Vector3(halfSize, halfSize, 0f)
        );

        // X WILL HIDE WITH THE DOOR

        wrongSymbol.transform.SetParent(
            selectedObject.transform,
            true
        );
    }

    // =====================================
    // CREATE X LINE RENDERER
    // =====================================

    private void CreateXLine(
        string lineName,
        Vector3 startPoint,
        Vector3 endPoint)
    {
        GameObject lineObject =
            new GameObject(lineName);

        lineObject.transform.SetParent(
            wrongSymbol.transform,
            false
        );

        lineObject.layer = wrongSymbol.layer;

        LineRenderer line =
            lineObject.AddComponent<LineRenderer>();

        line.sharedMaterial = xMaterial;

        line.useWorldSpace = false;
        line.positionCount = 2;

        line.SetPosition(0, startPoint);
        line.SetPosition(1, endPoint);

        line.startWidth = xLineWidth;
        line.endWidth = xLineWidth;

        line.startColor = xColor;
        line.endColor = xColor;

        line.numCapVertices = 8;
        line.numCornerVertices = 8;

        line.alignment = LineAlignment.View;
        line.sortingOrder = 200;

        line.shadowCastingMode =
            UnityEngine.Rendering
            .ShadowCastingMode.Off;

        line.receiveShadows = false;
    }

    // =====================================
    // REMOVE WRONG SYMBOL
    // =====================================

    public void RemoveWrongSymbol()
    {
        if (wrongSymbol != null)
        {
            wrongSymbol.SetActive(false);

            Destroy(wrongSymbol);

            wrongSymbol = null;
        }
    }

    // =====================================
    // GET SELECTED OBJECT
    // =====================================

    private GameObject GetSelectedObject(int index)
    {
        switch (index)
        {
            case 0:
                return option1;

            case 1:
                return option2;

            case 2:
                return option3;

            default:
                return null;
        }
    }

    // =====================================
    // GET ALL RENDERERS
    // =====================================

    private Renderer[] GetRenderers(
        GameObject option)
    {
        if (option == null)
            return new Renderer[0];

        return option.GetComponentsInChildren
            <Renderer>(true);
    }

    // =====================================
    // SAVE ORIGINAL COLORS
    // =====================================

    private Color[][] SaveOriginalColors(
        Renderer[] renderers)
    {
        Color[][] savedColors =
            new Color[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;

            Material[] materials =
                renderers[i].materials;

            savedColors[i] =
                new Color[materials.Length];

            for (int j = 0; j < materials.Length; j++)
            {
                savedColors[i][j] =
                    GetMaterialColor(materials[j]);
            }
        }

        return savedColors;
    }

    private Color GetMaterialColor(
        Material material)
    {
        if (material.HasProperty("_BaseColor"))
            return material.GetColor("_BaseColor");

        if (material.HasProperty("_Color"))
            return material.GetColor("_Color");

        return Color.white;
    }

    // =====================================
    // CHANGE DOOR COLOR
    // =====================================

    private void SetColor(
        int index,
        Color color)
    {
        Renderer[] renderers =
            GetSelectedRenderers(index);

        if (renderers == null)
            return;

        foreach (Renderer rend in renderers)
        {
            if (rend == null)
                continue;

            foreach (Material material in rend.materials)
            {
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor(
                        "_BaseColor",
                        color
                    );
                }

                if (material.HasProperty("_Color"))
                {
                    material.SetColor(
                        "_Color",
                        color
                    );
                }
            }
        }
    }

    private Renderer[] GetSelectedRenderers(
        int index)
    {
        switch (index)
        {
            case 0:
                return option1Renderers;

            case 1:
                return option2Renderers;

            case 2:
                return option3Renderers;

            default:
                return null;
        }
    }

    // =====================================
    // RESET ORIGINAL COLORS
    // =====================================

    private void ResetColors()
    {
        RestoreColors(
            option1Renderers,
            option1OriginalColors
        );

        RestoreColors(
            option2Renderers,
            option2OriginalColors
        );

        RestoreColors(
            option3Renderers,
            option3OriginalColors
        );
    }

    private void RestoreColors(
        Renderer[] renderers,
        Color[][] originalColors)
    {
        if (renderers == null ||
            originalColors == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null ||
                originalColors[i] == null)
                continue;

            Material[] materials =
                renderers[i].materials;

            for (int j = 0; j < materials.Length; j++)
            {
                if (j >= originalColors[i].Length)
                    continue;

                if (materials[j].HasProperty("_BaseColor"))
                {
                    materials[j].SetColor(
                        "_BaseColor",
                        originalColors[i][j]
                    );
                }

                if (materials[j].HasProperty("_Color"))
                {
                    materials[j].SetColor(
                        "_Color",
                        originalColors[i][j]
                    );
                }
            }
        }
    }

    // =====================================
    // INTERACTION CONTROL
    // =====================================

    public void EnableInteraction()
    {
        interactionEnabled = true;
    }

    public void DisableInteraction()
    {
        interactionEnabled = false;
    }

    // =====================================
    // CLEANUP
    // =====================================

    private void OnDestroy()
    {
        RemoveWrongSymbol();

        if (xMaterial != null)
        {
            Destroy(xMaterial);
        }
    }
}

using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(PlayableDirector), typeof(GameLoader))]
public sealed class AssessmentEndMenu : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private Sprite panelArt;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private double revealTime;

    private PlayableDirector director;
    private GameLoader loader;
    private GameObject menu;
    private Texture2D capsuleTexture;
    private Sprite capsule;

    private void Awake()
    {
        director = GetComponent<PlayableDirector>();
        loader = GetComponent<GameLoader>();
    }

    private void LateUpdate()
    {
        if (menu != null || director.state != PlayState.Playing || director.time < revealTime)
            return;

        Camera camera = viewCamera != null ? viewCamera : Camera.main;
        if (camera == null)
            return;

        ShowMenu(camera);
        director.Pause();
    }

    private void ShowMenu(Camera camera)
    {
        menu = new GameObject("Assessment Complete Menu", typeof(RectTransform),
            typeof(Canvas), typeof(GraphicRaycaster));
        menu.layer = 5;

        var rect = (RectTransform)menu.transform;
        Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f)
            forward = camera.transform.forward;
        forward.Normalize();
        rect.SetPositionAndRotation(camera.transform.position + forward * 2.6f - Vector3.up * 0.12f,
            Quaternion.LookRotation(forward, Vector3.up));
        rect.localScale = Vector3.one * 0.002f;
        rect.sizeDelta = new Vector2(900f, 390f);

        var canvas = menu.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 30;

        AddImage("Gold Panel", rect, Vector2.zero, rect.sizeDelta, panelArt, Color.white);
        CreateCapsule();
        AddButton(rect, "Replay", -202f, new Color(0.06f, 0.43f, 0.16f), loader.LoadScene);
        AddButton(rect, "Exit", 202f, new Color(0.62f, 0.07f, 0.05f), loader.ExitGame);
    }

    private void AddButton(RectTransform parent, string label, float x, Color color,
        UnityEngine.Events.UnityAction action)
    {
        Image rim = AddImage(label + " Gold Rim", parent, new Vector2(x, -4f),
            new Vector2(362f, 136f), capsule, new Color(1f, 0.73f, 0.2f));
        Image face = AddImage(label, rim.rectTransform, Vector2.zero, new Vector2(344f, 119f),
            capsule, color);
        face.raycastTarget = true;
        var hitbox = face.gameObject.AddComponent<BoxCollider>();
        hitbox.size = new Vector3(344f, 119f, 12f);

        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.92f, 0.65f);
        colors.pressedColor = new Color(0.79f, 0.74f, 0.57f);
        button.colors = colors;
        button.onClick.AddListener(action);

        var textObject = new GameObject(label + " Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = 5;
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(face.rectTransform, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        var text = textObject.GetComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = label;
        text.fontSize = 62f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(1f, 0.94f, 0.72f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
    }

    private static Image AddImage(string name, RectTransform parent, Vector2 position, Vector2 size,
        Sprite sprite, Color color)
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(Image));
        element.layer = 5;
        var rect = (RectTransform)element.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = element.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void CreateCapsule()
    {
        const int width = 192;
        const int height = 72;
        const float radius = height * 0.5f;
        capsuleTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        capsuleTexture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            byte shade = (byte)Mathf.Lerp(168, 255, (y + 0.5f) / height);
            for (int x = 0; x < width; x++)
            {
                float px = x + 0.5f;
                float dx = px - Mathf.Clamp(px, radius, width - radius);
                float dy = y + 0.5f - radius;
                float edge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                pixels[y * width + x] = new Color32(shade, shade, shade,
                    (byte)(255f * Mathf.Clamp01(edge + 0.5f)));
            }
        }
        capsuleTexture.SetPixels32(pixels);
        capsuleTexture.Apply(false, true);
        capsule = Sprite.Create(capsuleTexture, new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        if (menu != null) Destroy(menu);
        if (capsule != null) Destroy(capsule);
        if (capsuleTexture != null) Destroy(capsuleTexture);
    }
}

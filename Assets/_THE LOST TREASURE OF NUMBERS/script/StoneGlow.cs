using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class StoneGlow : MonoBehaviour
{
    [Header("Stone Object")]
    public GameObject stoneObject;

    [Header("Player Camera")]
    public Camera playerCamera;

    [Header("Outline Shader")]
    public Shader outlineShader;

    [Header("Scene View Settings")]
    public bool showInSceneView = true;
    public bool sceneViewFlipMaskY = true;

    [Header("Game View Mask Alignment")]
    public bool flipMaskY = true;

    [Header("Glow Settings")]
    [ColorUsage(false, true)]
    public Color glowColor = new Color(1f, 0.6f, 0.1f);

    [Range(1f, 10f)]
    public float outlineWidth = 2f;

    [Range(1f, 20f)]
    public float glowRadius = 6f;

    [Range(0f, 5f)]
    public float glowIntensity = 1.5f;

    [Header("Pulse Glow Settings")]
    public bool pulseGlow = true;

    public float pulseSpeed = 2f;

    public float minimumBrightness = 0.5f;

    public float maximumBrightness = 1.5f;

    [Header("Activation")]
    public bool glowOnStart = true;

    private Material outlineMaterial;
    private Material maskMaterial;

    private RenderTexture maskTexture;
    private RenderTexture sceneMaskTexture;

    private CommandBuffer commandBuffer;

    private Renderer[] stoneRenderers;

    private StoneGlowCameraHelper cameraHelper;

    private bool isGlowing;
    private bool initialized;

#if UNITY_EDITOR
    private StoneGlowCameraHelper sceneViewHelper;
#endif

    // =========================================
    // INITIALIZATION
    // =========================================

    void Awake()
    {
        if (stoneObject == null)
        {
            Debug.LogError("Assign Stone Object.");
            return;
        }

        if (playerCamera == null)
        {
            Debug.LogError("Assign Player Camera.");
            return;
        }

        if (outlineShader == null)
        {
            outlineShader =
                Shader.Find("Custom/StoneOutline");
        }

        if (outlineShader == null ||
            !outlineShader.isSupported)
        {
            Debug.LogError("Outline Shader not supported.");
            return;
        }

        Shader maskShader =
            Shader.Find("Unlit/Color");

        if (maskShader == null)
        {
            Debug.LogError("Mask Shader not found.");
            return;
        }

        outlineMaterial =
            new Material(outlineShader);

        maskMaterial =
            new Material(maskShader);

        maskMaterial.color = Color.white;

        stoneRenderers =
            stoneObject.GetComponentsInChildren<Renderer>(true);

        commandBuffer = new CommandBuffer();

        commandBuffer.name = "Stone Silhouette Mask";

        // Automatically attach helper to Player Camera.

        cameraHelper = playerCamera.gameObject
            .AddComponent<StoneGlowCameraHelper>();

        cameraHelper.stoneGlow = this;

        initialized = true;
    }

    void OnEnable()
    {
        if (glowOnStart)
            StartGlow();
    }

    // =========================================
    // SCENE VIEW CAMERA SUPPORT
    // =========================================

    void LateUpdate()
    {
#if UNITY_EDITOR

        if (!initialized)
            return;

        if (!showInSceneView)
        {
            RemoveSceneViewHelper();
            return;
        }

        SceneView sceneView =
            SceneView.lastActiveSceneView;

        if (sceneView == null ||
            sceneView.camera == null)
        {
            return;
        }

        Camera sceneCamera = sceneView.camera;

        // Handle Scene View camera changes.

        if (sceneViewHelper != null &&
            sceneViewHelper.gameObject !=
            sceneCamera.gameObject)
        {
            RemoveSceneViewHelper();
        }

        // Automatically attach Scene View helper.

        if (sceneViewHelper == null)
        {
            sceneViewHelper = sceneCamera.gameObject
                .AddComponent<StoneGlowCameraHelper>();

            sceneViewHelper.hideFlags =
                HideFlags.HideAndDontSave;

            sceneViewHelper.stoneGlow = this;
        }

        sceneViewHelper.enabled = true;

        // Refresh Scene View for pulse animation.

        if (isGlowing)
        {
            sceneView.Repaint();
        }

#endif
    }

    // =========================================
    // CREATE MASK TEXTURE
    // =========================================

    void CreateMaskTexture(
        ref RenderTexture texture,
        int width,
        int height)
    {
        if (texture != null)
        {
            if (texture.width == width &&
                texture.height == height &&
                texture.IsCreated())
            {
                return;
            }

            texture.Release();
            Destroy(texture);
        }

        texture = new RenderTexture(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32
        );

        texture.name = "Stone Glow Mask";

        texture.filterMode = FilterMode.Bilinear;

        texture.wrapMode = TextureWrapMode.Clamp;

        texture.antiAliasing = 1;

        texture.useMipMap = false;

        texture.Create();
    }

    // =========================================
    // RENDER STONE SILHOUETTE
    // =========================================

    void RenderStoneMask(
        Camera renderCamera,
        RenderTexture currentMask)
    {
        commandBuffer.Clear();

        commandBuffer.SetRenderTarget(currentMask);

        commandBuffer.SetViewport(
            new Rect(
                0,
                0,
                currentMask.width,
                currentMask.height
            )
        );

        commandBuffer.ClearRenderTarget(
            true,
            true,
            Color.black
        );

        // Use the currently rendering camera.

        Matrix4x4 viewMatrix =
            renderCamera.worldToCameraMatrix;

        Matrix4x4 projectionMatrix =
            GL.GetGPUProjectionMatrix(
                renderCamera.projectionMatrix,
                true
            );

        commandBuffer.SetViewProjectionMatrices(
            viewMatrix,
            projectionMatrix
        );

        foreach (Renderer rend in stoneRenderers)
        {
            if (rend == null ||
                !rend.enabled ||
                !rend.gameObject.activeInHierarchy)
            {
                continue;
            }

            int subMeshCount = 0;

            MeshFilter filter =
                rend.GetComponent<MeshFilter>();

            if (filter != null &&
                filter.sharedMesh != null)
            {
                subMeshCount =
                    filter.sharedMesh.subMeshCount;
            }

            SkinnedMeshRenderer skinned =
                rend as SkinnedMeshRenderer;

            if (skinned != null &&
                skinned.sharedMesh != null)
            {
                subMeshCount =
                    skinned.sharedMesh.subMeshCount;
            }

            for (int i = 0; i < subMeshCount; i++)
            {
                commandBuffer.DrawRenderer(
                    rend,
                    maskMaterial,
                    i,
                    0
                );
            }
        }

        RenderTexture previousTarget =
            RenderTexture.active;

        Graphics.ExecuteCommandBuffer(commandBuffer);

        RenderTexture.active = previousTarget;
    }

    // =========================================
    // RENDER OUTLINE AND PULSE
    // =========================================

    public void RenderGlow(
        RenderTexture source,
        RenderTexture destination,
        Camera renderCamera)
    {
        if (!initialized ||
            !isGlowing ||
            outlineMaterial == null ||
            commandBuffer == null ||
            renderCamera == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        bool isSceneCamera =
            renderCamera.cameraType == CameraType.SceneView;

        if (isSceneCamera && !showInSceneView)
        {
            Graphics.Blit(source, destination);
            return;
        }

        RenderTexture currentMask;

        // Separate textures for Game and Scene View.

        if (isSceneCamera)
        {
            CreateMaskTexture(
                ref sceneMaskTexture,
                source.width,
                source.height
            );

            currentMask = sceneMaskTexture;
        }
        else
        {
            CreateMaskTexture(
                ref maskTexture,
                source.width,
                source.height
            );

            currentMask = maskTexture;
        }

        RenderStoneMask(
            renderCamera,
            currentMask
        );

        // =====================================
        // SMOOTH PULSE ANIMATION
        // =====================================

        float brightness = glowIntensity;

        if (pulseGlow)
        {
            float pulse =
                (Mathf.Sin(
                    Time.unscaledTime * pulseSpeed
                ) + 1f) * 0.5f;

            brightness = glowIntensity * Mathf.Lerp(
                minimumBrightness,
                maximumBrightness,
                pulse
            );
        }

        outlineMaterial.SetTexture(
            "_MaskTex",
            currentMask
        );

        // Separate flip settings for both cameras.

        bool flipY = isSceneCamera
            ? sceneViewFlipMaskY
            : flipMaskY;

        outlineMaterial.SetFloat(
            "_FlipMaskY",
            flipY ? 1f : 0f
        );

        outlineMaterial.SetColor(
            "_GlowColor",
            glowColor
        );

        outlineMaterial.SetFloat(
            "_OutlineWidth",
            outlineWidth
        );

        outlineMaterial.SetFloat(
            "_GlowRadius",
            glowRadius
        );

        outlineMaterial.SetFloat(
            "_GlowIntensity",
            brightness
        );

        Graphics.Blit(
            source,
            destination,
            outlineMaterial
        );
    }

    // =========================================
    // START GLOW - TIMELINE SIGNAL
    // =========================================

    public void StartGlow()
    {
        if (!initialized)
            return;

        isGlowing = true;

#if UNITY_EDITOR
        SceneView.RepaintAll();
#endif
    }

    // =========================================
    // STOP GLOW - TIMELINE SIGNAL
    // =========================================

    public void StopGlow()
    {
        isGlowing = false;

#if UNITY_EDITOR
        SceneView.RepaintAll();
#endif
    }

    // =========================================
    // REMOVE SCENE VIEW HELPER
    // =========================================

#if UNITY_EDITOR

    void RemoveSceneViewHelper()
    {
        if (sceneViewHelper != null)
        {
            sceneViewHelper.stoneGlow = null;

            sceneViewHelper.enabled = false;

            Destroy(sceneViewHelper);

            sceneViewHelper = null;
        }
    }

#endif

    // =========================================
    // CLEANUP
    // =========================================

    void OnDisable()
    {
        StopGlow();

#if UNITY_EDITOR
        RemoveSceneViewHelper();
#endif
    }

    void OnDestroy()
    {
        if (cameraHelper != null)
        {
            cameraHelper.stoneGlow = null;

            cameraHelper.enabled = false;

            Destroy(cameraHelper);
        }

#if UNITY_EDITOR
        RemoveSceneViewHelper();
#endif

        if (commandBuffer != null)
        {
            commandBuffer.Release();
        }

        if (maskTexture != null)
        {
            maskTexture.Release();
            Destroy(maskTexture);
        }

        if (sceneMaskTexture != null)
        {
            sceneMaskTexture.Release();
            Destroy(sceneMaskTexture);
        }

        if (outlineMaterial != null)
        {
            Destroy(outlineMaterial);
        }

        if (maskMaterial != null)
        {
            Destroy(maskMaterial);
        }
    }
}

// =============================================
// AUTOMATIC CAMERA HELPER
// DO NOT CREATE A SEPARATE SCRIPT
// =============================================

[ExecuteAlways]
[ImageEffectAllowedInSceneView]
public class StoneGlowCameraHelper : MonoBehaviour
{
    public StoneGlow stoneGlow;

    private Camera renderCamera;

    void OnEnable()
    {
        renderCamera = GetComponent<Camera>();
    }

    void OnRenderImage(
        RenderTexture source,
        RenderTexture destination)
    {
        if (renderCamera == null)
        {
            renderCamera = GetComponent<Camera>();
        }

        if (stoneGlow != null &&
            stoneGlow.isActiveAndEnabled &&
            renderCamera != null)
        {
            stoneGlow.RenderGlow(
                source,
                destination,
                renderCamera
            );
        }
        else
        {
            Graphics.Blit(
                source,
                destination
            );
        }
    }
}
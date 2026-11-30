using UnityEngine;
using UnityEngine.Rendering;

// The Timeline enables this object only during the staircase sequence.
public sealed class StaircaseLightingMood : MonoBehaviour
{
    private AmbientMode previousMode;
    private Color previousAmbient;
    private float previousReflection;
    private Light[] directionalLights;
    private float[] previousIntensities;

    private void OnEnable()
    {
        previousMode = RenderSettings.ambientMode;
        previousAmbient = RenderSettings.ambientLight;
        previousReflection = RenderSettings.reflectionIntensity;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.46f, 0.38f, 0.26f);
        RenderSettings.reflectionIntensity = 0.25f;

        directionalLights = FindObjectsOfType<Light>();
        previousIntensities = new float[directionalLights.Length];
        for (int i = 0; i < directionalLights.Length; i++)
        {
            previousIntensities[i] = directionalLights[i].intensity;
            if (directionalLights[i].type == LightType.Directional)
                directionalLights[i].intensity *= 0.12f;
        }
    }

    private void OnDisable()
    {
        RenderSettings.ambientMode = previousMode;
        RenderSettings.ambientLight = previousAmbient;
        RenderSettings.reflectionIntensity = previousReflection;
        if (directionalLights == null) return;
        for (int i = 0; i < directionalLights.Length; i++)
        {
            if (directionalLights[i] != null && directionalLights[i].type == LightType.Directional)
                directionalLights[i].intensity = previousIntensities[i];
        }
    }
}

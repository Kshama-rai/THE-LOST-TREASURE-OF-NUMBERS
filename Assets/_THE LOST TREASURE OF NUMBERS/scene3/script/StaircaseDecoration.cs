using UnityEngine;

public sealed class StaircaseDecoration : MonoBehaviour
{
    public MeshFilter statueSource;
    public Transform originalDrum;
    private GameObject decoration;
    private Renderer[] drumRenderers;
    private bool[] drumVisibility;

    private void OnEnable()
    {
        if (decoration == null) Build();
        decoration.SetActive(true);
        if (originalDrum == null) return;
        drumRenderers = originalDrum.GetComponentsInChildren<Renderer>(true);
        drumVisibility = new bool[drumRenderers.Length];
        for (int i = 0; i < drumRenderers.Length; i++)
        {
            drumVisibility[i] = drumRenderers[i].enabled;
            drumRenderers[i].enabled = false;
        }
    }

    private void OnDisable()
    {
        if (drumRenderers == null) return;
        for (int i = 0; i < drumRenderers.Length; i++)
            if (drumRenderers[i] != null) drumRenderers[i].enabled = drumVisibility[i];
    }

    private Material Surface(string label, Color color, float metallic = 0f)
    {
        var material = new Material(Shader.Find("Standard"));
        material.name = label;
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", 0.22f);
        return material;
    }

    private GameObject Part(PrimitiveType shape, string label, Vector3 position,
        Vector3 scale, Material material, Vector3 rotation = default(Vector3))
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = label;
        part.transform.SetParent(decoration.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localEulerAngles = rotation;
        if (Application.isPlaying) Destroy(part.GetComponent<Collider>());
        else DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private void Build()
    {
        decoration = new GameObject("Staircase Shrine and Garden");
        decoration.transform.SetParent(transform, false);
        // Local origin sits at the foot of the existing staircase.
        decoration.transform.position = new Vector3(-0.195f, 0.9445f, -150.144f);
        var stone = Surface("Shrine sandstone", new Color(0.43f, 0.28f, 0.12f));
        var wood = Surface("Drum dark wood", new Color(0.24f, 0.085f, 0.025f));
        var brass = Surface("Aged brass", new Color(0.66f, 0.36f, 0.07f), 0.65f);
        var skin = Surface("Drum skin", new Color(0.79f, 0.65f, 0.39f));
        var leaf = Surface("Deep green leaves", new Color(0.16f, 0.32f, 0.045f));

        Part(PrimitiveType.Cube, "Shrine plinth", new Vector3(2.65f, 0.35f, -1.3f),
            new Vector3(2f, 0.7f, 1.1f), stone);
        if (statueSource != null && statueSource.sharedMesh != null)
        {
            var statue = new GameObject("Wall statue relief");
            statue.transform.SetParent(decoration.transform, false);
            statue.AddComponent<MeshFilter>().sharedMesh = statueSource.sharedMesh;
            var renderer = statue.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = statueSource.GetComponent<Renderer>().sharedMaterials;
            Bounds bounds = statueSource.sharedMesh.bounds;
            float size = 3.4f / Mathf.Max(bounds.size.y, 0.01f);
            statue.transform.localScale = Vector3.one * size;
            statue.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            statue.transform.localPosition = new Vector3(2.65f, 2.4f, -1.65f) - statue.transform.localRotation * (bounds.center * size);
        }

        Vector3 drum = new Vector3(-2.5f, 0f, 0.1f);
        Part(PrimitiveType.Sphere, "Wooden drum body", drum + Vector3.up * 0.65f,
            new Vector3(1.2f, 1.3f, 1.2f), wood);
        Part(PrimitiveType.Cylinder, "Drum top skin", drum + Vector3.up * 1.22f,
            new Vector3(1.05f, 0.035f, 1.05f), skin);
        Part(PrimitiveType.Cylinder, "Top brass rim", drum + Vector3.up * 1.16f,
            new Vector3(1.14f, 0.055f, 1.14f), brass);
        Part(PrimitiveType.Cylinder, "Bottom brass rim", drum + Vector3.up * 0.14f,
            new Vector3(0.94f, 0.055f, 0.94f), brass);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6f;
            Part(PrimitiveType.Cylinder, "Drum tension rope",
                drum + new Vector3(Mathf.Cos(angle) * 0.53f, 0.65f, Mathf.Sin(angle) * 0.53f),
                new Vector3(0.025f, 0.49f, 0.025f), brass);
        }

        // The flat procedural ivy/fern leaves were replaced by real photo plants with cutout (S6_Plants, made in the
        // editor by Tools > Scene 6 > 1.), so nothing is generated here any more.
        // Lag / flicker fix (Scene 6 restyle): no realtime lights here any more. The shrine and drum are lit by the
        // baked Scene 6 lights through the S6_LightProbes, no shadows, and the small parts are drawn as one batch.
        var batchable = new System.Collections.Generic.List<GameObject>();
        foreach (Renderer r in decoration.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) batchable.Add(r.gameObject);
        }
        if (Application.isPlaying && batchable.Count > 1)
            StaticBatchingUtility.Combine(batchable.ToArray(), decoration);
    }

    private static void AddLeaf(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<int> triangles, Vector3 root, Vector3 direction, float width)
    {
        Vector3 sideways = Vector3.Cross(direction.normalized, Vector3.forward).normalized * width;
        int start = vertices.Count;
        const int segments = 6;
        for (int segment = 0; segment <= segments; segment++)
        {
            float t = segment / (float)segments;
            float taper = Mathf.Sin(Mathf.PI * t);
            Vector3 midrib = root + direction * t + Vector3.forward * (taper * 0.045f);
            vertices.Add(midrib - sideways * taper);
            vertices.Add(midrib + Vector3.forward * 0.012f);
            vertices.Add(midrib + sideways * taper);
            if (segment == segments) continue;
            int row = start + segment * 3;
            for (int half = 0; half < 2; half++)
            {
                int a = row + half, b = a + 1, c = a + 3, d = a + 4;
                triangles.AddRange(new[] { a, c, b, b, c, d, b, c, a, d, c, b });
            }
        }
    }

    private void AddLight(string label, Vector3 position, Color color, float intensity)
    {
        var source = new GameObject(label);
        source.transform.SetParent(decoration.transform, false);
        source.transform.localPosition = position;
        var light = source.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 3.8f;
        light.renderMode = LightRenderMode.ForcePixel;
    }

    private void OnDestroy()
    {
        if (decoration == null) return;
        var materials = new System.Collections.Generic.HashSet<Material>();
        foreach (Renderer renderer in decoration.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in renderer.sharedMaterials)
                if (material != null && material.name != null &&
                    (material.name == "Shrine sandstone" || material.name == "Drum dark wood" ||
                    material.name == "Aged brass" || material.name == "Drum skin" ||
                    material.name == "Deep green leaves" || material.name == "Marigold flowers"))
                    materials.Add(material);
        foreach (Material material in materials)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
        foreach (MeshFilter filter in decoration.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.sharedMesh.name != "Curved fern and ivy leaves") continue;
            if (Application.isPlaying) Destroy(filter.sharedMesh);
            else DestroyImmediate(filter.sharedMesh);
        }
    }
}

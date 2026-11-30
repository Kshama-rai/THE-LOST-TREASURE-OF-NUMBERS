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

        var foliage = new GameObject("Fern and trailing ivy");
        foliage.transform.SetParent(decoration.transform, false);
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        for (int side = -1; side <= 1; side += 2)
        {
            // Broad ivy leaves hang forward of the masonry.
            for (int i = 0; i < 24; i++)
            {
                Vector3 centre = new Vector3(side * (2.55f + Mathf.Sin(i * 0.8f) * 0.15f),
                    5.65f - i * 0.13f, -0.65f);
                AddLeaf(vertices, triangles, centre,
                    new Vector3(side * (i % 2 == 0 ? 0.3f : -0.27f), -0.25f, 0.06f), 0.14f);
            }
            // Fern fronds carry paired, pointed leaflets along a curved stem.
            for (int frond = 0; frond < 7; frond++)
            {
                float angle = frond * 0.7f;
                Vector3 root = new Vector3(side * 2.55f, 0.05f, 0.5f);
                Vector3 reach = new Vector3(Mathf.Cos(angle) * 0.6f, 0.9f, Mathf.Sin(angle) * 0.5f);
                for (int pair = 1; pair <= 10; pair++)
                {
                    float t = pair / 11f;
                    Vector3 centre = root + reach * t - Vector3.up * (t * t * 0.3f);
                    float length = Mathf.Sin(t * Mathf.PI) * 0.28f;
                    for (int branch = -1; branch <= 1; branch += 2)
                        AddLeaf(vertices, triangles, centre,
                            new Vector3(branch * length, 0.07f, 0.045f), length * 0.23f);
                }
            }
        }
        var mesh = new Mesh { name = "Curved fern and ivy leaves" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var normals = new Vector3[vertices.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.forward;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        foliage.AddComponent<MeshFilter>().sharedMesh = mesh;
        foliage.AddComponent<MeshRenderer>().sharedMaterial = leaf;
        AddLight("Shrine amber light", new Vector3(2.65f, 2.4f, 0f), new Color(1f, 0.58f, 0.19f), 3.4f);
        AddLight("Drum warm light", new Vector3(-2.5f, 2f, 1f), new Color(1f, 0.73f, 0.4f), 2.2f);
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

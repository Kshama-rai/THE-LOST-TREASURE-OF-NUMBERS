using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class GuardianFireBowl : MonoBehaviour
{
    [SerializeField] private Material stone;
    [SerializeField] private Material gold;
    private Mesh mesh;

    private void OnEnable()
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var stoneFaces = new List<int>();
        var goldFaces = new List<int>();

        AddProfile(new[]
        {
            new Vector2(0.37f, 0f), new Vector2(0.37f, 0.08f),
            new Vector2(0.32f, 0.14f), new Vector2(0.32f, 0.20f),
            new Vector2(0.25f, 0.25f), new Vector2(0.21f, 0.95f),
            new Vector2(0.27f, 0.99f), new Vector2(0.31f, 1.04f),
            new Vector2(0.31f, 1.13f), new Vector2(0.26f, 1.18f),
            new Vector2(0.001f, 1.18f)
        }, 8, true, vertices, uv, stoneFaces);

        AddProfile(new[]
        {
            new Vector2(0.17f, 1.14f), new Vector2(0.23f, 1.19f),
            new Vector2(0.33f, 1.25f), new Vector2(0.42f, 1.35f),
            new Vector2(0.47f, 1.45f), new Vector2(0.49f, 1.48f),
            new Vector2(0.49f, 1.52f), new Vector2(0.45f, 1.54f),
            new Vector2(0.42f, 1.51f), new Vector2(0.39f, 1.42f),
            new Vector2(0.31f, 1.32f), new Vector2(0.22f, 1.27f),
            new Vector2(0.001f, 1.26f)
        }, 32, false, vertices, uv, goldFaces);

        mesh = new Mesh { name = "Guardian fire bowl", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(stoneFaces, 0);
        mesh.SetTriangles(goldFaces, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
        var meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterials = new[] { stone, gold };
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    private static void AddProfile(Vector2[] profile, int sides, bool square,
        List<Vector3> vertices, List<Vector2> uv, List<int> triangles)
    {
        Vector2[] bevel =
        {
            new Vector2(1f, 0.82f), new Vector2(0.82f, 1f),
            new Vector2(-0.82f, 1f), new Vector2(-1f, 0.82f),
            new Vector2(-1f, -0.82f), new Vector2(-0.82f, -1f),
            new Vector2(0.82f, -1f), new Vector2(1f, -0.82f)
        };
        int first = vertices.Count;
        for (int ring = 0; ring < profile.Length; ring++)
        {
            for (int side = 0; side <= sides; side++)
            {
                float angle = (side % sides) * 2f * Mathf.PI / sides;
                Vector2 point = square ? bevel[side % sides] : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vertices.Add(new Vector3(point.x * profile[ring].x, profile[ring].y, point.y * profile[ring].x));
                uv.Add(new Vector2((float)side / sides, profile[ring].y));
                if (ring == 0 || side == sides)
                    continue;

                int a = first + (ring - 1) * (sides + 1) + side;
                int b = a + sides + 1;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(b + 1);
                triangles.Add(a);
                triangles.Add(b + 1);
                triangles.Add(a + 1);
            }
        }
    }

    private void OnDisable()
    {
        if (mesh == null)
            return;

        GetComponent<MeshFilter>().sharedMesh = null;
        if (Application.isPlaying)
            Destroy(mesh);
        else
            DestroyImmediate(mesh);
        mesh = null;
    }
}

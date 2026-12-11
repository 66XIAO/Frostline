using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Flat-shaded geometry. Each static chunk uses one mesh and one material.
public sealed class SnowMesh
{
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Color32> colors = new List<Color32>();
    readonly List<int> indices = new List<int>();

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Color tint)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        colors.Add(tint); colors.Add(tint); colors.Add(tint);
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
    {
        Tri(a, b, c, tint);
        Tri(a, c, d, tint);
    }

    public void Taper(Vector3 p, float radius, float height, float topRadius, int sides, Color tint, float aspect = 1f)
    {
        for (int i = 0; i < sides; i++)
        {
            float a = 2 * Mathf.PI * i / sides, b = 2 * Mathf.PI * (i + 1) / sides;
            Vector3 v = new Vector3(Mathf.Cos(a), 0, aspect * Mathf.Sin(a));
            Vector3 w = new Vector3(Mathf.Cos(b), 0, aspect * Mathf.Sin(b));
            Vector3 top = p + Vector3.up * height;
            Quad(p + w * radius, p + v * radius, top + v * topRadius, top + w * topRadius, tint);
            if (topRadius > 0) Tri(top, top + w * topRadius, top + v * topRadius, tint);
        }
    }

    public GameObject Bake(string name, Material material, Transform parent)
    {
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
}

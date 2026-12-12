using UnityEngine;

// Flat-shaded geometry. Each static chunk uses one mesh and one material.
public sealed class SnowMesh
{
    public readonly AlpineGeometry Surface=new AlpineGeometry(AlpineGeometry.Fine);
    public void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint)=>Surface.Triangle(a,b,c,tint);

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
    {
        // At the two tips of a lens of ice a pair of corners coincide. Split the
        // opposite edge instead of generating an entire row of zero-area faces.
        if(a==d) {
            var half=(b+c)*.5f;
            Tri(a,b,half,tint);Tri(a,half,c,tint);
        } else if(b==c) {
            var half=(a+d)*.5f;
            Tri(a,b,half,tint);Tri(half,b,d,tint);
        } else {
            Tri(a,b,c,tint);Tri(a,c,d,tint);
        }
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
        var mesh = Surface.Build(name);
        if(mesh.vertexCount>0)mesh.UploadMeshData(true);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
}

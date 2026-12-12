using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A single recipe describes both levels. Sample the curved surfaces themselves:
// increasing the linear resolution tenfold multiplies every patch's area count by 100.
public sealed class AlpineGeometry
{
    public const int Fine = 10;
    readonly int detail;
    readonly List<Vector3> points = new List<Vector3>();
    readonly List<Color32> paint = new List<Color32>();
    readonly List<int> faces = new List<int>();

    public AlpineGeometry(int resolution) { detail = resolution; }
    public int TriangleCount => faces.Count / 3;

    int Vertex(Vector3 p, Color c) {
        points.Add(p);
        paint.Add(c);
        return points.Count - 1;
    }
    void Tri(int a, int b, int c) {
        faces.Add(a); faces.Add(b); faces.Add(c);
    }
    // Rings share vertices right across the meridian. Fan caps have one real pole each.
    void Close(int first, int n, int rows, int bottom, int top) {
        for (int i = 0; i < n; i++) {
            int a = first + i, b = first + (i + 1) % n;
            Tri(bottom, b, a);
            for (int j = 1; j < rows; j++, a += n, b += n) {
                Tri(a, b, b + n);
                Tri(a, b + n, a + n);
            }
            Tri(top, a, b);
        }
    }

    public void Ellipsoid(Vector3 center, Vector3 radii, Color color, int sides = 8, int belts = 3) {
        int first = points.Count, n = sides * detail, rows = belts * detail;
        for (int j = 1; j <= rows; j++) {
            float latitude = Mathf.PI * (j / (rows + 1f) - .5f);
            float h = Mathf.Sin(latitude), r = Mathf.Cos(latitude);
            for (int i = 0; i < n; i++) {
                float angle = 2 * Mathf.PI * i / n;
                var normal = new Vector3(r * Mathf.Cos(angle), h, -r * Mathf.Sin(angle));
                Vertex(center + Vector3.Scale(normal, radii), color);
            }
        }
        Close(first, n, rows, Vertex(center - Vector3.up*radii.y, color), Vertex(center + Vector3.up*radii.y, color));
    }

    // Rounded shoulders and fluted, scalloped edges on snow-loaded boughs.
    public void Rail(Vector3 a, Vector3 b, float start, float end, Color c, int sides = 6, float flutes = 0) {
        Vector3 axis = (b-a).normalized;
        Vector3 right = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 front = Vector3.Cross(axis, right);
        int first = points.Count, n = sides * detail, rows = detail * 2;
        for (int j = 0; j < rows; j++) {
            float t = j / (rows - 1f);
            float radius = Mathf.Lerp(start, end, t) * (1 - .09f * Mathf.Pow(Mathf.Abs(2*t-1), 12));
            var center = Vector3.Lerp(a, b, t);
            for (int i = 0; i < n; i++) {
                float angle = 2 * Mathf.PI * i / n;
                float wave = flutes * (.64f*Mathf.Cos(7*angle) + .36f*Mathf.Sin(13*angle + t*2));
                var radial = right * Mathf.Cos(angle) + front * Mathf.Sin(angle);
                Vertex(center + radial * (radius*(1+wave)) - axis * (radius * wave * .55f), c);
            }
        }
        Close(first, n, rows, Vertex(a, c), Vertex(b, c));
    }

    // Map each face to the rounded box. Optional camber turns the ends of skis and runners up.
    public void Block(Vector3 center, Vector3 size, Color c, float roll = 0, float camber = 0) {
        var q = Quaternion.Euler(0, 0, roll);
        var half = size * .5f;
        float radius = Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .42f;
        Vector3 core = half - Vector3.one * radius;
        for (int face = 0; face < 6; face++) {
            int axis = face % 3, sign = face < 3 ? 1 : -1;
            for (int j = 0; j <= detail; j++)
            for (int i = 0; i <= detail; i++) {
                Vector3 p = Vector3.zero;
                p[axis] = sign;
                p[(axis+1)%3] = sign * (2f*i/detail - 1);
                p[(axis+2)%3] = 2f*j/detail - 1;
                p = Vector3.Scale(half,p);
                var inner = Vector3.Min(core, Vector3.Max(-core, p));
                p = inner + (p-inner).normalized * radius;
                if (camber != 0) {
                    float z = p.z / half.z;
                    p.y += camber * (z > 0 ? 1 : .27f) * Mathf.Pow(Mathf.Abs(z), 8);
                }
                int k = Vertex(center + q*p, c);
                if (i == 0 || j == 0) continue;
                int prev = k - detail - 1;
                Tri(prev-1, prev, k); Tri(prev-1, k, k-1);
            }
        }
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color) {
        if(Vector3.Cross(b-a,c-a).sqrMagnitude<=1e-18f)return;
        for(int row=0;row<=detail;row++)
        for(int col=0;col<=detail-row;col++) {
            float u=col/(float)detail,v=row/(float)detail;
            int k=Vertex(a+(b-a)*u+(c-a)*v,color);
            if(col==detail-row)continue;
            int next=k+detail+1-row;
            Tri(k,k+1,next);
            if(col+1<detail-row)Tri(k+1,next+1,next);
        }
    }

    public Mesh Build(string name) {
        var mesh = new Mesh { name = name, indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        if(points.Count==0)return mesh;
        mesh.SetVertices(points);
        mesh.SetColors(paint);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}

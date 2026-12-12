using UnityEngine;

// Geometry shared by the skier, course furniture and landmarks.
public static class AlpineArt
{
    public static readonly Color Ink = new Color(.12f,.21f,.29f), Amber = new Color(1,.65f,.15f),
        Red = new Color(.94f,.23f,.15f), Teal = new Color(.03f,.54f,.55f), Snow = new Color(.95f,.98f,1);

    public static void Beam(this SnowMesh m, Vector3 a, Vector3 b, float r, float end, Color c, int sides=8)
    {
        m.Surface.Rail(a,b,r,end,c,sides);
    }

    // The old 12 × 7 quad oval submitted 168 triangles including collapsed pole pairs.
    // Keep that reference count but close the refined surface with proper pole fans.
    public static Mesh Billow(Color color,bool close) {
        var shape=new AlpineGeometry(close?AlpineGeometry.Fine:1);
        shape.Ellipsoid(Vector3.zero,Vector3.one,color,12,7);
        return shape.Build("Powder billow");
    }

    public static Transform Skier(Material mat,Transform parent)
    {
        return AlpineModels.Place("Racer",mat,parent,Vector3.zero);
    }
}

using System;
using UnityEngine;

// The importer retains extremal vertices around each moving bone. Sampling this
// small set follows animated flippers and paws without baking meshes on a phone.
public sealed class RiderSole : MonoBehaviour
{
    [Serializable] public struct Influence { public int bone; public Vector3 offset; public float weight; }
    [Serializable] public struct Vertex { public Influence a,b,c,d; }
    public Transform[] bones;
    public Vertex[] vertices;
    Matrix4x4[] matrices;
    readonly Vector3[] low = new Vector3[9];

    public float ExtraLift(AlpineCourse course, Transform root, Vector3 origin, Quaternion rotation)
    {
        if (matrices == null) matrices = new Matrix4x4[bones.Length];
        Matrix4x4 toLocal = root.worldToLocalMatrix;
        for (int i=0; i<bones.Length; i++) matrices[i]=toLocal*bones[i].localToWorldMatrix;
        for (int i=0; i<low.Length; i++) low[i].y=float.PositiveInfinity;
        Vector3 Point(Influence v) => matrices[v.bone].MultiplyPoint3x4(v.offset)*v.weight;
        foreach (var v in vertices) {
            var p = Point(v.a);
            if (v.b.weight>0) p+=Point(v.b);
            if (v.c.weight>0) p+=Point(v.c);
            if (v.d.weight>0) p+=Point(v.d);
            if (p.y>.5f) continue;
            int column=p.x<-.25f?0:p.x>.25f?2:1, row=p.z<-.45f?0:p.z>.45f?2:1;
            int index=row*3+column;
            if (p.y<low[index].y) low[index]=p;
        }
        float correction=0;
        bool nearLip=course.IsSheer(origin.z) && Mathf.Abs(course.LipDistance(origin.z))<4;
        foreach (var v in low) {
            if (float.IsInfinity(v.y)) continue;
            var p=origin+rotation*v;
            if (nearLip && (course.LipDistance(origin.z)<0)!=(course.LipDistance(p.z)<0)) continue;
            correction=Mathf.Max(correction,course.SnowHeight(p.x,p.z)-p.y);
        }
        return correction;
    }
}

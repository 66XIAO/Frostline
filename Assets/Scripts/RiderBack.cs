using UnityEngine;

// The sagittal section of the imported torso. Each endpoint follows the same
// four-bone skinning as the visible triangle, including bending in a jump.
public sealed class RiderBack : MonoBehaviour
{
    [System.Serializable] public struct Edge { public int a,b; public float t; }
    [System.Serializable] public struct Segment { public Edge from,to; }
    public RiderSole.Vertex[] vertices;
    public Segment[] section;
    public Transform[] bones;
    Matrix4x4[] matrices;
    Vector3[] points;

    public Vector3 Surface(Transform root,Vector3 spine,float station)
    {
        if(points==null){points=new Vector3[vertices.Length];matrices=new Matrix4x4[bones.Length];}
        var inverse=root.worldToLocalMatrix;
        for(int i=0;i<bones.Length;i++)matrices[i]=inverse*bones[i].localToWorldMatrix;
        Vector3 Weighted(RiderSole.Influence v)=>matrices[v.bone].MultiplyPoint3x4(v.offset)*v.weight;
        for(int i=0;i<vertices.Length;i++){
            var v=vertices[i];
            var p=Weighted(v.a);
            if(v.b.weight>0)p+=Weighted(v.b);
            if(v.c.weight>0)p+=Weighted(v.c);
            if(v.d.weight>0)p+=Weighted(v.d);
            points[i]=p;
        }
        Vector3 Point(Edge e)=>Vector3.LerpUnclamped(points[e.a],points[e.b],e.t);
        Vector3 best=spine;
        float nearest=float.PositiveInfinity;
        foreach(var segment in section){
            var a=Point(segment.from);var b=Point(segment.to);
            var p=Vector3.Lerp(a,b,Mathf.InverseLerp(a.z,b.z,station));
            float gap=Mathf.Abs(station-p.z);
            if(gap>nearest+.001f || (Mathf.Abs(nearest-gap)<=.001f && p.y<=best.y))continue;
            best=p;nearest=gap;
        }
        return best;
    }
}

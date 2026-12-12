using System;
using UnityEngine;

static class SnowDetailCheck
{
    public static void Geometry() {
        foreach(int sides in new[]{4,5,8}){
            var m=new SnowMesh();
            m.Beam(Vector3.zero,Vector3.up,.1f,.06f,Color.white,sides);
            if(m.Surface.TriangleCount!=4*sides*100)throw new Exception("Beam triangle budget");
        }
        var ice=new SnowMesh();
        Vector3 p=Vector3.right,q=Vector3.forward;
        ice.Quad(Vector3.zero,q,p,Vector3.zero,Color.white);
        ice.Quad(Vector3.zero,q,q,p,Color.white);
        var tips=ice.Surface.Build("Ice caps");
        try {
            var v=tips.vertices;var tris=tips.triangles;
            if(tris.Length!=400*3)throw new Exception("Ice cap triangle budget");
            for(int i=0;i<tris.Length;i+=3) {
                var a=v[tris[i]];
                if(!(Vector3.Cross(v[tris[i+1]]-a,v[tris[i+2]]-a).y>0))
                    throw new Exception("Collapsed or reversed ice cap");
            }
        } finally { UnityEngine.Object.DestroyImmediate(tips); }
        var high=AlpineArt.Billow(Color.white,true);
        var low=AlpineArt.Billow(Color.white,false);
        try {
            if(low.triangles.Length!=3*168 || high.triangles.Length!=3*16800)
                throw new Exception("Avalanche triangle budget");
        } finally {
            UnityEngine.Object.DestroyImmediate(high);
            UnityEngine.Object.DestroyImmediate(low);
        }
    }

    public static void Stream(AlpineCourse course,Transform root,Action<bool,string> check) {
        course.SetResort(false);
        foreach(int at in new[]{0,80,216,644,980,2399,2401,4803,0}) {
            int origin=at/AlpineCourse.Cycle*AlpineCourse.Cycle;
            float z=at-origin;
            course.Stream(origin,z);
            int fine=0,coarse=0;
            foreach(var part in root.GetComponentsInChildren<MeshFilter>()) {
                if(part.name!="Piste surface")continue;
                var mesh=part.sharedMesh;
                if(mesh.GetIndexCount(0)==368*100*3)fine++;
                else if(mesh.GetIndexCount(0)==368*3)coarse++;
                else throw new Exception("Unexpected snow face count");
            }
            check(fine>=4 && fine<=6 && coarse+fine==90,"Bounded near snow at "+at+" m");
            float x=course.Center(z);
            check(!float.IsNaN(course.SnowHeight(x,z)) && Mathf.Abs(course.SnowHeight(x,z)-course.Ground(x,z))<.01f,
                "Finite snow on the centre line at "+at+" m");
        }
    }
}

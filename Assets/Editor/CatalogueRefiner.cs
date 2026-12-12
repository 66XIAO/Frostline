using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Operate after the FBX basis conversion. Files stay small and editable, and no phone
// builds this lattice at launch. Only the project's single-material, vertex-painted meshes
// enter this path. Skinned imports and independently authored resort packs are excluded.
public static class CatalogueRefiner
{
    const int N=AlpineGeometry.Fine;
    const int Samples=(N+1)*(N+2)/2;

    sealed class Corner {
        public Vector3 sum,normal;
        public bool hard;
    }

    public static void Refine(Mesh mesh,string name) {
        var points=mesh.vertices;
        var paint=mesh.colors32;
        var input=mesh.triangles;
        if(input.Length==0 || input.Length%3!=0 || paint.Length!=points.Length || mesh.subMeshCount!=1)
            throw new InvalidOperationException("Expected one painted surface on "+name);

        // Unity's split normals duplicate points. Estimate a common tangent plane from
        // the angle-weighted incident faces, without rounding boxes and sharp profiles.
        var shared=new Dictionary<Vector3,Corner>();
        var corners=new Corner[points.Length];
        for(int i=0;i<points.Length;i++) {
            if(!shared.TryGetValue(points[i],out var corner))shared.Add(points[i],corner=new Corner());
            corners[i]=corner;
        }
        var faceNormals=new Vector3[input.Length/3];
        for(int f=0;f<input.Length;f+=3) {
            int a=input[f],b=input[f+1],c=input[f+2];
            Vector3 cross=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
            float area=cross.magnitude;
            if(!(area>1e-12f) || float.IsInfinity(area))throw new InvalidOperationException("Invalid source face on "+name);
            var normal=faceNormals[f/3]=cross/area;
            void Accumulate(int i,int j,int k) {
                float dot=Vector3.Dot(points[j]-points[i],points[k]-points[i]);
                corners[i].sum+=normal*Mathf.Atan2(area,dot);
            }
            Accumulate(a,b,c);Accumulate(b,c,a);Accumulate(c,a,b);
        }
        foreach(var corner in shared.Values)corner.normal=corner.sum.normalized;
        for(int i=0;i<input.Length;i++) {
            var corner=corners[input[i]];
            if(Vector3.Dot(corner.normal,faceNormals[i/3])<.84f)corner.hard=true;
        }
        // The underside and the sled's eleven breakaway groups are contact references.
        bool contact=name=="RaceSkis" || name=="RescueSled";
        var refined=new Vector3[faceNormals.Length*Samples];
        var normals=new Vector3[refined.Length];
        var colors=new Color32[refined.Length];
        var triangles=new int[input.Length*N*N];
        int vertex=0,index=0;
        for(int f=0;f<input.Length;f+=3) {
            int a=input[f],b=input[f+1],c=input[f+2];
            Vector3 pa=points[a],pb=points[b],pc=points[c],flat=faceNormals[f/3];
            Vector3 Normal(int i)=>corners[i].hard?flat:corners[i].normal;
            Vector3 na=Normal(a),nb=Normal(b),nc=Normal(c);
            Color ca=paint[a],cb=paint[b],cc=paint[c];
            bool uniform=paint[a].Equals(paint[b]) && paint[b].Equals(paint[c]);
            for(int row=0;row<=N;row++)
            for(int col=0;col<=N-row;col++) {
                float u=(N-row-col)/(float)N,v=col/(float)N,w=row/(float)N;
                Vector3 p=pa*u+pb*v+pc*w;
                // Phong tessellation. A hard corner contributes zero displacement on
                // every incident patch, so sharp edges stay welded on both sides.
                if(!contact) {
                    var move=Vector3.zero;
                    if(!corners[a].hard)move+=u*na*Vector3.Dot(pa-p,na);
                    if(!corners[b].hard)move+=v*nb*Vector3.Dot(pb-p,nb);
                    if(!corners[c].hard)move+=w*nc*Vector3.Dot(pc-p,nc);
                    p+=.46f*move;
                }
                int k=vertex++;
                refined[k]=p;
                normals[k]=(u*na+v*nb+w*nc).normalized;
                colors[k]=uniform?paint[a]:(Color32)(ca*u+cb*v+cc*w);
                if(col==N-row)continue;
                int next=k+N+1-row;
                triangles[index++]=k;triangles[index++]=k+1;triangles[index++]=next;
                if(col+1==N-row)continue;
                triangles[index++]=k+1;triangles[index++]=next+1;triangles[index++]=next;
            }
        }
        if(vertex!=refined.Length || index!=triangles.Length)throw new InvalidOperationException("Incomplete grid "+name);
        mesh.Clear(false);
        mesh.indexFormat=vertex>65535?IndexFormat.UInt32:IndexFormat.UInt16;
        mesh.vertices=refined; mesh.colors32=colors; mesh.normals=normals; mesh.triangles=triangles;
        mesh.RecalculateBounds();
    }
}

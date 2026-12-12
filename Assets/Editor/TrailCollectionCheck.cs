using System;
using UnityEditor;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Independent mesh counts include both caps and every sub-part. No renderer statistics
// or scene instance counts enter the multiplier.
public static class TrailCollectionCheck
{
    [MenuItem("Frostline/Verify public catalogue")]
    public static void Run() {
        CheckImports();
        int total=0;
        foreach(var group in new[]{TrailCollection.Equipment,TrailCollection.Companions,TrailCollection.Landscape})
        foreach(string key in group) {
            Mesh basic=null, fine=null;
            try {
                basic=TrailCollection.Make(key,1);
                fine=TrailCollection.Make(key,AlpineGeometry.Fine);
                int source=Check(basic), result=Check(fine);
                if(result!=source*100)throw new Exception($"{key} has {result} triangles, expected {source*100}");
                total+=result;
            } finally {
                if(basic)UnityEngine.Object.DestroyImmediate(basic);
                if(fine)UnityEngine.Object.DestroyImmediate(fine);
            }
        }
        Debug.Log($"Public catalogue, one of each mesh: {total/100} → {total} triangles");
    }

    static void CheckImports() {
        // Recorded from the triangulated source files before Unity runs the postprocessor.
        var expected=new Dictionary<string,int>();
        var lines=File.ReadAllLines(Path.Combine(Application.dataPath,"..","Art","catalogue-triangles.csv"));
        for(int row=1;row<lines.Length;row++) {
            var cells=lines[row].Split(',');
            int original=int.Parse(cells[2]), target=int.Parse(cells[3]);
            if(original<=0 || target!=original*100)throw new Exception("Invalid reference for "+cells[1]);
            expected.Add(cells[0]+"/"+cells[1],target);
        }
        int total=0,count=expected.Count;
        foreach(var name in new[]{"AlpineCollection","RidingKit"}) {
            var asset=Resources.Load<GameObject>(name);
            if(!asset)throw new Exception("Missing FBX "+name);
            foreach(var part in asset.GetComponentsInChildren<MeshFilter>(true)) {
                string id=name+"/"+part.name;
                if(!expected.TryGetValue(id,out var target))throw new Exception("Unexpected or duplicate "+id);
                int actual=Check(part.sharedMesh);
                if(actual!=target)throw new Exception($"{id} has {actual} triangles, expected {target}");
                expected.Remove(id);
                total+=actual;
            }
        }
        if(expected.Count!=0 || count==0)throw new Exception("Missing meshes "+string.Join(", ",expected.Keys));
        Debug.Log($"FBX catalogue, {count} meshes: {total/100} → {total} triangles");
    }

    static int Check(Mesh mesh) {
        var v=mesh.vertices;
        var tris=mesh.triangles;
        if(tris.Length==0 || tris.Length%3!=0 || mesh.colors32.Length!=v.Length || mesh.normals.Length!=v.Length)
            throw new Exception("Incomplete surface: "+mesh.name);
        for(int i=0;i<tris.Length;i+=3) {
            var a=v[tris[i]];
            var normal=Vector3.Cross(v[tris[i+1]]-a,v[tris[i+2]]-a);
            if(!(normal.sqrMagnitude>1e-21f) || float.IsInfinity(normal.sqrMagnitude))
                throw new Exception($"Invalid triangle {i/3} in {mesh.name}");
        }
        return tris.Length/3;
    }

    public static void CheckSound(string name) {
        var clip=Resources.Load<AudioClip>("Audio/"+name);
        if(clip) {
            if(clip.samples<1200)throw new Exception("Short audio: "+name);
            return;
        }
        var generated=TrailSound.Create(name);
        try {
            var buffer=new float[generated.samples];
            if(!generated.GetData(buffer,0) || !Array.Exists(buffer,x=>Math.Abs(x)>.005f))
                throw new Exception("Empty generated audio: "+name);
        } finally { UnityEngine.Object.DestroyImmediate(generated); }
    }
}

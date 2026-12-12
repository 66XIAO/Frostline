using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The exchange files contain game-space positions, normals and sRGB paint. All models
// are editable in Blender without installing a runtime importer or shipping a duplicate.
public static class CatalogueExport
{
    [MenuItem("Frostline/Export Blender catalogue")]
    public static void Write() {
        TrailCollectionCheck.Run();
        string root=Path.GetFullPath("Builds/AlpineMeshes");
        Directory.CreateDirectory(root);
        var files=new List<string>();
        void Export(Mesh mesh,string group,string name) {
            var vertices=mesh.vertices;
            var normals=mesh.normals;
            var colors=mesh.colors32;
            var indices=mesh.triangles;
            string file=group+"-"+name+".flm";
            using(var w=new BinaryWriter(File.Create(Path.Combine(root,file)))) {
                void Vector(Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
                w.Write(0x314d4c46); // FLM1
                w.Write(vertices.Length);w.Write(indices.Length);
                for(int i=0;i<vertices.Length;i++) {
                    Vector(vertices[i]);Vector(normals[i]);
                    var c=colors[i];
                    w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);
                }
                foreach(int i in indices)w.Write(i);
            }
            files.Add(file);
        }
        foreach(string source in new[]{"AlpineCollection","RidingKit"})
            foreach(var part in Resources.Load<GameObject>(source).GetComponentsInChildren<MeshFilter>(true))
                Export(part.sharedMesh,source,part.name);
        void Shapes(string group,string[] names) {
            foreach(var name in names){
                var mesh=TrailCollection.Make(name,AlpineGeometry.Fine);
                try { Export(mesh,group,name); }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
        Shapes("Outfit",TrailCollection.Equipment);
        Shapes("Companions",TrailCollection.Companions);
        Shapes("Scenery",TrailCollection.Landscape);
        File.WriteAllLines(Path.Combine(root,"catalogue.txt"),files);
        Debug.Log($"Wrote {files.Count} editable surfaces to {root}");
    }
}

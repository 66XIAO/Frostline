using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class AlpineModels
{
    static Dictionary<string, Mesh> models;

    static bool originalOutfit;
    static Mesh jacket,helmet;

    // The authored torso includes a separate cream head shell, goggles and helmet.
    // Split the painted islands once, preserving the source mesh for future reimports.
    public static Mesh UpperBody(bool head) {
        var source=Get("RaceTorso");
        if(!originalOutfit)return head?Get("RaceHelmet"):source;
        if(jacket && helmet)return head?helmet:jacket;
        var positions=source.vertices;
        var normals=source.normals;
        var colors=source.colors32;
        var triangles=source.triangles;
        var groups=new[]{new List<int>(),new List<int>()};
        for(int i=0;i<triangles.Length;i+=3) {
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            float y=(positions[a].y+positions[b].y+positions[c].y)/3;
            var tint=colors[a];
            bool shell=y>1.34f && tint.r>219 && tint.g>170 && tint.b>122;
            var group=groups[y>1.43f || shell?1:0];
            group.Add(a);group.Add(b);group.Add(c);
        }
        var split=new SurfaceParts(positions,normals,colors);
        jacket=split.Take(groups[0],"RaceTorso",Vector3.zero);
        helmet=split.Take(groups[1],"RaceHelmet",Vector3.zero);
        return head?helmet:jacket;
    }

    // One source index can be used by many triangles in a fragment. Remap each
    // referenced vertex once per group, preserving distinct paint and normal seams.
    internal sealed class SurfaceParts {
        readonly Vector3[] positions,normals;
        readonly Color32[] colors;
        readonly int[] map;
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> shading=new List<Vector3>();
        readonly List<Color32> paint=new List<Color32>();
        readonly List<int> used=new List<int>();

        public SurfaceParts(Vector3[] positions,Vector3[] normals,Color32[] colors) {
            this.positions=positions;
            this.normals=normals;
            this.colors=colors;
            map=new int[positions.Length];
        }

        // Consumes the index list, which is local to the caller's split operation.
        public Mesh Take(List<int> group,string label,Vector3 centre) {
            vertices.Clear();shading.Clear();paint.Clear();used.Clear();
            for(int i=0;i<group.Count;i++){
                int k=group[i];
                if(map[k]==0){
                    vertices.Add(positions[k]-centre);shading.Add(normals[k]);paint.Add(colors[k]);
                    used.Add(k);
                    map[k]=vertices.Count;
                }
                group[i]=map[k]-1;
            }
            foreach(int k in used)map[k]=0;
            var mesh=new Mesh{name=label,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);mesh.SetColors(paint);mesh.SetNormals(shading);mesh.SetTriangles(group,0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public static Mesh Get(string name)
    {
        if (models == null) {

            var index = new Dictionary<string, Mesh>();
            foreach (var path in new[]{"AlpineCollection","RidingKit","ResortScenery"}) {
                if(path=="ResortScenery" && !AnimalRig.LegacyPacks)continue;
                var catalogue=Resources.Load<GameObject>(path);
                if (!catalogue) continue;
                foreach(var part in catalogue.GetComponentsInChildren<MeshFilter>(true))
                    if (part.sharedMesh) index[part.name] = part.sharedMesh;
            }
            // A partial outfit must not render two heads, or leave the skier headless.
            originalOutfit = System.Array.TrueForAll(TrailCollection.Equipment,
                key => key=="RaceHelmet" || key=="RaceScarf" || index.ContainsKey(key));
            if (!originalOutfit)
                foreach (var piece in TrailCollection.Equipment) index.Remove(piece);
            models = index;
        }
        if (models.TryGetValue(name,out var mesh) && mesh) return mesh;
        bool far = name.EndsWith("Far",System.StringComparison.Ordinal);
        bool near = name.EndsWith("Near",System.StringComparison.Ordinal);
        string key = far || near ? name.Substring(0,name.Length-(far?3:4)) : name;
        mesh = TrailCollection.Make(key, far || name=="Racer" ? 1 : AlpineGeometry.Fine);
        mesh.name = name;
        return models[name] = mesh;
    }

    public static Transform Place(string model, Material material, Transform parent, Vector3 joint)
    {
        var part = new GameObject(model);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = joint;
        part.AddComponent<MeshFilter>().sharedMesh = model=="RaceTorso" || model=="RaceHelmet"
            ?UpperBody(model=="RaceHelmet"):Get(model);
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }
}

// Keep one combined draw for distant sectors. Up close, share catalogue meshes between
// instances instead of copying hundreds of thousands of vertices every time we stream.
public sealed class SectorScenery
{
    readonly List<SectorDetail.Item> items=new List<SectorDetail.Item>();
    readonly List<CombineInstance> far=new List<CombineInstance>();
    public void Add(string model, Vector3 p, Vector3 scale, float yaw=0) {
        var rotation=Quaternion.Euler(0,yaw,0);
        var low=AlpineModels.Get(model+"Far");
        items.Add(new SectorDetail.Item { position=p,rotation=rotation,scale=scale,
            high=AlpineModels.Get(model+"Near"),low=low });
        far.Add(new CombineInstance { mesh=low, transform=Matrix4x4.TRS(p,rotation,scale) });
    }
    public SectorDetail Attach(GameObject chunk,Material material) {
        var combined=new Mesh { name="Distant sector", indexFormat=IndexFormat.UInt32 };
        combined.CombineMeshes(far.ToArray(),true,true);
        combined.UploadMeshData(true);
        var detail=chunk.AddComponent<SectorDetail>();
        detail.Init(items,combined,material);
        return detail;
    }
}

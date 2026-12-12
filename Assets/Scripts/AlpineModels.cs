using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class AlpineModels
{
    static Dictionary<string, Mesh> models;

    public static bool OriginalOutfit { get; private set; }

    public static Mesh Get(string name)
    {
        if (models == null) {

            var index = new Dictionary<string, Mesh>();
            foreach (var path in new[]{"AlpineCollection","ResortScenery","RidingKit"}) {
                var catalogue=Resources.Load<GameObject>(path);
                if (!catalogue) continue;
                foreach(var part in catalogue.GetComponentsInChildren<MeshFilter>(true))
                    if (part.sharedMesh) index[part.name] = part.sharedMesh;
            }
            // A partial outfit must not render two heads, or leave the skier headless.
            OriginalOutfit = System.Array.TrueForAll(TrailCollection.Equipment,
                key => key=="RaceHelmet" || key=="RaceScarf" || index.ContainsKey(key));
            if (!OriginalOutfit)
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
        part.AddComponent<MeshFilter>().sharedMesh = Get(model);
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

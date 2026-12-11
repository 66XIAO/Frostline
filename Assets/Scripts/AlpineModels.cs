using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class AlpineModels
{
    static Dictionary<string, Mesh> models;

    public static Mesh Get(string name)
    {
        if (models == null) {

            var index = new Dictionary<string, Mesh>();
            foreach (var path in new[]{"AlpineCollection","ResortScenery","RidingKit"}) {
                var catalogue=Resources.Load<GameObject>(path);
                foreach(var part in catalogue.GetComponentsInChildren<MeshFilter>(true))
                    index.Add(part.name,part.sharedMesh);
            }
            models = index;
        }
        return models[name];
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

// All instances of static furniture in a sector share one draw call at each detail level.
public sealed class SectorScenery
{
    readonly List<CombineInstance> near = new List<CombineInstance>(), far = new List<CombineInstance>();
    public void Add(string model, Vector3 p, Vector3 scale, float yaw=0)
    {
        var pose = Matrix4x4.TRS(p,Quaternion.Euler(0,yaw,0),scale);
        near.Add(new CombineInstance { mesh=AlpineModels.Get(model+"Near"), transform=pose });
        far.Add(new CombineInstance { mesh=AlpineModels.Get(model+"Far"), transform=pose });
    }
    public SectorDetail Attach(GameObject chunk,Material material)
    {
        var part = new GameObject("Sector furniture");
        part.transform.SetParent(chunk.transform,false);
        var filter = part.AddComponent<MeshFilter>();
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        var detail = chunk.AddComponent<SectorDetail>();
        detail.Init(chunk.GetComponent<MeshFilter>().sharedMesh,filter,Combine(near),Combine(far));
        return detail;
    }
    static Mesh Combine(List<CombineInstance> instances)
    {
        var mesh = new Mesh { name="Sector scenery", indexFormat=IndexFormat.UInt32 };
        mesh.CombineMeshes(instances.ToArray(),true,true);
        mesh.UploadMeshData(true);
        return mesh;
    }
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

public sealed class RiderImport : AssetPostprocessor
{
    const string RiderShaderPath = "Assets/Resources/Rider.shader";
    static bool IsRider(string path) => path.StartsWith("Assets/Resources/Riders/", StringComparison.Ordinal) &&
                                        path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

    [CollectImportedDependencies(typeof(ModelImporter), 1)]
    public static string[] CollectRiderDependencies(string path) => IsRider(path) ? new[] { RiderShaderPath } : null;

    void OnPreprocessModel()
    {
        if (!IsRider(assetPath)) return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Legacy;
        importer.importAnimation = true;
        importer.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        bool yeti = assetPath.EndsWith("yeti.fbx", StringComparison.Ordinal);
        ModelImporterClipAnimation Take(string name, int end) => new ModelImporterClipAnimation {
            name = name, takeName = yeti ? name : "PenguinRig|" + name, firstFrame = 0, lastFrame = end
        };
        importer.clipAnimations = yeti ?
            new[] {Take("Jump",36), Take("Pose_Quad_Stand",1)} :
            new[] {Take("Slide",30), Take("Boost",30), Take("SteerLeft",30), Take("SteerRight",30), Take("Flap",18)};
    }
    public override uint GetVersion() => 9;

    void OnPostprocessModel(GameObject root)
    {
        if (!IsRider(assetPath)) return;
        RiderBackImport.Bake(root,assetPath.EndsWith("yeti.fbx",StringComparison.Ordinal));
        var contacts=root.AddComponent<RiderSole>();
        var bones=new List<Transform>();
        var probes=new List<RiderSole.Vertex>();
        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
            if (skin.name.StartsWith("Acc_") || skin.name.StartsWith("Prop_")) continue;
            var mesh=skin.sharedMesh;
            var weights=mesh.boneWeights;
            if (weights.Length==0) continue;
            var points=mesh.vertices; var bind=mesh.bindposes; var joints=skin.bones;
            int[] indices=Array.ConvertAll(joints,joint=>{
                int id=bones.IndexOf(joint);
                if (id<0) { id=bones.Count; bones.Add(joint); }
                return id;
            });
            var keep=new HashSet<int>();
            // Extreme points per bone stay representative when the limb rotates.
            for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) for(int z=-1;z<=1;z++) {
                if(x==0 && y==0 && z==0) continue;
                var axis=new Vector3(x,y,z);
                var best=new int[joints.Length]; Array.Fill(best,-1);
                for(int i=0;i<points.Length;i++) {
                    int bone=weights[i].boneIndex0, previous=best[bone];
                    if(previous<0 || Vector3.Dot(points[i]-points[previous],axis)>0) best[bone]=i;
                }
                foreach(int i in best) if(i>=0) keep.Add(i);
            }
            foreach(int i in keep) {
                var w=weights[i];
                RiderSole.Influence Bind(int bone,float weight)=>weight<=0?default:
                    new RiderSole.Influence{bone=indices[bone],offset=bind[bone].MultiplyPoint3x4(points[i]),weight=weight};
                probes.Add(new RiderSole.Vertex{a=Bind(w.boneIndex0,w.weight0),b=Bind(w.boneIndex1,w.weight1),
                    c=Bind(w.boneIndex2,w.weight2),d=Bind(w.boneIndex3,w.weight3)});
            }
        }
        contacts.bones=bones.ToArray(); contacts.vertices=probes.ToArray();
    }

    void OnPostprocessMaterial(Material material)
    {
        if (!IsRider(assetPath)) return;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(RiderShaderPath);
        if (!shader)
        {
            context.LogImportError("Missing Frostline rider shader at " + RiderShaderPath);
            return;
        }
        var color = material.color;
        var texture = material.mainTexture;
        material.shader = shader;
        material.color = color;
        material.mainTexture = texture;
    }
}

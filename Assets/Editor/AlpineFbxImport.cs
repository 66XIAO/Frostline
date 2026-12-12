using System;
using UnityEditor;
using UnityEngine;

// Convert the Blender catalogue into shared meshes in game metres with joint-local origins.
public sealed class AlpineFbxImport : AssetPostprocessor
{
    const string Source = "Assets/Resources/AlpineCollection.fbx";

    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        if (assetPath != Source && assetPath != "Assets/Resources/ResortScenery.fbx" && assetPath != "Assets/Resources/RidingKit.fbx") return;
        var importer = (ModelImporter)assetImporter;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.isReadable = true; // Streamed scenery is combined into two meshes per sector.
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.meshCompression = ModelImporterMeshCompression.Off;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (assetPath != Source && assetPath != "Assets/Resources/ResortScenery.fbx" && assetPath != "Assets/Resources/RidingKit.fbx") return;
        Vector3 Point(string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.position;
            throw new InvalidOperationException("Missing FBX axis " + name);
        }
        Vector3 origin = Point("BasisO");
        var basis = Matrix4x4.identity;
        basis.SetColumn(0, Point("BasisX") - origin);
        basis.SetColumn(1, Point("BasisY") - origin);
        basis.SetColumn(2, Point("BasisZ") - origin);
        basis.SetColumn(3, new Vector4(origin.x,origin.y,origin.z,1));
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = filter.sharedMesh;
            var toGame = basis.inverse * filter.transform.localToWorldMatrix;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var normalMatrix = toGame.inverse.transpose;
            for (int i = 0; i < vertices.Length; i++) {
                vertices[i] = toGame.MultiplyPoint3x4(vertices[i]);
                normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            if (toGame.determinant < 0) {
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3) {
                    int first = triangles[i];
                    triangles[i] = triangles[i+1];
                    triangles[i+1] = first;
                }
                mesh.triangles = triangles;
            }
            if(assetPath==Source || assetPath=="Assets/Resources/RidingKit.fbx")
                CatalogueRefiner.Refine(mesh,filter.name);
            else mesh.RecalculateBounds();
        }
    }
}
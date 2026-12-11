using UnityEngine;
using UnityEngine.Rendering;

// Four small light-space masks keep the free animals independent at long distances.
// DrawRenderer uses Unity's animated skin buffers and honours every equipment toggle.
[RequireComponent(typeof(Camera))]
public sealed class RideShadows : MonoBehaviour
{
    public const int TileSize = 192;
    const int Count = 4;
    static readonly int BasisU = Shader.PropertyToID("_RideShadowU");
    static readonly int BasisV = Shader.PropertyToID("_RideShadowV");
    static readonly int LightAxis = Shader.PropertyToID("_RideShadowL");
    static readonly int Boxes = Shader.PropertyToID("_RideShadowBoxes");
    static readonly int CurrentBox = Shader.PropertyToID("_RideCasterBox");
    static readonly int ShadowAtlas = Shader.PropertyToID("_RideShadowAtlas");
    static readonly int Strength = Shader.PropertyToID("_RideShadowStrength");

    readonly Renderer[][] parts = new Renderer[Count][];
    readonly int[][] subMeshes = new int[Count][];
    readonly Vector4[] boxes = new Vector4[Count];
    MountainWeather weather;
    Material mask;
    CommandBuffer commands;
    public RenderTexture Atlas { get; private set; }

    public void Initialize(Transform rider, MountainEncounters animals, MountainWeather lighting)
    {
        weather = lighting;
        Transform[] roots = { rider, animals.AnimalRoot(0), animals.AnimalRoot(1), animals.Sled };
        for (int i = 0; i < Count; i++) {
            parts[i] = roots[i].GetComponentsInChildren<Renderer>(true);
            subMeshes[i] = new int[parts[i].Length];
            for (int j = 0; j < parts[i].Length; j++) {
                var part = parts[i][j];
                Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.GetComponent<MeshFilter>()?.sharedMesh;
                subMeshes[i][j] = mesh ? mesh.subMeshCount : 0;
            }
        }
        mask = new Material(Resources.Load<Shader>("RideShadowMask"));
        Atlas = new RenderTexture(Count * TileSize, TileSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) {
            name = "Rider and companion silhouettes", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        commands = new CommandBuffer { name = "Animated snow shadows" };
    }

    void OnPreCull()
    {
        if (commands == null) return;
        if (!Atlas.IsCreated()) Atlas.Create();
        Vector3 light = weather.KeyDirection;
        // Bound the length at the horizon, where direct daylight is already faint.
        light.y = Mathf.Max(.26f, light.y);
        light.Normalize();
        Vector3 u = Vector3.Cross(Vector3.up, light);
        if (u.sqrMagnitude < .0001f) u = Vector3.right;
        u.Normalize();
        Vector3 v = Vector3.Cross(light, u);
        commands.Clear();
        commands.SetRenderTarget(Atlas);
        commands.ClearRenderTarget(false, true, Color.clear);
        commands.SetGlobalVector(BasisU, u);
        commands.SetGlobalVector(BasisV, v);
        commands.SetGlobalVector(LightAxis, light);
        for (int i = 0; i < Count; i++) {
            Bounds bounds = new Bounds();
            bool visible = false;
            foreach (var part in parts[i]) {
                if (!part.enabled || !part.gameObject.activeInHierarchy) continue;
                if (visible) bounds.Encapsulate(part.bounds);
                else { bounds = part.bounds; visible = true; }
            }
            if (!visible) { boxes[i] = Vector4.zero; continue; }
            float radius = Mathf.Max(.6f, bounds.extents.magnitude + .12f);
            Vector3 center = bounds.center;
            boxes[i] = new Vector4(Vector3.Dot(center,u), Vector3.Dot(center,v), Vector3.Dot(center,light), .5f/radius);
            commands.SetViewport(new Rect(i*TileSize, 0, TileSize, TileSize));
            commands.SetGlobalVector(CurrentBox, boxes[i]);
            for (int j = 0; j < parts[i].Length; j++) {
                var part = parts[i][j];
                if (!part.enabled || !part.gameObject.activeInHierarchy) continue;
                for (int sub = 0; sub < subMeshes[i][j]; sub++)
                    commands.DrawRenderer(part, mask, sub, 0);
            }
        }
        commands.SetGlobalVectorArray(Boxes, boxes);
        commands.SetGlobalFloat(Strength, Mathf.Lerp(.24f,.52f,weather.Daylight) * Mathf.Lerp(1,.48f,weather.Wind));
        var previous = RenderTexture.active;
        Graphics.ExecuteCommandBuffer(commands);
        RenderTexture.active = previous;
        Shader.SetGlobalTexture(ShadowAtlas, Atlas);
    }

    void OnDestroy()
    {
        commands?.Release();
        if (mask) Destroy(mask);
        if (Atlas) { Atlas.Release(); Destroy(Atlas); }
    }
}

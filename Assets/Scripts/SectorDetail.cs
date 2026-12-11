using UnityEngine;

public sealed class SectorDetail : MonoBehaviour
{
    MeshFilter filter;
    Mesh ground, near, far;
    public void Init(Mesh terrain, MeshFilter target, Mesh high, Mesh low)
    {
        ground=terrain;filter=target;near=high;far=low;
    }
    public void SetNear(bool close)
    {
        Mesh wanted=close?near:far;
        if(filter.sharedMesh!=wanted)filter.sharedMesh=wanted;
    }
    void OnDestroy(){Destroy(ground);Destroy(near);Destroy(far);}
}

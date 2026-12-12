using UnityEngine;
using UnityEngine.Rendering;

// Four rows of 2 m cells. The near mesh samples the exact two original triangles in each
// cell. Never bilinearly blend across the diagonal or across the two sides of a cliff.
public sealed class SnowPatch
{
    public const int Rows=4, Columns=46;
    const int Cells=Rows*Columns;
    struct Cell {
        public Vector3 a,b,c,d;
        public Color32 color;
    }
    readonly Cell[] cells=new Cell[Cells];
    int count;
    readonly float middle;
    MeshFilter filter;
    Mesh coarse, fine;

    public SnowPatch(float startZ){middle=startZ+Rows;}
    public void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color paint) {
        cells[count++]=new Cell{a=a,b=b,c=c,d=d,color=paint};
    }

    // Reuse upload buffers on the main thread. Only active patches retain a GPU copy.
    sealed class Buffers {
        public readonly Vector3[] positions;
        public readonly Color32[] paint;
        public readonly int[] indices;
        public Buffers(int step) {
            int stride=step+1;
            positions=new Vector3[Cells*stride*stride];
            paint=new Color32[positions.Length];
            indices=new int[Cells*step*step*6];
            int k=0;
            for(int cell=0;cell<Cells;cell++)
            for(int j=0;j<step;j++)
            for(int i=0;i<step;i++){
                int a=(cell*stride+j)*stride+i;
                indices[k++]=a;indices[k++]=a+stride;indices[k++]=a+stride+1;
                indices[k++]=a;indices[k++]=a+stride+1;indices[k++]=a+1;
            }
        }
    }
    static readonly Buffers Simple=new Buffers(1), Corduroy=new Buffers(AlpineGeometry.Fine);

    public static Vector3 Sample(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u,float v) =>
        v>=u ? (1-v)*a+(v-u)*b+u*c : (1-u)*a+(u-v)*d+v*c;

    Mesh Build(int step) {
        var buffer=step==1?Simple:Corduroy;
        int k=0;
        foreach(var cell in cells) {
            for(int j=0;j<=step;j++)
            for(int i=0;i<=step;i++) {
                buffer.positions[k]=Sample(cell.a,cell.b,cell.c,cell.d,i/(float)step,j/(float)step);
                // Narrow tracks from the piste groomer follow the actual curve of the trail.
                var c=cell.color;
                if(step>1 && (i&1)==1) {
                    c.r=(byte)(c.r*.954f);
                    c.g=(byte)(c.g*.972f);
                    c.b=(byte)(c.b*.988f);
                }
                buffer.paint[k++]=c;
            }
        }
        var result=new Mesh {name=step==1?"Piste":"Groomed piste",indexFormat=IndexFormat.UInt16,
            vertices=buffer.positions,colors32=buffer.paint,triangles=buffer.indices};
        result.RecalculateNormals();
        result.UploadMeshData(true);
        return result;
    }

    public void Attach(Transform parent,Material material) {
        if(count!=Cells)throw new System.InvalidOperationException("Incomplete snow patch");
        var go=new GameObject("Piste surface");
        go.transform.SetParent(parent,false);
        filter=go.AddComponent<MeshFilter>();
        filter.sharedMesh=coarse=Build(1);
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
    }
    public void Update(float localZ) {
        bool near=Mathf.Abs(middle-localZ)<=22;
        if(near && !fine)filter.sharedMesh=fine=Build(AlpineGeometry.Fine);
        if(!near && fine) {
            filter.sharedMesh=coarse;
            Object.Destroy(fine);
            fine=null;
        }
    }
    public void Dispose(){Object.Destroy(coarse);if(fine)Object.Destroy(fine);}
}

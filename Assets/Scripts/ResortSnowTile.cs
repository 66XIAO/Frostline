using UnityEngine;

// Chairlift uses the opposite diagonal to the original mountain. One detailed GPU
// mesh is shared by all three translations of a tile and lives only near the skier.
public sealed class ResortSnowTile
{
    readonly int width,height;
    readonly Vector3[] points,normals;
    readonly Color32[] colors;
    readonly Mesh coarse;
    readonly MeshFilter[] copies=new MeshFilter[3];
    Mesh fine;
    public ResortSnowTile(int w,int h,Vector3[] points,Vector3[] normals,Color32[] colors,Mesh mesh) {
        width=w; height=h;
        this.points=points; this.normals=normals; this.colors=colors;
        coarse=mesh;
    }
    public void Register(int copy,MeshFilter filter) {copies[copy+1]=filter;}

    Mesh Refine() {
        const int n=AlpineGeometry.Fine;
        int w=(width-1)*n+1,h=(height-1)*n+1;
        var vertices=new Vector3[w*h];
        var lighting=new Vector3[w*h];
        var paint=new Color32[w*h];
        var indices=new int[(w-1)*(h-1)*6];
        int k=0;
        for(int j=0;j<h;j++)
        for(int i=0;i<w;i++) {
            int x=Mathf.Min(width-2,i/n),z=Mathf.Min(height-2,j/n);
            float u=(i-x*n)/(float)n,v=(j-z*n)/(float)n;
            int source=z*width+x,at=j*w+i;
            int a=source,b=a+1,c=a+width,d=c+1;
            Vector3 Interpolate(Vector3[] p)=>u+v<=1?p[a]+u*(p[b]-p[a])+v*(p[c]-p[a]):
                p[d]+(1-u)*(p[c]-p[d])+(1-v)*(p[b]-p[d]);
            vertices[at]=Interpolate(points);
            lighting[at]=Interpolate(normals).normalized;
            Color color=Color.Lerp(Color.Lerp(colors[a],colors[b],u),Color.Lerp(colors[c],colors[d],u),v);
            paint[at]=(i&1)==0?color:color*.973f;
            if(i==w-1 || j==h-1)continue;
            indices[k++]=at; indices[k++]=at+w; indices[k++]=at+1;
            indices[k++]=at+w; indices[k++]=at+w+1; indices[k++]=at+1;
        }
        var mesh=new Mesh{name="Chairlift groomed snow",vertices=vertices,normals=lighting,colors32=paint,triangles=indices};
        mesh.UploadMeshData(true);
        return mesh;
    }

    public void Update(float x,float z) {
        bool keep=false;
        for(int i=0;i<copies.Length;i++) {
            var shift=(i-1)*ChairliftMountain.SectionStep;
            bool near=x-shift.x>=points[0].x-30 && x-shift.x<=points[width-1].x+30 &&
                      z-shift.z>=points[0].z-25 && z-shift.z<=points[points.Length-1].z+25;
            if(near && !fine)fine=Refine();
            var wanted=near?fine:coarse;
            if(copies[i].sharedMesh!=wanted)copies[i].sharedMesh=wanted;
            keep|=near;
        }
        if(!keep)Dispose();
    }
    public void Dispose(){
        if(fine)Object.Destroy(fine);
        fine=null;
    }
}

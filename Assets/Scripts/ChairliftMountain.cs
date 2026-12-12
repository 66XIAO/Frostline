using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// Linked copies of the original mountain; physics and rendering use the same snow triangles.
public sealed class ChairliftMountain : MonoBehaviour
{
    const int Step=5, XMin=-420, ZMin=-980, StartZ=-670;
    public const int RunLength=1100;
    const int FirstRow=-100, LastRow=FirstRow+RunLength, BlendStart=880;
    public static readonly Vector3 SectionStep=new Vector3(-60,-490,RunLength);
    int columns,rows;
    float[] heights;
    Mesh[] models;
    readonly List<Mesh> snowTiles=new List<Mesh>();
    readonly List<ResortSnowTile> snowDetail=new List<ResortSnowTile>();
    readonly List<(float z,MeshFilter part,Mesh low,Mesh high)> trailDetail=new List<(float,MeshFilter,Mesh,Mesh)>();
    int detailCell=int.MinValue;
    public void Stream(float z){
        int cell=Mathf.FloorToInt(z/8);
        if(cell==detailCell)return;
        detailCell=cell;
        float x=TrailCenter(z);
        foreach(var tile in snowDetail)tile.Update(x,z);
        foreach(var item in trailDetail){
            Mesh wanted=Mathf.Abs(z-item.z)<36?item.high:item.low;
            if(item.part.sharedMesh!=wanted)item.part.sharedMesh=wanted;
        }
    }
    readonly List<Batch> batches=new List<Batch>();
    public readonly List<AlpineCourse.Solid> solids=new List<AlpineCourse.Solid>();
    readonly Plane[] planes=new Plane[6];
    Camera chase;
    Material scenery;
    sealed class Batch {
        public Mesh mesh;
        public Bounds bounds;
        public Matrix4x4[] poses;
    }
    static float NativeCenter(float z)=>55+(140-(z+StartZ))*46/860;
    static int Section(float z)=>Mathf.FloorToInt((z-FirstRow)/RunLength);
    static float Blend(float z)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(BlendStart,LastRow,z));
    public static float TrailCenter(float z){
        int section=Section(z);float row=z-section*RunLength;
        float village=Mathf.Clamp01(1-Mathf.Abs(row-813)/104);
        float approach=NativeCenter(row)-12*Mathf.SmoothStep(0,1,village);
        return section*SectionStep.x+Mathf.Lerp(approach,NativeCenter(row-RunLength)+SectionStep.x,Blend(row));
    }

    float NativeHeight(float x,float z){
        float gx=Mathf.Clamp((x-XMin)/Step,0,columns-1), gz=Mathf.Clamp((z+StartZ-ZMin)/Step,0,rows-1);
        int i=Mathf.Min((int)gx,columns-2), j=Mathf.Min((int)gz,rows-2), a=j*columns+i;
        float u=gx-i,v=gz-j;
        // Three.PlaneGeometry uses the diagonal joining the upper-right and lower-left vertices.
        if(u+v<=1)return heights[a]+u*(heights[a+1]-heights[a])+v*(heights[a+columns]-heights[a]);
        float d=heights[a+columns+1];
        return d+(1-u)*(heights[a+columns]-d)+(1-v)*(heights[a+1]-d);
    }
    float RowHeight(float x,float z){
        float first=NativeHeight(x,z);
        if(z<=BlendStart)return first;
        return Mathf.Lerp(first,NativeHeight(x-SectionStep.x,z-RunLength)+SectionStep.y,Blend(z));
    }
    public float Height(float x,float z){
        int section=Section(z);x-=section*SectionStep.x;z-=section*RunLength;
        if(z<=BlendStart)return NativeHeight(x,z)+section*SectionStep.y;
        float left=XMin+Mathf.Floor((x-XMin)/Step)*Step,back=Mathf.Floor(z/Step)*Step;
        float u=(x-left)/Step,v=(z-back)/Step;
        float b=RowHeight(left+Step,back),c=RowHeight(left,back+Step);
        return section*SectionStep.y+(u+v<=1
            ? (1-u-v)*RowHeight(left,back)+u*b+v*c
            : (u+v-1)*RowHeight(left+Step,back+Step)+(1-u)*c+(1-v)*b);
    }
    public void Load(Camera camera){
        chase=camera;
        scenery=Resources.Load<Material>("ChairliftMaterial");
        var data=AnimalRig.LegacyPacks?Resources.Load<TextAsset>("ChairliftMountain"):null;
        if(!data){BuildValley();return;}
        if(!scenery) {
            scenery=new Material(Resources.Load<Shader>("SnowColor")){enableInstancing=SystemInfo.supportsInstancing};
            ownsMaterial=true;
        }
        using(var reader=new BinaryReader(new MemoryStream(data.bytes))){
            if(reader.ReadInt32()!=0x31524d43)throw new InvalidDataException("Chairlift mountain format");
            columns=reader.ReadInt32();rows=reader.ReadInt32();
            if(columns<2 || rows<(LastRow+StartZ-ZMin)/Step+1 ||
                (long)columns*rows>reader.BaseStream.Length/5)
                throw new InvalidDataException("Invalid height field dimensions");
            heights=new float[columns*rows];
            for(int i=0;i<heights.Length;i++)heights[i]=reader.ReadSingle();
            BuildSnow(reader.ReadBytes(heights.Length));
            models=new Mesh[reader.ReadInt32()];
            for(int i=0;i<models.Length;i++)models[i]=ReadMesh(reader);
            ReadBatches(reader);
            int count=reader.ReadInt32();
            for(int i=0;i<count;i++){
                Vector3 center=Vector(reader),size=Vector(reader);center.z-=StartZ;
                float yaw=reader.ReadSingle()*Mathf.Rad2Deg;
                float anchorX=reader.ReadSingle(),anchorZ=reader.ReadSingle()-StartZ;
                center.y+=Height(anchorX,anchorZ)-NativeHeight(anchorX,anchorZ);
                for(int copy=-1;copy<=1;copy++)
                    solids.Add(new AlpineCourse.Solid(center+copy*SectionStep,size,yaw));
            }
        }
    }
    // Retain Height(), the original five-metre diagonal and the section translation.
    // Both ends of the height field have enough padding for the blend beyond the village.
    void BuildValley() {
        columns=157; rows=279;
        heights=new float[columns*rows];
        var shades=new byte[heights.Length];
        for(int j=0;j<rows;j++)for(int i=0;i<columns;i++) {
            float z=ZMin-StartZ+j*Step,x=XMin+i*Step;
            float lane=Mathf.Abs(x-TrailCenter(z));
            float ridge=Mathf.Max(0,lane-16);
            float rock=.58f+.15f*Mathf.Sin(z*.042f+x*.08f)+.19f*Mathf.Sin(z*.023f);
            heights[j*columns+i]=333+SectionStep.y*z/RunLength+3*Mathf.Sin(z*.032f)+
                1.2f*Mathf.Sin(z*.077f)+ridge*rock;
            shades[j*columns+i]=(byte)Mathf.Clamp(245-1.65f*ridge+8*Mathf.Sin(x*.2f+z*.4f),96,255);
        }
        BuildSnow(shades);
        var mat=new Material(Resources.Load<Shader>("SnowColor")){enableInstancing=SystemInfo.supportsInstancing};
        scenery=mat;
        ownsMaterial=true;
        var rng=new System.Random(4007);
        void Place(string id,float x,float z,float scale,bool solid=false,float lift=-.14f) {
            var point=new Vector3(x,Height(x,z)+lift,z);
            var low=AlpineModels.Get(id+"Far");
            var high=AlpineModels.Get(id+"Near");
            for(int copy=-1;copy<=1;copy++) {
                var piece=AlpineModels.Place(id+"Far",mat,transform,point+copy*SectionStep);
                trailDetail.Add((piece.localPosition.z,piece.GetComponent<MeshFilter>(),low,high));
                piece.localScale=Vector3.one*scale;
                if(!solid)continue;
                var box=high.bounds;
                solids.Add(new AlpineCourse.Solid(piece.localPosition+box.center*scale,
                    box.size*scale+Vector3.up*3,0));
            }
        }
        var cable=new SnowMesh();
        Vector3 Anchor(float z){
            float x=TrailCenter(z)+16;
            return new Vector3(x+2,Height(x,z)+7.86f,z);
        }
        for(int z=FirstRow;z<LastRow;z+=10) {
            float mid=TrailCenter(z);
            for(int side=-1;side<=1;side+=2) {
                float offset=rng.Next(21,54);
                Place(rng.Next(2)==0?"SnowFir":"SnowSpruce",mid+side*offset,z,rng.Next(5,12));
            }
            if(z%50==0) {
                Place("LiftTower",mid+16,z,1);
                var a=Anchor(z);var b=Anchor(z+50);
                var hanger=(a+b)*.5f;
                cable.Beam(a,b,.047f,.047f,AlpineArt.Ink,5);
                Place("LiftCabin",hanger.x,hanger.z,1,false,hanger.y-Height(hanger.x,hanger.z)-2.34f);
            }
            if(z%100==0)Place("SummitChalet",mid-20,z,1,false,1.2f);
        }
        var line=cable.Bake("Valley chairlift",mat,transform);
        snowTiles.Add(line.GetComponent<MeshFilter>().sharedMesh);
        for(int copy=-1;copy<=1;copy+=2)
            Object.Instantiate(line,transform,false).transform.localPosition=copy*SectionStep;
        Place("BaseChalet",33,815,1,true,.48f);
    }
    bool ownsMaterial;
    static Vector3 Vector(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    static Mesh ReadMesh(BinaryReader r){
        int count=r.ReadInt32(),indexCount=r.ReadInt32();
        var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color32[count];
        for(int i=0;i<count;i++){
            vertices[i]=Vector(r);normals[i]=Vector(r);
            colors[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
        }
        var indices=new int[indexCount];
        for(int i=0;i<indexCount;i++)indices[i]=r.ReadInt32();
        var mesh=new Mesh{name="Chairlift Kit geometry",
            indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16,
            vertices=vertices,normals=normals,colors32=colors,triangles=indices};
        mesh.UploadMeshData(true);
        return mesh;
    }
    void BuildSnow(byte[] shades){
        var snowReceiver=Resources.Load<Material>("SnowReceiver");
        const int cells=16;
        int start=(FirstRow+StartZ-ZMin)/Step,end=(LastRow+StartZ-ZMin)/Step;
        for(int j=start;j<end;j+=cells)for(int i=0;i<columns-1;i+=cells){
            int w=Mathf.Min(cells+1,columns-i),h=Mathf.Min(cells+1,end-j+1);
            var vertices=new Vector3[w*h];var normals=new Vector3[w*h];var colors=new Color32[w*h];
            var indices=new int[(w-1)*(h-1)*6];int k=0;
            for(int v=0;v<h;v++)for(int u=0;u<w;u++){
                int s=(j+v)*columns+i+u,n=v*w+u;
                float x=XMin+(i+u)*Step,z=ZMin-StartZ+(j+v)*Step;
                vertices[n]=new Vector3(x,RowHeight(x,z),z);
                normals[n]=new Vector3(Height(x-Step,z)-Height(x+Step,z),2*Step,Height(x,z-Step)-Height(x,z+Step)).normalized;
                float shade=(shades[s]/255f-.8f)*10;
                colors[n]=new Color(.8f+shade*.1f,.84f+shade*.08f,.92f+shade*.04f);
                if(u==w-1 || v==h-1)continue;
                indices[k++]=n;indices[k++]=n+w;indices[k++]=n+1;
                indices[k++]=n+w;indices[k++]=n+w+1;indices[k++]=n+1;
            }
            var mesh=new Mesh{name="Resort snow",vertices=vertices,normals=normals,colors32=colors,triangles=indices};
            mesh.UploadMeshData(true);snowTiles.Add(mesh);
            var detail=new ResortSnowTile(w,h,vertices,normals,colors,mesh);
            snowDetail.Add(detail);
            for(int copy=-1;copy<=1;copy++){
                var tile=new GameObject("Resort snow");tile.transform.SetParent(transform,false);
                tile.transform.localPosition=copy*SectionStep;
                var filter=tile.AddComponent<MeshFilter>();
                filter.sharedMesh=mesh;
                detail.Register(copy,filter);
                tile.AddComponent<MeshRenderer>().sharedMaterial=snowReceiver;
            }
        }
    }
    void ReadBatches(BinaryReader r){
        var groups=new Dictionary<(int,int,int),List<Matrix4x4>>();
        int count=r.ReadInt32();
        for(int i=0;i<count;i++){
            int id=r.ReadInt32();var pose=new Matrix4x4();
            for(int k=0;k<16;k++)pose[k]=r.ReadSingle();
            pose.m23-=StartZ;
            if(pose.m23<FirstRow || pose.m23>=LastRow)continue;
            if(pose.m23>BlendStart)pose.m13+=Height(pose.m03,pose.m23)-NativeHeight(pose.m03,pose.m23);
            for(int copy=-1;copy<=1;copy++){
                var moved=pose;
                moved.m03+=copy*SectionStep.x;moved.m13+=copy*SectionStep.y;moved.m23+=copy*SectionStep.z;
                var key=(id,Mathf.FloorToInt(moved.m03/100),Mathf.FloorToInt(moved.m23/100));
                if(!groups.TryGetValue(key,out var list)){list=new List<Matrix4x4>();groups.Add(key,list);}
                list.Add(moved);
            }
        }
        foreach(var group in groups){
            Mesh mesh=models[group.Key.Item1];
            for(int first=0;first<group.Value.Count;first+=1023){
                var poses=group.Value.GetRange(first,Mathf.Min(1023,group.Value.Count-first)).ToArray();
                var bounds=new Bounds(poses[0].MultiplyPoint3x4(mesh.bounds.center),Vector3.zero);
                foreach(var m in poses){
                    Vector3 c=m.MultiplyPoint3x4(mesh.bounds.center),e=mesh.bounds.extents;
                    Vector3 extent=new Vector3(Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z,
                        Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z,
                        Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z);
                    bounds.Encapsulate(c-extent);bounds.Encapsulate(c+extent);
                }
                batches.Add(new Batch{mesh=mesh,bounds=bounds,poses=poses});
            }
        }
    }
    void LateUpdate(){
        if(!chase || batches.Count==0)return;
        GeometryUtility.CalculateFrustumPlanes(chase,planes);
        foreach(var batch in batches){
            if(!GeometryUtility.TestPlanesAABB(planes,batch.bounds))continue;
            if(SystemInfo.supportsInstancing && scenery.enableInstancing){
                var render=new RenderParams(scenery){camera=chase,worldBounds=batch.bounds,lightProbeUsage=LightProbeUsage.Off};
                Graphics.RenderMeshInstanced(render,batch.mesh,0,batch.poses);
            }else{
                foreach(var pose in batch.poses)Graphics.DrawMesh(batch.mesh,pose,scenery,0,chase);
            }
        }
    }
    void OnDestroy(){
        if(ownsMaterial && scenery)Destroy(scenery);
        if(models!=null)foreach(var mesh in models)if(mesh)Destroy(mesh);
        foreach(var tile in snowDetail)tile.Dispose();
        foreach(var mesh in snowTiles)Destroy(mesh);
    }
}

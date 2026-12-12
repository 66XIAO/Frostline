using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

// Three independent contact histories write to fixed mesh buffers. In-air and teleported
// sources begin a fresh stroke, even when another source is still carving nearby.
public sealed class SnowWake
{
    const int Slots=360, Actors=3, Powder=90, TrackQuads=Slots*Actors;
    [StructLayout(LayoutKind.Sequential)]
    struct ContactVertex {
        public Vector3 position;
        public Vector2 style;
    }
    readonly ContactVertex[] vertices=new ContactVertex[(TrackQuads+Powder)*4];
    readonly Vector3[] particles=new Vector3[Powder], flight=new Vector3[Powder];
    readonly float[] life=new float[Powder];
    readonly Stroke[] strokes={new Stroke(),new Stroke(),new Stroke()};
    readonly Mesh mesh;
    readonly Material ink;
    readonly AlpineCourse course;
    int flake,activePowder;
    float seconds,tracksExpire;
    static readonly int AuroraId=Shader.PropertyToID("_Aurora");
    bool glowing;
    public void SetAurora(bool active){
        if(glowing==active)return;
        glowing=active;
        ink.SetFloat(AuroraId,active?1:0);
    }
    static readonly int TrackSeconds=Shader.PropertyToID("_TrackSeconds");

    sealed class Stroke {
        public bool touching;
        public Vector3 last;
        public float yaw,lastPhase;
        public int next;
        public MountainEncounters.Ride mode;
    }

    public SnowWake(Transform root,AlpineCourse course)
    {
        this.course=course;
        var go=new GameObject("Snow grooves, prints and powder");go.transform.SetParent(root,false);
        ink=new Material(Resources.Load<Shader>("SnowContact"));
        mesh=new Mesh{name="Snow contacts"};mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=ink;
        var indices=new ushort[vertices.Length/4*6];var uv=new Vector2[vertices.Length];
        for(int q=0;q<vertices.Length/4;q++){
            int i=q*4,k=q*6;
            uv[i]=Vector2.zero;uv[i+1]=Vector2.up;uv[i+2]=Vector2.one;uv[i+3]=Vector2.right;
            indices[k]=indices[k+3]=(ushort)i;
            indices[k+1]=(ushort)(i+1);
            indices[k+2]=indices[k+4]=(ushort)(i+2);
            indices[k+5]=(ushort)(i+3);
        }
        mesh.SetVertexBufferParams(vertices.Length,
            new VertexAttributeDescriptor(VertexAttribute.Position, dimension:3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, dimension:2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, dimension:2, stream:1));
        mesh.SetVertexBufferData(uv,0,0,uv.Length,1);
        mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
        mesh.SetIndexBufferData(indices,0,0,indices.Length);
        mesh.subMeshCount=1;
        mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Length),MeshUpdateFlags.DontRecalculateBounds);
        mesh.bounds=new Bounds(new Vector3(0,-350,1200),new Vector3(320,1600,2900));
        Upload(0,TrackQuads+Powder);
    }
    void Upload(int first,int count)=>mesh.SetVertexBufferData(vertices,first*4,first*4,count*4,0,
        MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers);

    public void Dispose(){Object.Destroy(mesh);Object.Destroy(ink);}
    public void Reset(){
        SetAurora(false);
        foreach(var s in strokes){s.touching=false;s.next=0;}
        System.Array.Clear(vertices,0,vertices.Length);
        System.Array.Clear(life,0,life.Length);
        seconds=tracksExpire=0;flake=activePowder=0;
        Upload(0,TrackQuads+Powder);
    }
    public void BreakTrack()=>strokes[0].touching=false;
    public void Shift(Vector3 offset){
        foreach(var s in strokes)if(s.touching)s.last+=offset;
        for(int i=0;i<life.Length;i++)if(life[i]>0)particles[i]+=offset;
        for(int i=0;i<vertices.Length;i++){
            if(seconds-vertices[i].style.y>16)vertices[i]=default;
            else vertices[i].position+=offset;
        }
        Upload(0,TrackQuads+Powder);
    }

    public void Spray(Vector3 at,int count,float edge){
        for(int n=0;n<count;n++){
            int i=flake;flake=(flake+1)%Powder;
            if(life[i]<=0)activePowder++;
            particles[i]=at+new Vector3(Random.Range(-.3f,.3f),.13f,-.5f);
            flight[i]=new Vector3(-edge*2.7f+Random.Range(-1.3f,1.3f),Random.Range(.8f,2.7f),Random.Range(-2.5f,0));
            life[i]=Random.Range(.22f,.53f);
        }
    }
    Vector3 Contact(Vector3 p,float yaw,float side,float fore){
        float a=yaw*Mathf.Deg2Rad,cs=Mathf.Cos(a),sn=Mathf.Sin(a);
        float x=p.x+cs*side+sn*fore,z=p.z-sn*side+cs*fore;
        return new Vector3(x,course.SnowHeight(x,z)+.051f,z);
    }
    void Quad(int actor,int kind,Vector3 a,Vector3 b,Vector3 c,Vector3 d){
        // A ski tail can still straddle the lip after its centre has crossed.
        float top=Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y));
        float foot=Mathf.Min(Mathf.Min(a.y,b.y),Mathf.Min(c.y,d.y));
        if(top-foot>2)return;
        tracksExpire=seconds+16; // Match SnowContact's fade lifetime.
        var s=strokes[actor];int slot=actor*Slots+s.next;s.next=(s.next+1)%Slots;
        SetQuad(slot,kind,a,b,c,d);
    }
    void SetQuad(int slot,int kind,Vector3 a,Vector3 b,Vector3 c,Vector3 d){
        int i=slot*4;
        var vertex=new ContactVertex{position=a,style=new Vector2(kind,seconds)};
        vertices[i]=vertex;
        vertex.position=b;vertices[i+1]=vertex;
        vertex.position=c;vertices[i+2]=vertex;
        vertex.position=d;vertices[i+3]=vertex;
    }
    void Ribbon(int actor,int kind,Vector3 at,float yaw,float side,float width){
        var s=strokes[actor];
        Quad(actor,kind,Contact(s.last,s.yaw,side-width,-.4f),Contact(at,yaw,side-width,-.4f),
             Contact(at,yaw,side+width,-.4f),Contact(s.last,s.yaw,side+width,-.4f));
    }
    void Paw(int actor,Vector3 p,float yaw,float side,float fore,float width,float length){
        Quad(actor,3,Contact(p,yaw,side-width,fore-length),Contact(p,yaw,side-width,fore+length),
            Contact(p,yaw,side+width,fore+length),Contact(p,yaw,side+width,fore-length));
    }
    bool Stamp(int actor,Vector3 at,float yaw,bool grounded,float edge,MountainEncounters.Ride mode,MountainEncounters animals){
        var s=strokes[actor];
        if(!grounded){s.touching=false;return false;}
        float distanceSquared=(s.last-at).sqrMagnitude;
        if(!s.touching || s.mode!=mode || distanceSquared>25 || Mathf.Abs(at.y-s.last.y)>2.6f){
            s.touching=true;s.mode=mode;s.last=at;s.yaw=yaw;s.lastPhase=animals.YetiPhase;return false;
        }
        if(mode==MountainEncounters.Ride.Yeti){
            // These phases are the contact frames of the imported run and bound.
            float phase=animals.YetiPhase;
            bool planted=false;
            for(int limb=0;limb<animals.ContactCount;limb++){
                float hit=animals.ContactPhase(limb);
                if(Mathf.Repeat(phase-hit,1)>=Mathf.Repeat(s.lastPhase-hit,1))continue;
                var pad=animals.YetiPaw(limb);
                Paw(actor,pad,yaw,0,0,limb<2?.22f:.25f,limb<2?.32f:.24f);
                if(actor==0 && (limb==0 || limb==2))planted=true;
            }
            s.lastPhase=phase;s.last=at;s.yaw=yaw;
            return planted;
        }
        if(distanceSquared<.44f*.44f)return false;
        if(mode==MountainEncounters.Ride.None){
            float width=.11f+.055f*Mathf.Abs(edge);
            Ribbon(actor,0,at,yaw,-.22f,width);Ribbon(actor,0,at,yaw,.22f,width);
        }else if((mode&MountainEncounters.Ride.Penguin)!=0){
            bool duo=mode==MountainEncounters.Ride.Both;
            if(duo){Ribbon(actor,2,at,yaw,-.61f,.10f);Ribbon(actor,2,at,yaw,.61f,.10f);}
            else Ribbon(actor,1,at,yaw,0,.45f);
            if(duo && s.next%5==0)Spray(at,2,edge);
        }
        if(actor==0 && Mathf.Abs(edge)>.2f)Spray(at,1,edge);
        s.last=at;s.yaw=yaw;return false;
    }

    public bool Tick(Vector3 p,bool grounded,float edge,float heading,float dt,MountainEncounters animals){
        bool fading=seconds<tracksExpire;
        seconds+=dt;
        bool StampAndUpload(int actor,Vector3 at,float yaw,bool contact,float turn,MountainEncounters.Ride ride){
            int first=strokes[actor].next,offset=actor*Slots;
            bool hit=Stamp(actor,at,yaw,contact,turn,ride,animals);
            int last=strokes[actor].next;
            if(last<first){Upload(offset+first,Slots-first);first=0;}
            if(last>first)Upload(offset+first,last-first);
            return hit;
        }
        bool pawHit=StampAndUpload(0,p,heading,grounded,edge,animals.Companion);
        for(int i=0;i<2;i++){
            if(!animals.TracksSnow(i)){strokes[i+1].touching=false;continue;}
            var animal=animals.AnimalRoot(i);
            StampAndUpload(i+1,animal.position,animal.eulerAngles.y,true,0,(MountainEncounters.Ride)(i+1));
        }
        int firstFlake=Powder,lastFlake=-1;
        for(int i=0;activePowder>0 && i<Powder;i++){
            if(life[i]<=0)continue;
            firstFlake=Mathf.Min(firstFlake,i);lastFlake=i;
            life[i]=Mathf.Max(0,life[i]-dt);particles[i]+=flight[i]*dt;flight[i].y-=8*dt;
            if(life[i]<=0)activePowder--;
            float r=Mathf.Min(.095f,life[i]*.45f);var c=particles[i];
            SetQuad(TrackQuads+i,4,c-Vector3.right*r,c+Vector3.up*r,c+Vector3.right*r,c-Vector3.up*r);
        }
        if(lastFlake>=firstFlake)Upload(TrackQuads+firstFlake,lastFlake-firstFlake+1);
        if(fading || seconds<tracksExpire)ink.SetFloat(TrackSeconds,seconds);
        return pawHit;
    }
}

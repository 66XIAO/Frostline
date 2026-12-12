using System.Collections.Generic;
using UnityEngine;
using static AlpineArt;

public sealed class AlpineCourse
{
    // Local coordinates repeat at this distance so mesh and physics retain float precision.
    public const int Cycle=2400;
    const float Phase=2f*Mathf.PI/Cycle;
    const int ChunkSize=80, GridStep=2;
    readonly Dictionary<long,SectorDetail> chunks=new Dictionary<long,SectorDetail>();
    readonly List<long> retired=new List<long>();
    readonly GameObject gatePole;
    public const float GateHalfWidth=2.8f;
    readonly Material material,snowReceiver;
    readonly Transform root;
    long lastChunk=long.MinValue, origin;
    int detailCell=int.MinValue;

    public enum Feature { Boulder, Log, Barrier, Ice, Gate, Kicker }
    public struct Solid {
        public Vector3 center;
        readonly Vector3 half;
        readonly Quaternion toLocal;
        public Solid(Vector3 center,Vector3 size,float yaw){
            this.center=center;half=size*.5f;toLocal=Quaternion.Euler(0,-yaw,0);
        }
        public bool Hit(Vector3 from,Vector3 to,float radius){
            float reach=half.x+half.z+radius;
            if(Mathf.Min(from.z,to.z)>center.z+reach || Mathf.Max(from.z,to.z)<center.z-reach)return false;
            Vector3 a=toLocal*(from-center),b=toLocal*(to-center);
            // The incoming position is the ski contact. The body extends above it.
            var bounds=new Bounds(Vector3.down*.7f,half*2+new Vector3(radius*2,1.4f,radius*2));
            float enter=0,exit=1;
            for(int axis=0;axis<3;axis++){
                float d=b[axis]-a[axis],lo=bounds.min[axis],hi=bounds.max[axis];
                if(Mathf.Abs(d)<.00001f){if(a[axis]<lo || a[axis]>hi)return false;continue;}
                float p=(lo-a[axis])/d,q=(hi-a[axis])/d;
                enter=Mathf.Max(enter,Mathf.Min(p,q));exit=Mathf.Min(exit,Mathf.Max(p,q));
                if(enter>exit)return false;
            }
            return true;
        }
    }
    readonly List<Solid> originalSolids=new List<Solid>();
    public bool HitSolid(Vector3 from,Vector3 to,float radius){
        var solids=ResortActive?resort.solids:originalSolids;
        foreach(var solid in solids)if(solid.Hit(from,to,radius))return true;
        return false;
    }
    public void ClearSolid(ref float x,ref float z,float radius){
        Vector3 p=At(x,z);
        if(!HitSolid(p,p,radius))return;
        float center=Center(z),side=x<center?1:-1;
        for(float step=.5f;step<=25;step+=.5f){
            for(int direction=1;direction>=-1;direction-=2){
                float next=x+step*side*direction;
                if(Mathf.Abs(next-center)>12.2f)continue;
                var spot=At(next,z);
                if(!HitSolid(spot,spot,radius)){x=next;return;}
            }
        }
    }
    public sealed class Marker {
        public bool used, crossed,centered;
        public Feature kind;
        public float x,z,width,depth,height;
        public Renderer leftPole,rightPole;
        public string gateModel;

        public void RestoreGate(){
            crossed=centered=false;
            if(leftPole!=null){leftPole.enabled=true;rightPole.enabled=true;}
        }
    }
    readonly List<Marker> originalMarkers=new List<Marker>(),resortMarkers=new List<Marker>();
    public List<Marker> markers=>ResortActive?resortMarkers:originalMarkers;
    ChairliftMountain resort;
    public bool ResortActive { get; private set; }
    public bool SetResort(bool active){
        if(active==ResortActive)return false;
        if(active && !resort){
            var go=new GameObject("Chairlift Kit resort");
            go.transform.SetParent(root,false);
            try {
                var mountain=go.AddComponent<ChairliftMountain>();
                mountain.Load(root.GetComponentInChildren<Camera>());
                resort=mountain;
            } catch {
                Object.Destroy(go);
                throw;
            }
        }
        foreach(var chunk in chunks.Values)chunk.gameObject.SetActive(!active);
        ResortActive=active;
        resort.gameObject.SetActive(active);
        return true;
    }
    System.Random rng=new System.Random(1864);
    float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
    public float Center(float z)=>ResortActive?ChairliftMountain.TrailCenter(z):OriginalCenter(z);
    static float OriginalCenter(float z)=>7*Mathf.Sin(z*Phase*7)+3*Mathf.Sin(z*Phase*13);
    static float RampOffset(int index)=>index%2==0?4:-4;
    // A repeating 1200 m profile with two sheer escarpments and one rolled cornice.
    public const float MeanGrade=.21f+102f/1200f;
    static int Section(float z)=>Mathf.FloorToInt(z/400f);
    static int Profile(int section)=>(section%3+3)%3;
    static float Lip(int section)=>Profile(section)==0 ? 216 : Profile(section)==1 ? 244 : 180;
    static float Relief(int section)=>Profile(section)==0 ? 32 : Profile(section)==1 ? 28 : 42;
    public bool IsSheer(float z)=>!ResortActive && OriginalIsSheer(z);
    public float LipDistance(float z)=>ResortActive?-10000:OriginalLipDistance(z);
    static bool OriginalIsSheer(float z)=>Profile(Section(z))!=1;
    static float OriginalLipDistance(float z)=>z-Section(z)*400f-Lip(Section(z));
    // The terms that depend only on distance are shared by an entire mesh row.
    readonly struct SnowRow {
        public readonly float z,center,along;
        public readonly bool cliff;
        readonly float surface,relief,rampLane,rampStrength;

        public SnowRow(float z){
            this.z=z;
            center=OriginalCenter(z);
            int section=Section(z),profile=Profile(section);
            along=z-section*400f-Lip(section);
            cliff=profile!=1 && along==0;
            relief=Relief(section);
            float fraction=profile==1?Mathf.SmoothStep(0,1,Mathf.Clamp01(along/24f)):along>=0?1:0;
            float drop=Mathf.FloorToInt(section/3f)*102f+(profile==0?0:profile==1?32:60)+relief*fraction;
            surface=-.21f*z-drop+1.2f*Mathf.Sin(z*Phase*22)+.5f*Mathf.Sin(z*Phase*42);
            int ramp=Mathf.RoundToInt((z-100)/200);
            float d=z-(100+200*ramp);
            rampLane=RampOffset(ramp);
            rampStrength=d>=-14 && d<6 && Mathf.Abs(OriginalLipDistance(100+200*ramp))>100?
                (d<=0?(d+14)/14:1-d/6)*2.4f:0;
        }

        public float Height(float lane,bool upperEdge=false)=>
            surface+(cliff && upperEdge?relief:0)+Mathf.Clamp((Mathf.Abs(lane)-13)*.33f,0,18)+
            rampStrength*Mathf.Clamp01(1-Mathf.Abs(lane-rampLane)/3.6f);

        public Vector3 Vertex(float lane,bool upperEdge=false)=>new Vector3(center+lane,Height(lane,upperEdge),z);
    }
    // Contact samples use the same triangles and cliff-edge convention as MakeChunk.
    readonly SnowRow[] contactRows=new SnowRow[16];
    readonly bool[] contactRowReady=new bool[16];
    SnowRow ContactRow(int index){
        int slot=index & 15;
        float z=index*GridStep;
        if(!contactRowReady[slot] || contactRows[slot].z!=z){
            contactRows[slot]=new SnowRow(z);contactRowReady[slot]=true;
        }
        return contactRows[slot];
    }
    public float SnowHeight(float x,float z){
        if(ResortActive)return resort.Height(x,z);
        int index=Mathf.FloorToInt(z/GridStep);
        var row=ContactRow(index);var next=ContactRow(index+1);
        float v=(z-row.z)/GridStep;
        float lane=x-Mathf.Lerp(row.center,next.center,v);
        float left=Mathf.Floor(lane/GridStep)*GridStep,u=(lane-left)/GridStep;
        float a=row.Height(left),c=next.Height(left+GridStep,true);
        return v>=u?(1-v)*a+(v-u)*next.Height(left,true)+u*c:
            (1-u)*a+(u-v)*row.Height(left+GridStep)+v*c;
    }
    public float Ground(float x,float z){
        if(ResortActive)return resort.Height(x,z);
        var row=new SnowRow(z);
        return row.Height(x-row.center);
    }
    public Vector3 At(float x,float z)=>new Vector3(x,Ground(x,z),z);
    Vector3 Lane(float lane,float z)=>At(Center(z)+lane,z);

    void Chalet(SnowMesh snow,SectorScenery scenery,string model,Vector3 site,float yaw)
    {
        // Survey the rotated footprint. Keep the floor level and build down to the hillside.
        var bounds=AlpineModels.Get(model+"Near").bounds;
        var rotation=Quaternion.Euler(0,yaw,0);
        Vector3 Corner(float u,float v)=>site+rotation*new Vector3(bounds.center.x+u*(bounds.extents.x+.15f),0,
                                                                    bounds.center.z+v*(bounds.extents.z+.15f));
        float floor=float.NegativeInfinity;
        for(int j=-2;j<=2;j++)
            for(int k=-2;k<=2;k++){
                Vector3 p=Corner(j*.5f,k*.5f);
                floor=Mathf.Max(floor,Ground(p.x,p.z));
            }
        floor+=.18f;
        Vector3 Top(Vector3 p)=>new Vector3(p.x,floor,p.z);
        Vector3 SnowBank(Vector3 p,float reach){
            Vector3 outwards=new Vector3(p.x-site.x,0,p.z-site.z).normalized;
            Vector3 outer=p+outwards*reach;
            float side=Mathf.Sign(site.x-Center(site.z));
            outer.x=Center(outer.z)+side*Mathf.Max(14,side*(outer.x-Center(outer.z)));
            return At(outer.x,outer.z)-Vector3.up*.08f;
        }
        var corners=new[]{Corner(-1,-1),Corner(-1,1),Corner(1,1),Corner(1,-1)};
        snow.Quad(Top(corners[0]),Top(corners[1]),Top(corners[2]),Top(corners[3]),Snow);
        var stone=new Color(.39f,.43f,.44f);
        for(int i=0;i<4;i++){
            var a=corners[i];var b=corners[(i+1)%4];
            for(int j=0;j<4;j++){
                var p=Vector3.Lerp(a,b,j*.25f);var q=Vector3.Lerp(a,b,(j+1)*.25f);
                Vector3 Rim(Vector3 point)=>new Vector3(point.x,Mathf.Max(Ground(point.x,point.z)-.12f,floor-.44f),point.z);
                var rp=Rim(p);var rq=Rim(q);
                var op=SnowBank(p,3.8f);var oq=SnowBank(q,3.8f);
                var wall=Color.Lerp(stone,Snow,.08f*((i+j)%3));
                snow.Quad(Top(p),rp,rq,Top(q),wall);
                // Wind-packed snow tapers the exposed side into the existing slope.
                snow.Quad(rp,op,oq,rq,Color.Lerp(Snow,new Color(.7f,.83f,.9f),.35f));
            }
        }
        var placed=new Vector3(site.x,floor-bounds.min.y,site.z);
        scenery.Add(model,placed,Vector3.one,yaw);
        originalSolids.Add(new Solid(placed+rotation*bounds.center,bounds.size,yaw));
    }

    void CliffLandmark(SectorScenery scenery,float z,bool falls)
    {
        string model=falls?"FrozenFalls":"IceArch";
        var bounds=AlpineModels.Get(model+"Near").bounds;
        float radius=new Vector2(bounds.extents.x,bounds.extents.z).magnitude;
        var site=Lane((falls?1:-1)*(19+radius),z);
        // Keep the whole silhouette outside the course even on bends.
        scenery.Add(model,site-Vector3.up*.35f,Vector3.one,falls?195:15);
    }

    public bool IsOnIce(float x, float z)
    {
        foreach (var marker in markers)
        {
            if (marker.kind != Feature.Ice || Mathf.Abs(z - marker.z) >= marker.depth) continue;
            float across = (x - marker.x) / marker.width;
            float along = (z - marker.z) / marker.depth;
            if (across * across + along * along < 1f) return true;
        }
        return false;
    }

    public AlpineCourse(Material mat,Transform parent)
    {
        material=mat;root=parent;snowReceiver=Resources.Load<Material>("SnowReceiver");
        // Each streamed gate uses instances of one shared breakaway pole mesh.
        gatePole=AlpineModels.Place("RedGateNear",mat,parent,Vector3.zero).gameObject;
        gatePole.SetActive(false);
    }

    public void Stream(long newOrigin,float z)
    {
        if(ResortActive){resort.Stream(z);return;}
        long centerChunk=newOrigin/ChunkSize+Mathf.FloorToInt(z/ChunkSize);
        if(centerChunk==lastChunk && origin==newOrigin) {
            if(detailCell!=Mathf.FloorToInt(z/8))RefreshDetail(centerChunk,z);
            return;
        }
        float shift=origin-newOrigin;
        if(shift!=0){
            foreach(var go in chunks.Values) go.transform.position+=new Vector3(0,-MeanGrade*shift,shift);
            foreach(var marker in markers) marker.z+=shift;
            for(int i=0;i<originalSolids.Count;i++){
                var solid=originalSolids[i];solid.center+=new Vector3(0,-MeanGrade*shift,shift);originalSolids[i]=solid;
            }
        }
        origin=newOrigin;lastChunk=centerChunk;
        retired.Clear();
        foreach(var entry in chunks)
            if(entry.Key<centerChunk-4 || entry.Key>centerChunk+4) retired.Add(entry.Key);
        foreach(long key in retired){
            // Destroy is deferred until the end of the frame. Retired meshes must not be
            // visible to the current camera or a second fixed step in this same frame.
            var retiredChunk=chunks[key].gameObject;
            retiredChunk.SetActive(false);
            Object.Destroy(retiredChunk);chunks.Remove(key);
        }
        float first=(centerChunk-4)*ChunkSize-origin, end=(centerChunk+5)*ChunkSize-origin;
        markers.RemoveAll(marker=>marker.z<first || marker.z>=end);
        originalSolids.RemoveAll(solid=>solid.center.z<first || solid.center.z>=end);
        for(long key=centerChunk-4;key<=centerChunk+4;key++){
            if(chunks.ContainsKey(key))continue;
            int start=(int)(key*ChunkSize-origin);
            rng=new System.Random(unchecked((int)(key*7919L+1864)));
            chunks.Add(key,MakeChunk(start));
        }
        RefreshDetail(centerChunk,z);
    }

    void RefreshDetail(long centerChunk,float z){
        detailCell=Mathf.FloorToInt(z/8);
        foreach(var entry in chunks)entry.Value.SetNear(System.Math.Abs(entry.Key-centerChunk)<=1,z);
        foreach(var marker in markers){
            if(marker.kind!=Feature.Gate)continue;
            var mesh=AlpineModels.Get(marker.gateModel+(Mathf.Abs(marker.z-z)<45 ? "Near" : "Far"));
            marker.leftPole.GetComponent<MeshFilter>().sharedMesh=mesh;
            marker.rightPole.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
    }

    SectorDetail MakeChunk(int start)
    {
            int firstMarker=markers.Count;
            var m=new SnowMesh();
            var scenery=new SectorScenery();
            var terrain=new SnowRow(start);
            var patches=new SnowPatch[ChunkSize/(GridStep*SnowPatch.Rows)];
            for(int i=0;i<patches.Length;i++)patches[i]=new SnowPatch(start+i*GridStep*SnowPatch.Rows);
            for(int z=start;z<start+ChunkSize;z+=GridStep){
            var next=new SnowRow(z+GridStep);
            for(int col=-SnowPatch.Columns;col<SnowPatch.Columns;col+=GridStep){
                Color c=Color.Lerp(Snow,new Color(.64f,.80f,.88f),Mathf.InverseLerp(10,32,Mathf.Abs(col)));
                float lipDistance=terrain.along;
                if(lipDistance>0 && lipDistance<24)c=Color.Lerp(c,new Color(.53f,.72f,.81f),.25f*Mathf.Sin(lipDistance*Mathf.PI/24));
                float ribbon=.5f+.5f*Mathf.Sin(z*.082f+col*.36f);
                c=Color.Lerp(c,new Color(.75f,.86f,.93f),.18f*ribbon);
                var a=next.Vertex(col,true);var b=next.Vertex(col+GridStep,true);
                patches[(z-start)/(GridStep*SnowPatch.Rows)].Add(terrain.Vertex(col),a,b,terrain.Vertex(col+GridStep),c);
                if(next.cliff){
                    var lowA=next.Vertex(col);var lowB=next.Vertex(col+GridStep);
                    // The lip and foot share a Z coordinate. Expose strata on the vertical face.
                    for(int band=0;band<5;band++){
                        Color stone=band==0 ? Snow : band%2==0 ? new Color(.33f,.45f,.52f) : new Color(.45f,.55f,.61f);
                        float top=band==0?0:(band-1)*.24f+.04f;
                        float baseT=band==4?1:band*.24f+.04f;
                        m.Quad(Vector3.Lerp(a,lowA,top),Vector3.Lerp(b,lowB,top),
                               Vector3.Lerp(b,lowB,baseT),Vector3.Lerp(a,lowA,baseT),stone);
                    }
                    if(col%12==0){
                        // Stagger broad outcrops up the face; cap each one below the playable lip.
                        float relief=a.y-lowA.y;
                        int courses=Mathf.CeilToInt(relief/13f);
                        for(int row=0;row<courses;row++){
                            float dx=(row%2==0?-2:2)+Range(-1.5f,1.5f);
                            float foot=relief*row/courses;
                            var at=lowA+new Vector3(dx,foot,Range(-1.2f,.2f));
                            float height=Mathf.Min(relief-foot-1.6f,relief/courses*Range(1.03f,1.22f));
                            string rock=(Mathf.Abs(col/12+row+Section(z))%4==1)?"IceCliff":"SnowCliff";
                            scenery.Add(rock,at,new Vector3(Range(7.8f,10.2f),height,Range(3.8f,6.4f)),Range(-16,16));
                        }
                    }
                }
            }
            terrain=next;
            }
            for(int z=start;z<start+ChunkSize;z+=8)
            for(int side=-1;side<=1;side+=2)
            {
                var p=Lane(side*Range(18,44),z+Range(0,5));
                float along=LipDistance(p.z);
                if(IsSheer(p.z) && Mathf.Abs(along-(side<0?-14:3))<9)continue;
                int village=Mathf.RoundToInt((p.z-20)/120);
                float houseZ=village*120+20;
                if(origin+houseZ>=0 && side==(village%2==0?-1:1) && Mathf.Abs(p.z-houseZ)<7 &&
                   Mathf.Abs(p.x-Center(p.z))<28)continue;
                scenery.Add((z/8+side+2)%3==0?"SnowSpruce":"SnowFir",p,Vector3.one*Range(4,10),Range(0,360));
            }
            for(int z=start;z<start+ChunkSize;z++)
            {
                long distance=origin+z;
                if(distance<0)continue;
                int pattern=(int)(distance%Cycle);
                bool clearLanding=LipDistance(z)>-16 && LipDistance(z)<115;
                if(!clearLanding && Mathf.Abs(LipDistance(z))>100 && pattern%200==100) Mark(m,scenery,Feature.Kicker,RampOffset((pattern-100)/200),z,2.7f,.5f,0);
                if(!clearLanding && pattern%80==48){
                    int turn=(int)(distance/80%4);
                    float offset=turn==0 ? -3.5f : turn==1 ? 4.2f : turn==2 ? -4.6f : 3.2f;
                    Mark(m,scenery,Feature.Gate,offset,z,GateHalfWidth+(turn==0?.25f:turn==2?-.2f:0),.3f,0);
                }
                if(!clearLanding && pattern%100==85)
                {
                    int i=(int)((distance/100)%4096);
                    var type=(Feature)(i%3);
                    Mark(m,scenery,type,-6*Mathf.Sin(i*1.7f+.6f),z,type==Feature.Log?3.1f:type==Feature.Barrier?2.3f:1.25f,.95f,type==Feature.Barrier?1.35f:1.05f);
                }
                if(!clearLanding && pattern%200==157) Mark(m,scenery,Feature.Ice,3,z,4,6,0);
                if(pattern%200==68) scenery.Add("TrailSign",Lane(14,z),Vector3.one,172);
                if(pattern%120==20 && Mathf.Abs(LipDistance(z))>12){
                    bool left=(distance/120)%2==0;
                    float setback=(distance/120)%4==2?14.1f:Range(20,23);
                    Chalet(m,scenery,left?"BaseChalet":"SummitChalet",Lane((left?-1:1)*setback,z),Range(-18,18));
                }
                if(IsSheer(z) && LipDistance(z)==-14) CliffLandmark(scenery,z,false);
                if(IsSheer(z) && LipDistance(z)==3) CliffLandmark(scenery,z,true);
                if(pattern%40==0 && (pattern/400)%3==1) Lift(m,scenery,z);
                if(distance==0) Arch(m,z-12,0,10,6,Teal);
                if(pattern%24==0)
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 p=Lane(s*13,z);
                        m.Beam(p,p+Vector3.up*1.6f,.065f,.055f,Ink);
                        m.Beam(p+Vector3.up*1.25f,p+Vector3.up*1.63f,.08f,.08f,Amber);
                    }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 foot=Lane(s*Range(78,120),start+35)-Vector3.up*17;
                float h=Range(40,75),r=Range(33,55);
                scenery.Add("Massif",foot,new Vector3(r,h,r),Range(-25,25));
            }
            var chunk=m.Bake("Alpine sector "+(origin+start),snowReceiver,root);
            for(int i=firstMarker;i<markers.Count;i++){
                var gate=markers[i];
                if(gate.kind!=Feature.Gate)continue;
                gate.gateModel=(origin+(long)gate.z)/ChunkSize%2==0?"RedGate":"BlueGate";
                gate.leftPole=PlacePole(chunk.transform,gate,-1);
                gate.rightPole=PlacePole(chunk.transform,gate,1);
            }
            var detail=scenery.Attach(chunk,material);
            detail.AttachSnow(patches,snowReceiver);
            return detail;
    }

    Renderer PlacePole(Transform chunk,Marker gate,int side)
    {
        var pole=Object.Instantiate(gatePole,chunk,false);
        pole.transform.localPosition=At(gate.x+side*gate.width,gate.z);
        pole.transform.localRotation=Quaternion.Euler(0,side<0?180:0,0);
        pole.SetActive(true);
        return pole.GetComponent<Renderer>();
    }

    void Lift(SnowMesh m,SectorScenery scenery,float z)
    {
        Vector3 p=Lane(-19,z), next=Lane(-19,z+40);
        scenery.Add("LiftTower",p,Vector3.one);
        Vector3 top=p+Vector3.up*8;
        
        m.Beam(top+Vector3.right*2,next+Vector3.up*8+Vector3.right*2,.045f,.045f,Ink,5);
        Vector3 cabin=(p+next)*.5f+Vector3.up*5.7f+Vector3.right*2;
        scenery.Add("LiftCabin",cabin,Vector3.one);
    }

    void Arch(SnowMesh m,float z,float lane,float width,float h,Color c)
    {
        Vector3 a=Lane(lane-width,z),b=Lane(lane+width,z);
        m.Beam(a,a+Vector3.up*h,.14f,.14f,c);
        m.Beam(b,b+Vector3.up*h,.14f,.14f,c);
        m.Beam(a+Vector3.up*h,b+Vector3.up*h,.32f,.32f,c,4);
    }

    void Mark(SnowMesh m,SectorScenery scenery,Feature kind,float lane,float z,float w,float depth,float h)
    {
        Vector3 p=Lane(lane,z);
        float hitDepth=kind==Feature.Log ? depth*.40f : kind==Feature.Barrier ? depth*.155f : depth;
        markers.Add(new Marker{kind=kind,x=p.x,z=z,width=w,depth=hitDepth,height=h});
        switch(kind)
        {
            case Feature.Gate:
                break; // Poles are attached after the chunk is baked.
            case Feature.Boulder:
                scenery.Add("CourseBoulder",p,new Vector3(w,h,depth)); break;
            case Feature.Log:
                scenery.Add("CourseLog",p,new Vector3(w,h,depth)); break;
            case Feature.Barrier:
                scenery.Add("CourseFence",p,new Vector3(w,h,depth)); break;
            case Feature.Ice:
                for(int j=-6;j<6;j++)
                {
                    float u=w*Mathf.Sqrt(Mathf.Max(0,1-j*j/36f)),v=w*Mathf.Sqrt(Mathf.Max(0,1-(j+1)*(j+1)/36f));
                    Vector3 P(float dx,float dz)=>At(p.x+dx,z+dz)+Vector3.up*.06f;
                    m.Quad(P(-u,j),P(-v,j+1),P(v,j+1),P(u,j),new Color(.49f,.8f,.88f));
                }
                break;
            case Feature.Kicker:
                for(int s=-1;s<=1;s+=2)
                for(int j=0;j<3;j++)
                {
                    var a=Lane(lane+s*w,z-11+j*4);
                    m.Beam(a,a+Vector3.up*.65f,.075f,.065f,Red);
                }
                break;
        }
    }
}

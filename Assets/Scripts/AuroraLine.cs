using UnityEngine;

// One decision every 40 m. The higher, gold line is worth two charges. Positions use
// absolute metres while rendering and contact use local coordinates on either mountain.
public sealed class AuroraLine
{
    public const float Duration=7;
    public const int Spacing=40, First=22;
    const int Pool=5;
    readonly Transform[] crystals=new Transform[Pool];
    readonly Mesh aqua,gold;
    readonly AlpineCourse course;
    long next;
    public int Charge {get; private set;}
    public float Remaining {get; private set;}
    public bool Active=>Remaining>0;
    public int Multiplier=>Active?2:1;

    public AuroraLine(Transform root,Material material,AlpineCourse course) {
        this.course=course;
        aqua=Crystal(AlpineArt.Teal,new Color(.18f,.91f,.91f));
        gold=Crystal(AlpineArt.Red,AlpineArt.Amber);
        for(int i=0;i<Pool;i++) {
            var go=new GameObject("Aurora crystal");
            go.transform.SetParent(root,false);
            go.AddComponent<MeshFilter>().sharedMesh=aqua;
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
            crystals[i]=go.transform;
        }
    }
    static Mesh Crystal(Color edge,Color light) {
        var m=new AlpineGeometry(AlpineGeometry.Fine);
        // Twin spires and a tilted, open square read as a diamond from the chase camera.
        m.Rail(Vector3.zero,Vector3.up*.52f,.305f,.021f,light,5);
        m.Rail(Vector3.zero,Vector3.down*.52f,.305f,.021f,edge,5);
        for(int s=-1;s<=1;s+=2) {
            m.Rail(Vector3.up*.91f,Vector3.right*(s*.72f),.043f,.057f,edge);
            m.Rail(Vector3.down*.91f,Vector3.right*(s*.72f),.043f,.057f,light);
        }
        return m.Build("Aurora beacon");
    }
    public void Dispose(){Object.Destroy(aqua);Object.Destroy(gold);}

    public void Reset(long distance) {
        Break();
        next=distance<First?0:1+(distance-First)/Spacing;
    }
    public void Break(){Remaining=0;Charge=0;}
    public bool Earn(int count) {
        if(Active || count<=0)return false;
        Charge+=count;
        if(Charge<3)return false;
        Charge=0;
        Remaining=Duration;
        return true;
    }
    public void Tick(float dt){Remaining=Mathf.Max(0,Remaining-dt);}
    public static bool High(long index)=>index%4==2;
    static long Metres(long index)=>First+index*Spacing;
    public static float Lane(long index) {
        switch(index%8) {
            case 0:return -1.5f;
            case 1:return -4;
            case 2:return 4;
            case 3:return 3;
            case 4:return -3;
            case 5:return 1;
            case 6:return -4;
            default:return 2;
        }
    }
    bool Open(float z,float x) {
        float lip=course.LipDistance(z);
        if(course.IsSheer(z) && lip>=-5 && lip<=100)return false;
        foreach(var marker in course.markers) {
            if(marker.kind==AlpineCourse.Feature.Ice || marker.kind==AlpineCourse.Feature.Kicker)continue;
            if(Mathf.Abs(z-marker.z)<7 && Mathf.Abs(x-marker.x)<marker.width+1.8f)return false;
        }
        var p=course.At(x,z);
        return !course.HitSolid(p,p,1.3f);
    }
    public static bool Contact(bool high,float across,float height) =>
        Mathf.Abs(across)<=1.32f && (high?height>=1.05f && height<=4.8f:height>=0 && height<=1.25f);

    public int Cross(long origin,Vector3 from,Vector3 to,bool canCollect) {
        if(to.z<=from.z)return 0;
        long previous=origin+Mathf.FloorToInt(from.z);
        if(previous>=First)next=System.Math.Max(next,1+(previous-First)/Spacing);
        int collected=0;
        // Advance the cursor even on a miss. Never cast the accumulated distance to float.
        while(Metres(next)-origin<=to.z) {
            long index=next++;
            float z=Metres(index)-origin;
            if(!canCollect || z<=from.z)continue;
            float target=course.Center(z)+Lane(index);
            var at=Vector3.Lerp(from,to,(z-from.z)/(to.z-from.z));
            if(Contact(High(index),at.x-target,at.y) && Open(z,target))collected+=High(index)?2:1;
        }
        return collected;
    }

    public void Show(long origin,float clock,bool visible) {
        for(int i=0;i<crystals.Length;i++) {
            long index=next+i;
            var gem=crystals[i];
            float z=Metres(index)-origin;
            float x=course.Center(z)+Lane(index);
            bool draw=visible && Open(z,x);
            if(gem.gameObject.activeSelf!=draw)gem.gameObject.SetActive(draw);
            if(!draw)continue;
            bool high=High(index);
            var filter=gem.GetComponent<MeshFilter>();
            var mesh=high?gold:aqua;
            if(filter.sharedMesh!=mesh)filter.sharedMesh=mesh;
            float t=clock*3+index%31;
            var p=course.At(x,z)+Vector3.up*((high?3.2f:1.18f)+.11f*Mathf.Sin(t));
            gem.SetPositionAndRotation(p,Quaternion.Euler(0,33*Mathf.Sin(t*.65f),6*Mathf.Sin(t)));
        }
    }
}

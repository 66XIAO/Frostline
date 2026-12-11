using UnityEngine;

// Support profiles follow the underside of the Blender skis and rescue-sled runners.
// The third component is the clearance built into the upturned tips, in metres.
public static class SnowSupport
{
    static readonly Vector3[] skis={
        new Vector3(-1.05f,.095f,.055f),new Vector3(-.85f,.115f,.025f),
        new Vector3(-.18f,.087f,.013f),new Vector3(.52f,.086f,.015f),
        new Vector3(.91f,.125f,.057f),new Vector3(1.12f,.065f,.155f)};
    static readonly Vector3[] runners={
        new Vector3(-2.63f,.074f,-.034f),new Vector3(1.94f,.074f,-.034f),
        new Vector3(2.45f,.074f,.036f),new Vector3(2.72f,.074f,.306f)};
    static readonly Vector3[] belly={new Vector3(-1.10f,.24f,.09f),new Vector3(-.45f,.46f,0),
        new Vector3(.45f,.46f,0),new Vector3(1.10f,.24f,.12f)};
    static readonly Vector3[] paws={new Vector3(-1.15f,.45f,0),new Vector3(0,.65f,0),new Vector3(1.15f,.56f,0)};

    public static Quaternion Orientation(AlpineCourse course,Vector3 center,float heading){
        float yaw=heading*Mathf.Deg2Rad;
        Vector3 f=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw)),r=new Vector3(f.z,0,-f.x);
        float Rise(Vector3 d){
            var a=center-d;var b=center+d;
            float ha=course.SnowHeight(a.x,a.z),hb=course.SnowHeight(b.x,b.z);
            if(course.IsSheer(center.z) && Mathf.Abs(course.LipDistance(center.z))<2 &&
               (course.LipDistance(a.z)<0)!=(course.LipDistance(b.z)<0))
                return (course.LipDistance(center.z)<0)==(course.LipDistance(b.z)<0)?hb-center.y:center.y-ha;
            return (hb-ha)*.5f;
        }
        f.y=Rise(f);r.y=Rise(r);
        return Quaternion.LookRotation(f,Vector3.Cross(f,r));
    }
    public static float Lift(AlpineCourse course,Vector3 center,Quaternion rotation,MountainEncounters.Ride ride){
        var sampler=new Sampler(course,center,rotation);
        if(ride==MountainEncounters.Ride.Both){sampler.Strip(-.61f,runners);sampler.Strip(.61f,runners);}
        else if(ride==MountainEncounters.Ride.None){sampler.Strip(-.22f,skis);sampler.Strip(.22f,skis);}
        else sampler.Strip(0,ride==MountainEncounters.Ride.Penguin?belly:paws);
        return sampler.lift;
    }
    struct Sampler {
        readonly AlpineCourse course;
        readonly Vector3 center;
        readonly Quaternion rotation;
        readonly bool cliff,upper;
        public float lift;
        public Sampler(AlpineCourse course,Vector3 center,Quaternion rotation){
            this.course=course;this.center=center;this.rotation=rotation;lift=0;
            cliff=course.IsSheer(center.z) && Mathf.Abs(course.LipDistance(center.z))<4;
            upper=course.LipDistance(center.z)<0;
        }
        Vector3 Point(float lane,float side,Vector3 section)=>center+rotation*new Vector3(lane+side*section.y,section.z,section.x);
        void Probe(Vector3 p){
            if(cliff && (course.LipDistance(p.z)<0)!=upper)return;
            lift=Mathf.Max(lift,course.SnowHeight(p.x,p.z)-p.y);
        }
        void Crossings(Vector3 a,Vector3 b,float start,float end){
            if(Mathf.Abs(end-start)<.0001f)return;
            for(float line=5*Mathf.Ceil(Mathf.Min(start,end)/5);line<Mathf.Max(start,end);line+=5)
                Probe(Vector3.LerpUnclamped(a,b,(line-start)/(end-start)));
        }
        void Edge(Vector3 a,Vector3 b){
            Probe(a);Probe(b);
            if(course.ResortActive){
                Crossings(a,b,a.x,b.x);Crossings(a,b,a.z,b.z);
                Crossings(a,b,a.x+a.z,b.x+b.z);
            }else{
                int n=Mathf.CeilToInt(Vector3.Distance(a,b)/.40f);
                for(int i=1;i<n;i++)Probe(Vector3.LerpUnclamped(a,b,i/(float)n));
            }
        }
        public void Strip(float lane,Vector3[] profile){
            for(int i=1;i<profile.Length;i++){
                var a=Point(lane,-1,profile[i-1]);var b=Point(lane,1,profile[i-1]);
                var c=Point(lane,-1,profile[i]);var d=Point(lane,1,profile[i]);
                Edge(a,c);Edge(b,d);Edge(a,b);Edge(c,d);
                Edge((a+b)*.5f,(c+d)*.5f);
                if(!course.ResortActive)continue;
                // Interior maxima can also occur on a five-metre grid vertex inside the strip.
                var normal=Vector3.Cross(b-a,c-a);
                float x0=Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)),x1=Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x));
                float z0=Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(c.z,d.z)),z1=Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(c.z,d.z));
                for(float x=5*Mathf.Ceil(x0/5);x<=x1;x+=5)for(float z=5*Mathf.Ceil(z0/5);z<=z1;z+=5){
                    float y=a.y-((x-a.x)*normal.x+(z-a.z)*normal.z)/normal.y;
                    var q=new Vector3(x,y,z);
                    Vector3 local=Quaternion.Inverse(rotation)*(q-center);
                    float t=Mathf.InverseLerp(profile[i-1].x,profile[i].x,local.z);
                    if(local.z>=profile[i-1].x && local.z<=profile[i].x &&
                       Mathf.Abs(local.x-lane)<=Mathf.Lerp(profile[i-1].y,profile[i].y,t))Probe(q);
                }
            }
        }
    }
}

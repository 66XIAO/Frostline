using UnityEngine;
using static AlpineArt;

// The two animals and the powder front are reused for the entire descent.
public sealed class MountainEncounters
{
    [System.Flags] public enum Ride { None=0, Penguin=1, Yeti=2, Both=3 }
    public Ride Companion {get;private set;}
    public bool YetiProne {get;private set;}
    public Transform AnimalRoot(int index) => animals[index].Root;
    readonly bool[] escaping=new bool[2];
    public void ReserveEscape(int index,bool active)=>escaping[index]=active;
    public void SampleEscape(int index,bool hopping){
        animals[index].Animate(clock,false,hopping,0,12,false,hopping?17:-1);
    }
    public float YetiPhase=>animals[1].StridePhase;
    public float AnimatedSoleLift(AlpineCourse course,Vector3 support,Quaternion surface){
        var rig=animals[Companion==Ride.Yeti?1:0];
        return rig.Sole ? rig.Sole.ExtraLift(course,rig.Root,support,surface) : 0;
    }
    public Vector3 YetiPaw(int limb)=>animals[1].PawPosition(limb);
    public int ContactCount=>animals[1].ContactCount;
    public float ContactPhase(int limb)=>animals[1].ContactPhase(limb);
    float paceScale=1;
    float FreeSpeed(int i)=>i==0?6.2f:7.4f*Mathf.Min(paceScale,1.75f);
    public void SetPace(float pace)=>paceScale=pace;
    public void SetTestRide(Ride ride,long distance,bool placeFree){
        if(Companion!=ride || placeFree)YetiProne=false;
        Companion=ride;
        for(int i=0;i<2;i++){
            remaining[i]=Has((Ride)(i+1))?float.PositiveInfinity:0;
            if(placeFree)runners[i]=distance+(i==0?18:10);
        }
    }
    public float Gap {get;private set;}
    readonly float[] remaining=new float[2];
    public Transform Sled {get;private set;}
    static readonly Vector3 Driver=new Vector3(0,.72f,1.43f);
    static readonly Vector3 PenguinBench=new Vector3(0,.69f,-.04f);
    static readonly Vector3 RearBench=new Vector3(0,.69f,-1.55f);
    public Vector3 Seat=>Companion==Ride.Both?Driver:Has(Ride.Yeti)?animals[1].Saddle:Has(Ride.Penguin)?animals[0].Saddle:Vector3.zero;
    public float Saddle => Seat.y;
    public bool Has(Ride kind)=>(Companion & kind)==kind;
    public float SpeedBonus => (Has(Ride.Penguin)?6f:0f)+(Has(Ride.Yeti)?(YetiProne?4.5f:8f)*paceScale:0f);
    readonly AnimalRig[] animals=new AnimalRig[2];
    readonly Transform[] clouds=new Transform[3];
    readonly MeshFilter[] billows=new MeshFilter[66];
    readonly Mesh[] nearCloud=new Mesh[4],farCloud=new Mesh[4];
    bool denseCloud;

    public void Dispose(){
        for(int i=0;i<4;i++){
            if(Application.isPlaying){
                Object.Destroy(nearCloud[i]);Object.Destroy(farCloud[i]);
            }else{
                Object.DestroyImmediate(nearCloud[i]);Object.DestroyImmediate(farCloud[i]);
            }
        }
    }
    void SetCloudDetail(bool near) {
        if(near==denseCloud)return;
        denseCloud=near;
        var models=near?nearCloud:farCloud;
        for(int i=0;i<billows.Length;i++)billows[i].sharedMesh=models[i%2==0?i/22:3];
    }
    readonly double[] runners=new double[2];
    readonly int[] passes=new int[2];
    public static float Pursuit(float seconds)=>Mathf.Lerp(11.5f,25f,Mathf.SmoothStep(0,1,Mathf.Clamp01(seconds/155f)));
    public static float SpawnLead(int i,float seconds)=>Mathf.Lerp(i==0?100:136,i==0?40:55,Mathf.Clamp01(seconds/150f));
    void SendAhead(int i,long distance){
        passes[i]++;
        runners[i]=distance+SpawnLead(i,clock)+8*Mathf.Sin(passes[i]*2.13f+i);
    }
    readonly bool[] freeContact=new bool[2];
    public bool TracksSnow(int i)=>freeContact[i];
    float clock,runSpeed;

    readonly AlpineCourse course;

    public MountainEncounters(Material mat,Transform root,AlpineCourse course)
    {
        this.course=course;
        Sled=AlpineModels.Place("RescueSled",mat,root,Vector3.zero);
        Sled.gameObject.SetActive(false);
        animals[0]=new AnimalRig(false,root,mat);
        animals[1]=new AnimalRig(true,root,mat);
        for(int i=0;i<4;i++){
            Color paint=i==3?Snow:Color.Lerp(new Color(.68f,.78f,.85f),Snow,(2-i)*.34f);
            nearCloud[i]=AlpineArt.Billow(paint,true);
            farCloud[i]=AlpineArt.Billow(paint,false);
        }
        int cursor=0;
        void Puff(Transform parent,Vector3 center,Vector3 scale,int shade) {
            var go=new GameObject("Shared powder");
            go.transform.SetParent(parent,false);
            go.transform.localPosition=center;
            go.transform.localScale=scale;
            var filter=billows[cursor++]=go.AddComponent<MeshFilter>();
            filter.sharedMesh=farCloud[shade];
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        for(int layer=0;layer<clouds.Length;layer++){
            var noise=new System.Random(85+layer);
            var group=clouds[layer]=new GameObject("Avalanche billows "+layer).transform;
            group.SetParent(root,false);
            for(int i=-5;i<=5;i++){
                float r=2.4f+(float)noise.NextDouble()*2.4f;
                var p=new Vector3(i*4.8f,r*.38f,(float)noise.NextDouble()*3f);
                Puff(group,p,new Vector3(r*1.5f,r*(1+layer*.30f),r),layer);
                Puff(group,p+new Vector3(-1.5f,r*.75f,-.7f),new Vector3(r*.7f,r*.64f,r*.8f),3);
            }
        }
    }
    public void OpenGap(float metres)=>Gap=Mathf.Clamp(Gap+metres,0,110);
    public void PinTrialGap() => Gap = 110f;
    public void Reset(long distance=0,float seconds=0,bool practice=false){
        Companion=Ride.None;YetiProne=false;runSpeed=0;remaining[0]=remaining[1]=0;Gap=72;if(practice)PinTrialGap();clock=seconds;
        runners[0]=distance+38;runners[1]=distance+(seconds>70?70:115);
        passes[0]=passes[1]=0;
    }
    public void AbsorbHit(long distance){
        if(Companion==Ride.None)return;
        if(Companion==Ride.Yeti && !YetiProne){YetiProne=true;return;}
        int lost=Has(Ride.Penguin)?0:1;
        Companion &= ~(Ride)(lost+1);remaining[lost]=0;
        if(lost==1)YetiProne=false;
        SendAhead(lost,distance);
    }
    public bool Advance(float dt,float forwardSpeed,long distance,bool practice=false)
    {
        clock+=dt;runSpeed=forwardSpeed;
        float pursuit=Pursuit(clock)+Mathf.Max(0,Gap-72)*.06f;
        if(practice)PinTrialGap();
        else Gap=Mathf.Clamp(Gap+(forwardSpeed-pursuit)*dt,0,110);
        for(int i=0;i<2;i++){
            Ride kind=(Ride)(i+1);
            if(Has(kind)){
                if((remaining[i]-=dt)>0)continue;
                Companion &= ~kind;if(i==1)YetiProne=false;SendAhead(i,distance);
            }else{
                runners[i]+=dt*FreeSpeed(i);
                if(runners[i]<distance-12)SendAhead(i,distance);
            }
        }
        return Gap<=0;
    }
    public Ride Present(long origin,float z,float x,float height,float yaw,bool interactive)
    {
        Ride found=Ride.None;
        for(int i=0;i<2;i++){
            var kind=(Ride)(i+1);
            int block=passes[i];
            var rig=animals[i];var animal=rig.Root;
            freeContact[i]=false;
            if(escaping[i] && !Has(kind))continue;
            if(!Has(kind)){
                float local=(float)(runners[i]-origin);
                bool visible=local-z<180 && local-z>=-19;
                animal.gameObject.SetActive(visible);
                if(!visible)continue;
                float pace=FreeSpeed(i);
                float wave=Mathf.Sin(clock*(i==0?1.4f:.8f)+block%11);
                float lane=(block%2==0?1:-1)*(i==0?1.4f:-2.8f)+wave*1.6f;
                float ax=course.Center(local)+lane;
                float across=(course.Center(local+.5f)-course.Center(local-.5f))*pace
                           +1.6f*(i==0?1.4f:.8f)*Mathf.Cos(clock*(i==0?1.4f:.8f)+block%11);
                float ahead=course.Ground(ax+across/pace*.4f,local+.4f);
                var ground=course.At(ax,local);
                float slope=Mathf.Clamp((ahead-ground.y)/.4f,-.65f,.35f);
                float clearance=0,fromLip=course.LipDistance(local);
                float freeJump=-1;
                if(course.IsSheer(local) && fromLip>=0 && fromLip<60){
                    float t=fromLip/pace;
                    float lip=local-fromLip-.01f;
                    clearance=Mathf.Max(0,course.Ground(ax,lip)-.21f*pace*t-.5f*SkiPhysics.Gravity*t*t-ground.y);
                    if(clearance>.04f) freeJump=Mathf.Lerp(16,26,1-Mathf.Clamp01(clearance/20));
                }
                freeContact[i]=clearance<.04f;
                rig.Animate(clock,false,!freeContact[i],wave*.42f,pace,false,freeJump);
                animal.position=ground+Vector3.up*(.06f+clearance);
                animal.rotation=Quaternion.Euler(-Mathf.Atan(slope)*Mathf.Rad2Deg,Mathf.Atan2(across,pace)*Mathf.Rad2Deg,wave*(i==0?6:2));
                if(interactive && Mathf.Abs(z-local)<2.2f && Mathf.Abs(x-ax)<2.5f && Mathf.Abs(height-clearance)<(i==0?1.6f:3.1f)){
                    freeContact[i]=false;Companion|=kind;found=kind;remaining[i]=i==0?18:21;
                }
            }
        }
        SetCloudDetail(Gap<(denseCloud?27:23));
        float front=z-Gap;
        for(int i=0;i<clouds.Length;i++){
            float depth=front-i*4;
            clouds[i].position=course.At(course.Center(depth)+Mathf.Sin(clock*1.3f+i)*1.2f,depth)
                +Vector3.up*(i*.85f+Mathf.Sin(clock*1.8f+i)*.6f);
            clouds[i].localScale=new Vector3(1,1+.12f*Mathf.Sin(clock*2+i),1);
        }
        return found;
    }

    public void SampleMounted(bool air,float edge,float jumpFrame=-1,float tuck=0,float twist=0,int fallStyle=0){
        for(int i=0;i<animals.Length;i++)
            if(Has((Ride)(i+1)))animals[i].Animate(clock,true,air,edge,runSpeed,Companion==Ride.Both,jumpFrame,tuck,twist,YetiProne && i==1,fallStyle);
    }

    public void MountPose(Transform pivot,float hipHeight,Vector3 seat){
        bool sled=Companion==Ride.Both;
        if(Sled.gameObject.activeSelf!=sled)Sled.gameObject.SetActive(sled);
        Vector3 support=pivot.TransformPoint(-seat-Vector3.up*hipHeight);
        if(sled)Sled.SetPositionAndRotation(support,pivot.rotation);
        for(int i=0;i<2;i++){
            var kind=(Ride)(i+1);
            if(!Has(kind))continue;
            var rig=animals[i];
            rig.Root.gameObject.SetActive(true);
            Vector3 bench=sled?(i==0?PenguinBench:RearBench):Vector3.zero;
            rig.Root.SetPositionAndRotation(support+pivot.rotation*bench,pivot.rotation);

        }
    }
}

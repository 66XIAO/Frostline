using UnityEngine;

// The rigid pieces retain the original Blender cloth, boot, glove and pole shapes.
public sealed class RacerPose
{
    public readonly Transform Root;
    readonly Transform torso,skis,seated;
    readonly Side[] sides=new Side[2];
    float fallAmount,recoveryStage;
    bool wasFallen;
    static readonly Vector3 HipCentre=new Vector3(0,.84f,-.09f);

    static Transform Joint(string name,Transform parent,Vector3 at){
        var joint=new GameObject(name).transform;
        joint.SetParent(parent,false);joint.localPosition=at;
        return joint;
    }

    sealed class Segment
    {
        public readonly Transform joint;
        readonly Vector3 axis;
        public Segment(string name,Vector3 from,Vector3 to,Transform root,Material mat){
            axis=to-from;
            joint=Joint(name+" joint",root,from);
            AlpineModels.Place(name,mat,joint,-from);
        }
        public void Aim(Vector3 from,Vector3 to,Quaternion frame){
            joint.SetPositionAndRotation(from,Quaternion.FromToRotation(frame*axis,to-from)*frame);
        }
        public float Length=>axis.magnitude;
    }

    sealed class Side
    {
        public readonly float sign;
        public readonly Segment thigh,shin,upper,forearm,pole;
        public readonly Transform boot,tip;
        public readonly Vector3 hip,knee,ankle,shoulder,elbow,hand,point;
        public bool planted,contactInterval;
        public Vector3 anchor;
        public Side(float s,Transform root,Material mat){
            sign=s;string suffix=s<0?"L":"R";
            hip=new Vector3(s*.17f,.85f,-.10f);
            knee=new Vector3(s*.26f,.56f,.21f);
            ankle=new Vector3(s*.22f,.27f,0);
            shoulder=new Vector3(s*.28f,1.32f,.095f);
            elbow=new Vector3(s*.44f,1.02f,-.07f);
            hand=new Vector3(s*.47f,1.08f,.27f);
            point=new Vector3(s*.59f,.08f,-.83f);
            thigh=new Segment("RaceThigh"+suffix,hip,knee,root,mat);
            shin=new Segment("RaceShin"+suffix,knee,ankle,root,mat);
            upper=new Segment("RaceArm"+suffix,shoulder,elbow,root,mat);
            forearm=new Segment("RaceForearm"+suffix,elbow,hand,root,mat);
            pole=new Segment("RacePole"+suffix,hand,point,root,mat);
            tip=Joint("Pole tip "+suffix,pole.joint,point-hand);
            boot=Joint("Ankle "+suffix,root,ankle);
            AlpineModels.Place("RaceBoot"+suffix,mat,boot,-ankle);
        }
    }

    public RacerPose(Material mat,Transform parent){
        Root=Joint("Athlete",parent,Vector3.zero);
        skis=AlpineModels.Place("RaceSkis",mat,Root,Vector3.zero);
        seated=AlpineModels.Place("RaceSeatedLegs",mat,Root,Vector3.zero);
        torso=Joint("Hips",Root,HipCentre);
        AlpineModels.Place("RaceTorso",mat,torso,-HipCentre);
        sides[0]=new Side(-1,Root,mat);sides[1]=new Side(1,Root,mat);
    }

    // Solve both rigid segments without scaling boots, skis or pole shafts.
    static Vector3 Limb(Segment upper,Segment lower,Vector3 start,Vector3 goal,Vector3 bend,Quaternion frame){
        Vector3 direction=(goal-start).normalized;
        float a=upper.Length,b=lower.Length;
        float length=Mathf.Clamp(Vector3.Distance(start,goal),Mathf.Abs(a-b)+.0001f,a+b-.0001f);
        float along=(a*a+length*length-b*b)/(2*length);
        Vector3 middle=start+direction*along+Vector3.ProjectOnPlane(bend,direction).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector3 end=start+direction*length;
        upper.Aim(start,middle,frame);lower.Aim(middle,end,frame);
        return end;
    }

    public void Sample(MountainEncounters.Ride ride,float edge,float pace,float clock,float lean,float mobility,
        float tuck,float twist,float reach,float compression,bool airborne,bool fallen,int struggles,int style,
        float phase,float strength,float dt,AlpineCourse course)
    {
        bool mounted=ride!=MountainEncounters.Ride.None;
        if(fallen && !wasFallen)recoveryStage=0;
        if(dt>=.5f || mounted){fallAmount=fallen?1:0;recoveryStage=struggles;}
        fallAmount=Mathf.MoveTowards(fallAmount,fallen?1:0,dt*(fallen?6:3.2f));
        recoveryStage=Mathf.MoveTowards(recoveryStage,fallen?struggles:3,dt*5);
        wasFallen=fallen;
        skis.gameObject.SetActive(!mounted);
        seated.gameObject.SetActive(mounted);
        float rhythm=Mathf.Sin(clock*4.1f),sway=Mathf.Sin(clock*2.7f+.6f);
        float push=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.22f,.60f,phase))*strength;
        float load=mounted?0:compression+.025f*mobility*(1+rhythm)*pace+.055f*push;
        Vector3 localUp=Root.InverseTransformDirection(Vector3.up);
        Vector3 hip=HipCentre+new Vector3(mounted?0:Mathf.Clamp(localUp.x*.27f,-.14f,.14f)-edge*.075f*mobility,
            -load,-load*.26f);
        float rise=Mathf.Clamp01(recoveryStage*.5f);
        var lowHip=new Vector3(style==2?.085f:0,Mathf.Lerp(.23f,.46f,rise),Mathf.Lerp(.30f,.04f,rise));
        torso.localPosition=Vector3.Lerp(hip,lowHip,fallAmount);
        Quaternion frame=Root.rotation;
        if(!airborne){
            var heading=Vector3.ProjectOnPlane(Root.forward,Vector3.up);
            if(heading.sqrMagnitude>.001f)frame=Quaternion.Slerp(Root.rotation,Quaternion.LookRotation(heading),.9f*(1-fallAmount));
        }
        Quaternion upright=frame*Quaternion.Euler(lean+mobility*(rhythm*1.5f+pace*3)+tuck*18+push*13,
            edge*mobility*7+twist*14,-edge*mobility*9);
        var down=Root.rotation*Quaternion.Euler(Mathf.Lerp(style==1?72:82,28,rise),style==2?9:0,style==2?-11:style==1?5:0);
        torso.rotation=Quaternion.Slerp(upright,down,fallAmount);
        foreach(var leg in sides){
            float s=leg.sign;
            Vector3 hipJoint=torso.position+Root.rotation*(leg.hip-HipCentre);
            var ankle=leg.ankle;
            if(mounted){
                bool sled=ride==MountainEncounters.Ride.Both;
                float width=sled?.32f:ride==MountainEncounters.Ride.Yeti?.60f:.52f;
                ankle=HipCentre+new Vector3(s*width,-(sled?.48f:.42f),sled?.38f:.15f+.05f*tuck);
            }
            var kneeHint=new Vector3(s*(mounted?1.2f:.18f+.25f*Mathf.Abs(edge)),.12f,1);
            var foot=Limb(leg.thigh,leg.shin,hipJoint,Root.TransformPoint(ankle),Root.rotation*kneeHint,Root.rotation);
            leg.boot.SetPositionAndRotation(foot,Root.rotation*Quaternion.Euler(mounted?12:0,mounted?s*12:0,0));
            PoseArm(leg,mounted,edge,mobility,rhythm,sway,tuck,reach,fallAmount,rise,style,phase,strength,course);
        }
    }

    void PoseArm(Side arm,bool mounted,float edge,float mobility,float rhythm,float sway,float tuck,float reach,
        float fall,float rise,int style,float phase,float strength,AlpineCourse course)
    {
        float s=arm.sign;
        Vector3 shoulder=torso.TransformPoint(arm.shoulder-HipCentre);
        Vector3 usual=torso.TransformPoint(arm.hand-HipCentre+
            new Vector3(s*(.08f*reach+.035f*mobility*sway),.06f*mobility*(s*edge+rhythm)-.08f*tuck,
                mounted?.12f+.07f*tuck:0));
        float cycle=Mathf.Repeat(phase-.22f,1);
        float sweep=cycle<.38f?Mathf.SmoothStep(0,1,cycle/.38f):1-Mathf.SmoothStep(0,1,(cycle-.38f)/.62f);
        var drive=shoulder+Root.rotation*new Vector3(s*.20f,Mathf.Lerp(.02f,-.49f,sweep),Mathf.Lerp(.42f,-.32f,sweep));
        Vector3 goal=Vector3.Lerp(usual,drive,strength);
        var brace=Root.TransformPoint(new Vector3(s*(style==1?.60f:.40f),.12f+.15f*rise,
            (style==0?1.14f:style==1?.71f:s<0?.59f:1.04f)-rise*.35f));
        goal=Vector3.Lerp(goal,brace,fall);
        bool contact=!mounted && strength>.05f && fall<.01f && phase>=.22f && phase<=.60f;
        if(contact && !arm.contactInterval){
            arm.anchor=Root.TransformPoint(new Vector3(s*.53f,0,.13f));
            arm.anchor.y=course.SnowHeight(arm.anchor.x,arm.anchor.z);
            arm.planted=true;
        }
        if(!contact)arm.planted=false;
        arm.contactInterval=contact;
        float length=arm.pole.Length;
        float reachArm=arm.upper.Length+arm.forearm.Length-.003f;
        if(arm.planted){
            Vector3 axis=shoulder-arm.anchor;float distance=axis.magnitude;axis/=Mathf.Max(distance,.001f);
            if(distance>length+reachArm || distance<length-reachArm)arm.planted=false;
            else{
                var candidate=arm.anchor+(goal-arm.anchor).normalized*length;
                if(Vector3.Distance(candidate,shoulder)>reachArm){
                    float along=(length*length+distance*distance-reachArm*reachArm)/(2*distance);
                    var radial=Vector3.ProjectOnPlane(goal-arm.anchor,axis);
                    if(radial.sqrMagnitude<.001f)radial=Vector3.ProjectOnPlane(Root.forward,axis);
                    candidate=arm.anchor+axis*along+radial.normalized*Mathf.Sqrt(Mathf.Max(0,length*length-along*along));
                }
                goal=candidate;
            }
        }
        Vector3 grip=Limb(arm.upper,arm.forearm,shoulder,goal,Root.rotation*new Vector3(s,.1f,-.6f),torso.rotation);
        arm.pole.joint.gameObject.SetActive(!mounted);
        if(mounted)return;
        Vector3 trail=Vector3.Lerp(arm.point-arm.hand,new Vector3(s*.22f,-.25f,-1.2f),fall);
        trail+=new Vector3(0,.30f*sweep,-.12f*sweep)*strength;
        Vector3 tip=arm.planted?arm.anchor:grip+Root.rotation*trail.normalized*length;
        if(!arm.planted){
            float floor=course.SnowHeight(tip.x,tip.z)+.04f;
            if(tip.y<floor){
                float dy=Mathf.Clamp(floor-grip.y,-length,length);
                tip=grip+Vector3.up*dy+Vector3.ProjectOnPlane(tip-grip,Vector3.up).normalized*Mathf.Sqrt(length*length-dy*dy);
            }
        }
        arm.pole.Aim(grip,tip,Root.rotation);
    }
}

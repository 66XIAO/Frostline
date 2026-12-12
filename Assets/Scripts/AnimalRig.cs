using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class AnimalRig
{
    // The public build always uses the rebuilt companions, even if private packs
    // happen to be present in a developer checkout.
#if FROSTLINE_LEGACY_PACKS
    public static bool LegacyPacks=>true;
#else
    public static bool LegacyPacks=>false;
#endif
    public readonly Transform Root;
    readonly GameObject model;
    public readonly RiderSole Sole;
    readonly Dictionary<string,AnimationClip> clips=new Dictionary<string,AnimationClip>();
    readonly Transform saddleBone,hips,head;
    readonly RiderBack back;
    readonly bool yeti;
    public Vector3 Saddle {get;private set;}
    string current;
    float lastClock,phase,bank;
    readonly Transform facing;
    readonly Quaternion downhill;
    readonly Transform[] joints;
    readonly Quaternion[] previousRotations;
    readonly Vector3[] previousPositions;
    float transition;
    Vector3 previousFacingOffset;
    readonly Transform[] paws,upperLimbs,lowerLimbs;
    static readonly float[] SprintContacts={.43f,.53f,0,.10f};
    public float StridePhase {get;private set;}
    public Vector3 PawPosition(int limb)=>paws[limb].position;
    public int ContactCount=>4;
    public float ContactPhase(int limb)=>SprintContacts[limb];

    readonly TrailCompanion trail;
    public AnimalRig(bool isYeti,Transform parent,Material material)
    {
        yeti=isYeti;
        Root=new GameObject(yeti?"Frostback yeti":"Emperor penguin").transform;
        Root.SetParent(parent,false);
        string path=yeti?"Riders/yeti":"Riders/slate-orange";
        facing=new GameObject("Downhill alignment").transform;
        facing.SetParent(Root,false);
        var source=LegacyPacks?Resources.Load<GameObject>(path):null;
        if(!source) {
            trail=new TrailCompanion(yeti,facing,material);
            paws=trail.Limbs;
            Animate(0,false,false,0);
            return;
        }
        model=UnityEngine.Object.Instantiate(source,facing,false);
        Sole=model.GetComponent<RiderSole>();
        back=model.GetComponent<RiderBack>();
        var playback=model.GetComponent<Animation>();
        if(playback) playback.enabled=false;
        foreach(var clip in Resources.LoadAll<AnimationClip>(path)) clips[clip.name]=clip;

        var bones=model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name) => Array.Find(bones,t=>t.name==name) ??
            throw new InvalidOperationException("Missing "+path+" bone "+name);
        saddleBone=Bone("spine");
        hips=Bone(yeti?"hips":"body");head=Bone("head");
        if(yeti){
            paws=new[]{Bone("foot_L"),Bone("foot_R"),Bone("hand_L"),Bone("hand_R")};
            upperLimbs=new[]{Bone("thigh_L"),Bone("thigh_R"),Bone("upperarm_L"),Bone("upperarm_R")};
            lowerLimbs=new[]{Bone("shin_L"),Bone("shin_R"),Bone("forearm_L"),Bone("forearm_R")};
        }
        // Infer the FBX's forward axis in bind pose, before sampling any locomotion.
        Vector3 dir=Root.InverseTransformPoint(Bone("head").position)-
                    Root.InverseTransformPoint(Bone(yeti?"hips":"tail").position);
        downhill=facing.localRotation=Quaternion.Euler(0,-Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,0);
        facing.localScale=Vector3.one*(yeti?1:.90f);
        var coat=yeti?Resources.Load<Texture2D>("Riders/T_Yeti_BaseColor"):null;
        foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            bool hidden=skin.name.StartsWith("Acc_Crystals") || skin.name.StartsWith("Prop_Snowball") || skin.name.StartsWith("Acc_Beanie");
            skin.enabled=!hidden;
            if(hidden) continue;
            skin.updateWhenOffscreen=true;
            if(!yeti || !coat) continue;
            var materials=skin.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                if(materials[i].name!="Fur" && materials[i].name!="Skin")continue;
                var block=new MaterialPropertyBlock();
                block.SetTexture("_MainTex",coat);
                skin.SetPropertyBlock(block,i);
            }
        }
        joints=model.GetComponentsInChildren<Transform>(true);
        previousRotations=new Quaternion[joints.Length];
        previousPositions=new Vector3[joints.Length];
        Animate(0,false,false,0);
    }

    // Sampling follows the simulation clock, so pausing or rotating the entire mount never adds root motion.
    public void Animate(float clock,bool riding,bool air,float edge,float speed=8f,bool stacked=false,
                        float jumpFrame=-1,float tuck=0,float twist=0,bool prone=false,int fallStyle=0)
    {
        if(trail!=null) {
            bool reset=clock<lastClock;
            float delta=Mathf.Clamp(clock-lastClock,0,.1f);
            lastClock=clock;
            float cadence=Mathf.Lerp(1.65f,2.65f,Mathf.InverseLerp(5,50,speed));
            StridePhase=reset?0:Mathf.Repeat(StridePhase+delta*cadence,1);
            trail.Animate(clock,StridePhase,reset?1:delta,edge,air,stacked,prone,tuck,twist,SprintContacts);
            Saddle=trail.Seat;
            return;
        }
        string move;
        if(yeti && prone)move="Belly";
        else if(stacked)move=yeti?"Passenger":"Slide";
        else if(yeti) move=air || jumpFrame>=0?"Jump":"Sprint";
        else if(air) move="Flap";
        else if(riding && Mathf.Abs(edge)>.24f) move=edge<0?"SteerLeft":"SteerRight";
        else move=riding?"Boost":"Slide";
        float dt=Mathf.Clamp(clock-lastClock,0,.1f);
        if(current!=move || clock<lastClock){
            transition=current!=null && clock>=lastClock ? .14f : 0;
            previousFacingOffset=facing.localPosition;
            for(int i=0;i<joints.Length;i++){
                previousRotations[i]=joints[i].localRotation;
                previousPositions[i]=joints[i].localPosition;
            }
            phase=0;current=move;
        }
        lastClock=clock;
        bool quad=move=="Sprint" || move=="Passenger" || move=="Belly";
        var clip=clips[quad?"Pose_Quad_Stand":move];
        float duration=move=="Sprint"?1f:Mathf.Max(.001f,clip.length);
        float rate=move=="Sprint"?Mathf.Lerp(1.65f,2.65f,Mathf.InverseLerp(5,50,speed)):1;
        phase=Mathf.Repeat(phase+dt*rate,duration);
        StridePhase=phase/duration;
        facing.localPosition=Vector3.zero;
        facing.localRotation=downhill;
        clip.SampleAnimation(model,move=="Jump"?Mathf.Clamp(jumpFrame<0?18:jumpFrame,0,36)/36*clip.length:quad?0:phase);
        if(move=="Sprint")Sprint(StridePhase,stacked?.32f:1);
        if(move=="Belly")BellySlide(fallStyle,clock);
        if(move=="Passenger"){
            // Seat the pelvis over the rear pad, plant the feet forward and brace with the hands.
            var hips=Root.InverseTransformPoint(upperLimbs[0].position);
            var rightHip=Root.InverseTransformPoint(upperLimbs[1].position);
            facing.localPosition+=Vector3.up*(.31f-(hips.y+rightHip.y)*.5f);
            for(int i=0;i<4;i++){
                Vector3 current=Root.InverseTransformPoint(paws[i].position);
                float side=Mathf.Sign(current.x);
                Vector3 target=i<2?new Vector3(side*.38f,-.10f,.54f):new Vector3(side*.60f,.18f,.31f);
                AimLeg(upperLimbs[i],lowerLimbs[i],paws[i],Root.TransformPoint(target));
            }
        }
        if(move=="Jump"){
            // Keep a load-bearing back under the rider through the source clip's upright leap.
            if(riding)PitchBack(18+8*Mathf.Sin(Mathf.PI*Mathf.Clamp01(jumpFrame/36)));
            // Physics carries the whole mount. Remove the FBX's second vertical flight.
            float sole=Mathf.Min(Root.InverseTransformPoint(paws[0].position).y,Root.InverseTransformPoint(paws[1].position).y);
            facing.localPosition=Vector3.up*(.15f-sole);
            for(int i=0;i<4;i++){
                Bend(upperLimbs[i],Root.right,(i<2?-30:32)*tuck);
                Bend(lowerLimbs[i],Root.right,(i<2?55:-42)*tuck);
            }
            Bend(saddleBone,Root.up,twist*16);
        }
        if(transition>0){
            transition=Mathf.Max(0,transition-dt);
            float blend=Mathf.SmoothStep(0,1,1-transition/.14f);
            facing.localPosition=Vector3.Lerp(previousFacingOffset,facing.localPosition,blend);
            for(int i=0;i<joints.Length;i++){
                joints[i].localRotation=Quaternion.Slerp(previousRotations[i],joints[i].localRotation,blend);
                joints[i].localPosition=Vector3.Lerp(previousPositions[i],joints[i].localPosition,blend);
            }
        }
        if(yeti){
            bank=Mathf.Lerp(bank,edge*(prone?3:stacked?14:8),1-Mathf.Exp(-12*dt));
            float breath=stacked?Mathf.Sin(clock*5)*1.8f:0;
            facing.localRotation=Quaternion.Euler(breath,0,-bank)*downhill;
        }
        if(riding || clock==0){
            var spine=Root.InverseTransformPoint(saddleBone.position);
            float station=Mathf.Lerp(spine.z,Root.InverseTransformPoint(head.position).z,yeti?.045f:.15f);
            Saddle=back.Surface(Root,spine,station);
        }
    }

    void PitchBack(float degrees){
        var axis=Root.InverseTransformPoint(head.position)-Root.InverseTransformPoint(hips.position);
        Bend(hips,Root.right,Mathf.Atan2(axis.y,axis.z)*Mathf.Rad2Deg-degrees);
    }

    void BellySlide(int style,float clock){
        PitchBack(style==2?10:style==1?7:3);
        var pelvis=Root.InverseTransformPoint(hips.position);
        facing.localPosition+=Vector3.up*(.36f-pelvis.y);
        for(int i=0;i<4;i++){
            var limb=Root.InverseTransformPoint(upperLimbs[i].position);
            float side=Mathf.Sign(limb.x);
            bool rear=i<2;
            float spread=rear?.30f:style==1?.72f:.57f;
            float stretch=rear?-.73f:style==1?.24f:.65f;
            if(style==2 && i==0){spread=.65f;stretch=-.27f;}
            var target=new Vector3(side*spread,.18f,limb.z+stretch+.04f*Mathf.Sin(clock*3+i));
            AimLeg(upperLimbs[i],lowerLimbs[i],paws[i],Root.TransformPoint(target));
        }
    }

    static void Bend(Transform bone,Vector3 worldAxis,float angle){
        bone.rotation=Quaternion.AngleAxis(angle,worldAxis)*bone.rotation;
    }

    void Sprint(float cycle,float stride){
        // A short contact stroke followed by a longer recovery gives two periods
        // with all four limbs off the ground. Solve wrists and ankles back to the snow.
        const float stance=.29f;
        float pulse=.16f*(1-Mathf.Cos((cycle-.13f)*Mathf.PI*4))*.5f;
        facing.localPosition=Vector3.up*((pulse-.065f)*stride);
        Bend(saddleBone,Root.right,7*stride*Mathf.Sin(cycle*2*Mathf.PI));
        for(int i=0;i<4;i++){
            float t=Mathf.Repeat(cycle-SprintContacts[i],1);
            bool planted=t<stance;
            float fraction=planted?t/stance:(t-stance)/(1-stance);
            float sweep=planted?1-2*fraction:2*Mathf.SmoothStep(0,1,fraction)-1;
            var foot=paws[i];var upper=upperLimbs[i];var lower=lowerLimbs[i];
            Vector3 contact=Root.InverseTransformPoint(foot.position);
            float reachHeight=(i<2?.14f:.19f)+(planted?0:Mathf.Sin(fraction*Mathf.PI)*(i<2?.48f:.42f));
            contact.y=Mathf.Lerp(contact.y,reachHeight,stride);
            contact.z+=stride*sweep*(i<2?.58f:.52f);
            AimLeg(upper,lower,foot,Root.TransformPoint(contact));
        }
    }
    static void AimLeg(Transform upper,Transform lower,Transform end,Vector3 target){
        Vector3 a=upper.position,b=lower.position,c=end.position;
        float first=(b-a).magnitude,second=(c-b).magnitude;
        Vector3 dir=(target-a).normalized;
        float d=Mathf.Clamp((target-a).magnitude,Mathf.Abs(first-second)+.001f,first+second-.001f);
        float along=(first*first+d*d-second*second)/(2*d);
        Vector3 pole=Vector3.ProjectOnPlane(b-a,dir).normalized;
        var elbow=a+dir*along+pole*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
        upper.rotation=Quaternion.FromToRotation(b-a,elbow-a)*upper.rotation;
        lower.rotation=Quaternion.FromToRotation(end.position-lower.position,a+d*dir-lower.position)*lower.rotation;
    }
}

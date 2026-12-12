using UnityEngine;
using static AlpineCourse;

public sealed partial class DownhillRun : MonoBehaviour
{
    enum Stage { Lodge, Launch, Skiing, Paused, Rescue }
    float panorama, launchTime;
    Vector3 launchEye;
    Quaternion launchRotation;
    float launchFov;
    Stage stage,resumeStage;
    Material courseMaterial;
    AlpineCourse course;
    MountainWeather weather;
    GateContact gateContact;
    AuroraLine aurora;
    System.Action<bool> gateFeedback;
    float rideBoost;
    MountainEncounters encounters;
    long origin,checkpoint,bestDistance;
    long Distance => origin+Mathf.FloorToInt(z);
    string rescueCause="";
    bool braking;
    bool tuningPanel,practice;
    SkiPhysics.Handling handling=SkiPhysics.Handling.Carve;
    SkiPhysics.Handling ActiveHandling=SkiPhysics.Handling.QuickClassic;
    SkiPhysics.Handling CurrentHandling=>practice?ActiveHandling:SkiPhysics.Handling.QuickClassic;
    RacerPose athlete;
    MountainEncounters.Ride testRide=MountainEncounters.Ride.Yeti;
    int testPace=2;
    bool testResort;

    SnowWake wake;
    AlpineAudio sound;
    Transform pivot,rider;
    readonly RiderChase orbit = new RiderChase();
    Camera chase;
    float x,z,h,vy,speed,steer,time,grace,dip,feedbackTime;
    float heading, takeoffPitch, impactCompression, recovery, simulationTime;
    Vector2 velocity;
    bool onIce, charging, audioSettings;
    float queuedJump, jumpStroke, streamline;
    Vector2 jumpOrigin,pendingFlick;
    int score,gates,combo,checkpointGates,checkpointScore;
    const int StrugglesToStand=3;
    bool fallen,insideSolid;
    int struggles,fallStyle;
    float polePhase,poleStrength;
    string feedback="";
    bool airborne,help,grab,didGrab;
    Vector2 leftStick,rightStick;
    Vector3 turnAxis;
    Quaternion trickRotation=Quaternion.identity;
    string activeTrick,lastTrick;
    int trickPoints;
    float airTime,landingPoseTime;
    float turnTime;
    bool stunt,committed;
    int finishedTurns,leftId=-1,rightId=-1;
    const float TurnDuration=.69f;


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartGame()
    {
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Downhill")
            new GameObject("Frostline").AddComponent<DownhillRun>();
    }
    void Awake()
    {
        Application.targetFrameRate=60; QualitySettings.vSyncCount=0;
        Screen.orientation=ScreenOrientation.LandscapeLeft;Screen.sleepTimeout=SleepTimeout.NeverSleep;
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=90;RenderSettings.fogEndDistance=265;
        RenderSettings.fogColor=new Color(.90f,.85f,.78f);

        var mat=courseMaterial=new Material(Resources.Load<Shader>("SnowColor")){enableInstancing=SystemInfo.supportsInstancing};
        course=new AlpineCourse(mat,transform);encounters=new MountainEncounters(mat,transform,course);
        aurora=new AuroraLine(transform,mat,course);
        wake=new SnowWake(transform,course);
        pivot=new GameObject("Centre of mass").transform;pivot.SetParent(transform,false);
        athlete=new RacerPose(mat,pivot);rider=athlete.Root;
        chase=new GameObject("Downhill camera").AddComponent<Camera>();chase.transform.SetParent(transform,false);
        chase.clearFlags=CameraClearFlags.Skybox;chase.nearClipPlane=.17f;chase.farClipPlane=290;
        chase.gameObject.AddComponent<AudioListener>();
        sound = new AlpineAudio(gameObject);
        weather=new MountainWeather(transform);
        chase.gameObject.AddComponent<RideShadows>().Initialize(rider,encounters,weather);
        handling=(SkiPhysics.Handling)Mathf.Clamp(PlayerPrefs.GetInt("testHandling",3),0,3);
        testPace=Mathf.Clamp(PlayerPrefs.GetInt("resortTrialPace",2),0,3);
        testResort=PlayerPrefs.GetInt("trialResort",0)!=0;
        testRide=(MountainEncounters.Ride)Mathf.Clamp(PlayerPrefs.GetInt("testRide",2),0,3);
        LoadTurnRadii();LoadRideSettings();
        gateContact=new GateContact(rider,encounters);
        gateFeedback=OnGateContact;
        encounters.SetPace(1.55f);
        bestDistance=GetMapRecord(lodgeResort);
        course.SetResort(lodgeResort);
        Restart();stage=Stage.Lodge;Panorama(0);
    }
    void Panorama(float dt){
        panorama+=dt*.13f;
        Vector3 focus=course.At(x,z)+Vector3.up*1.2f;
        Vector3 eye=focus+new Vector3(2.35f*Mathf.Sin(panorama),3.2f+.42f*Mathf.Cos(panorama),-6.4f+1.2f*Mathf.Cos(panorama));
        eye.y=Mathf.Max(eye.y,course.Ground(eye.x,eye.z)+1.2f);
        chase.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus+Vector3.forward*1.5f-Vector3.up*.19f-eye));
        chase.fieldOfView=48;
    }
    void Launch(){
        launchEye=chase.transform.position;launchRotation=chase.transform.rotation;launchFov=chase.fieldOfView;
        practice=false;course.SetResort(lodgeResort);bestDistance=GetMapRecord(lodgeResort);
        Restart();stage=Stage.Launch;launchTime=0;
        AnimateLaunch(0);
    }
    void AnimateLaunch(float dt){
        launchTime+=dt;
        float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(launchTime/1.35f));
        Pose(0,true);
        chase.transform.SetPositionAndRotation(Vector3.Lerp(launchEye,chase.transform.position,t)+Vector3.up*(.65f*Mathf.Sin(t*Mathf.PI)),
            Quaternion.Slerp(launchRotation,chase.transform.rotation,t));
        chase.fieldOfView=Mathf.Lerp(launchFov,chase.fieldOfView,t);
        if(launchTime>=1.35f){stage=Stage.Skiing;ReleaseSticks();}
    }
    void Restart()
    {
        checkpoint=checkpointScore=checkpointGates=score=gates=combo=0;time=0;
        Respawn();
    }
    void Respawn()
    {
        orbit.Reset();
        int cycle=course.ResortActive?ChairliftMountain.RunLength:Cycle;
        origin=checkpoint/cycle*cycle;z=checkpoint-origin;course.Stream(origin,z);x=course.Center(z);h=vy=steer=dip=0;grace=1.1f;speed=13;
        velocity = new Vector2(0, speed);
        heading = impactCompression = recovery = simulationTime = 0;
        onIce = braking = false;
        airborne=fallen=insideSolid=false;struggles=0;polePhase=poleStrength=0;
        ClearTrick();ResetRideLoss();score=checkpointScore;gates=checkpointGates;combo=0;
        foreach(var marker in course.markers){
            marker.used=marker.z<z;
            if(marker.kind==Feature.Gate)marker.RestoreGate();
        }
        rideBoost=0;encounters.Reset(checkpoint,time,practice);encounters.Present(origin,z,x,0,0,false);
        aurora.Reset(checkpoint);aurora.Show(origin,time,!practice);
        wake.Reset();ReleaseSticks();stage=Stage.Skiing;feedbackTime=0;Pose(1,true);
        gateContact.Reset();weather.Update(Distance,chase,0,true,time);
    }
    void ReleaseSticks(){EndOrbit();leftId=rightId=-1;leftStick=rightStick=pendingFlick=Vector2.zero;charging=false;jumpStroke=queuedJump=streamline=0;}
    void ClearTrick(){pendingFlick=Vector2.zero;trickRotation=Quaternion.identity;stunt=grab=didGrab=committed=false;finishedTurns=trickPoints=0;turnTime=airTime=landingPoseTime=0;}
    void Say(string words){feedback=words;feedbackTime=1.5f;}
    void Jump(float power)
    {
        if(airborne || fallen)return;
        ClearTrick();
        airborne = true;
        sound.LiftOff();
        committed = charging;
        charging = false;
        // Add the vertical speed already carried along the snow into the jump.
        float slope = SurfaceRise(x, z, velocity.normalized);
        vy = power + Mathf.Clamp(slope, -.38f, .26f) * speed;
        takeoffPitch = Mathf.Atan(slope) * -Mathf.Rad2Deg;
        wake.BreakTrack();
        wake.Spray(course.At(x,z),9,steer);
    }
    void Stumble(string reason)
    {
        if(grace>0 || fallen)return;
        var ride=encounters.Companion;
        bool penguin=encounters.Has(MountainEncounters.Ride.Penguin);
        bool ejectYeti=ride==MountainEncounters.Ride.Yeti && encounters.YetiProne;
        if(penguin || ejectYeti){
            PlayRideLoss(ride,ejectYeti);
            sound.AnimalExit(ejectYeti);
            if(ride==MountainEncounters.Ride.Both)sound.SledBreak();
        }
        if(ride==MountainEncounters.Ride.None){
            fallen=true;struggles=0;ReleaseSticks();poleStrength=0;
            Say("FALL / TAP TO RISE");
        }else{
            encounters.AbsorbHit(Distance);
            Say(ride==MountainEncounters.Ride.Both?"SLED BREAK / PENGUIN AWAY":
                penguin?"PENGUIN AWAY":ejectYeti?"YETI AWAY":"YETI / BELLY SLIDE");
        }
        ClearTrick();aurora.Break();combo=0;grace=1.45f;
        velocity=velocity.normalized*Mathf.Max(3f,speed*(fallen?.48f:.78f));
        speed=velocity.magnitude;
        RecoverFromImpact(.22f);wake.Spray(course.At(x,z),26,steer);sound.Collision();
    }
    void DebugImpact(){
        if(!practice || stage!=Stage.Skiing || fallen)return;
        grace=0;Stumble("IMPACT  /  RECOVER");Pose(0,false);
    }
    void Struggle(){
        if(stage!=Stage.Skiing || !fallen || airborne)return;
        if(++struggles<StrugglesToStand){wake.Spray(course.At(x,z),6,0);return;}
        fallen=false;grace=1.45f;struggles=0;
        course.ClearSolid(ref x,ref z,.4f);insideSolid=false;
        speed=Mathf.Max(6,velocity.magnitude);velocity=new Vector2(0,speed);
        ReleaseSticks();Say("BACK ON SKIS");
    }
    void RecordDistance(){
        if(practice || Distance<=bestDistance)return;
        bestDistance=Distance;PlayerPrefs.SetString(course.ResortActive?"bestResortDistance":"bestDistance",bestDistance.ToString());PlayerPrefs.Save();
    }
    void Rescue(string cause){
        rescueCause=cause;RecordDistance();stage=Stage.Rescue;ReleaseSticks();
    }
    void PauseRun(){
        if(stage!=Stage.Skiing && stage!=Stage.Launch)return;
        resumeStage=stage;stage=Stage.Paused;RecordDistance();ReleaseSticks();
    }
    void ResumeRun(){ReleaseSticks();stage=resumeStage;help=false;}
    void OnApplicationPause(bool paused){if(paused)PauseRun();}
    void OnApplicationFocus(bool focus){if(!focus)PauseRun();}
    void Update()
    {
        sound.Mix(stage == Stage.Skiing || stage == Stage.Launch, stage == Stage.Paused, airborne, onIce, speed, steer, braking, encounters.Gap, weather.Wind, weather.Daylight, encounters.Companion);
        if(Input.GetKeyDown(KeyCode.Escape)){
            if(radiusPanel){radiusPanel=false;return;}
            if(tuningPanel){tuningPanel=false;return;}
            if(audioSettings){audioSettings=false;PlayerPrefs.Save();return;}
            if(help){help=false;return;}
            if(stage==Stage.Paused)ResumeRun();else PauseRun();
            return;
        }
        if(stage!=Stage.Skiing){
            if(stage==Stage.Lodge)Panorama(Time.deltaTime);
            if(stage==Stage.Launch)AnimateLaunch(Mathf.Min(Time.deltaTime,.05f));
            if(stage!=Stage.Paused)weather.Update(Distance,chase,Mathf.Min(Time.deltaTime,.05f),false,time);
            return;
        }
        float dt=Mathf.Min(Time.deltaTime,.05f);
        ReadControls(out float edge,out bool brake,out Vector2 trick,out bool hold);
        braking=brake;
        float startX=x, startZ=z;
        long startOrigin=origin;
        simulationTime += dt;
        while (simulationTime >= SkiPhysics.Step && stage == Stage.Skiing)
        {
            simulationTime -= SkiPhysics.Step;
            Simulate(SkiPhysics.Step, edge, brake, trick, hold);
        }
        var previousRide=encounters.Companion;
        var friend=encounters.Present(origin,z,x,h,heading,stage==Stage.Skiing && !practice && !fallen);
        if(friend!=MountainEncounters.Ride.None){
            EmitMountChange(previousRide,encounters.Companion);score+=150*aurora.Multiplier;Say(encounters.Companion==MountainEncounters.Ride.Both?"DUO  /  BOOST + SHIELD":friend==MountainEncounters.Ride.Penguin?"PENGUIN  /  SPEED BOOST":"YETI  /  BOOST + SHIELD");
        }
        aurora.Show(origin,time,!practice);
        Pose(dt, false);
        TickRideLoss(dt);
        wake.SetAurora(aurora.Active);
        if(wake.Tick(course.At(x,z), !airborne && !fallen, steer, heading, dt, encounters) && !encounters.YetiProne)sound.Paw(speed);
        if(stage==Stage.Skiing){
            gateContact.Update(course.markers,encounters.Companion,startX,startZ+(startOrigin-origin),x,z,
                               startOrigin!=origin,gateFeedback);
        }
        weather.Update(Distance,chase,dt,false,time);
    }

    void OnGateContact(bool hit)
    {
        if(hit){if(gateContact.HitShaft)Stumble("IMPACT  /  RECOVER");else if(!fallen)Say("FLAG BRUSH");return;}
        if(fallen)return;
        gates++;sound.Gate();
        Reward(100,gateContact.Centered?1:0,gateContact.Centered?"BULLSEYE":"GATE");
    }

    void Reward(int value,int charge,string label) {
        int points=value*aurora.Multiplier;
        score+=points;
        if(!practice && aurora.Earn(charge)) {
            encounters.OpenGap(12);
            sound.TrickLanding(trickSoundStyle);
            Say("AURORA  x2  /  7s");
        } else Say(label+"   +"+points);
    }

    float SurfaceRise(float x, float z, Vector2 forward)
    {
        float before=z-forward.y,after=z+forward.y;
        if(course.IsSheer(z) && (course.LipDistance(before)<0)!=(course.LipDistance(after)<0)){
            // Differentiate only the side of the cliff on which the skier is standing.
            float direction=(course.LipDistance(z)<0)==(course.LipDistance(after)<0)?1:-1;
            return (course.Ground(x+direction*forward.x,z+direction*forward.y)-course.Ground(x,z))*direction;
        }
        return (course.Ground(x+forward.x,after)-course.Ground(x-forward.x,before))*.5f;
    }

    void Simulate(float dt, float edge, bool brake, Vector2 trick, bool hold)
    {
        if (queuedJump > 0) Jump(queuedJump);
        queuedJump = 0;
        grace=Mathf.Max(0,grace-dt);
        recovery += dt;
        // Compression peaks just after first contact, with a longer release.
        dip = impactCompression * Mathf.SmoothStep(0, 1, recovery / .065f)
            * (1f - Mathf.SmoothStep(0, 1, (recovery - .065f) / .30f));
        feedbackTime-=dt;time+=dt;aurora.Tick(dt);
        var feel=CurrentHandling;
        float turnScale=100f/turnRadii[(int)encounters.Companion];
        float turnStep=dt*turnScale;
        steer = Mathf.MoveTowards(steer, fallen?0:edge, turnStep * (feel==SkiPhysics.Handling.QuickClassic?10.5f:5.8f));
        if(airborne || fallen || encounters.Companion!=MountainEncounters.Ride.None)poleStrength=0;
        if(fallen && !airborne){
            velocity=Vector2.MoveTowards(velocity,Vector2.zero,6f*dt);
            rideBoost=0;
        }else if (!airborne)
        {
            bool yeti=encounters.Has(MountainEncounters.Ride.Yeti);
            float courseHeading = Mathf.Atan2(course.Center(z + 2f) - course.Center(z - 2f), 4f) * Mathf.Rad2Deg;
            heading = SkiPhysics.BoardHeading(feel,heading,courseHeading,steer,speed,turnStep,yeti);
            float grade = -SurfaceRise(x, z, velocity.normalized);
            // A tucked skier trades steering grip for lower aerodynamic drag.
            // Restore the current mount contribution only after integrating that base.
            Vector2 baseVelocity=velocity.normalized*Mathf.Max(5,velocity.magnitude-rideBoost);
            velocity=SkiPhysics.Slide(baseVelocity,heading,steer,grade,brake,onIce,dt,weather.Whiteout,feel,yeti,turnScale,
                encounters.Companion==MountainEncounters.Ride.None?streamline:0);
            if(encounters.Companion==MountainEncounters.Ride.None)PushPoles(dt,grade,brake);
            float bonus=brake?0:encounters.SpeedBonus;
            rideBoost=Mathf.MoveTowards(rideBoost,bonus,(bonus>rideBoost?15:11)*dt);
            velocity+=velocity.normalized*rideBoost;
        }
        float oldZ=z,oldX=x,oldGround=course.Ground(x,z),oldH=h;
        z += velocity.y * dt;
        float nextX = x + velocity.x * dt;
        x = Mathf.Clamp(nextX, course.Center(z) - 12.2f, course.Center(z) + 12.2f);
        if (!airborne && x != nextX) velocity.x = (x - oldX) / dt;
        speed = velocity.magnitude;
        if(!fallen && !airborne && (course.IsSheer(z) || velocity.y>12) && course.LipDistance(oldZ)<0 && course.LipDistance(z)>=0){
            // Leave the convex lip carrying the velocity tangent to the approach.
            float slope=SurfaceRise(oldX,oldZ-1,velocity.normalized);
            ClearTrick();airborne=true;h=.035f;vy=slope*speed;
            takeoffPitch=-Mathf.Atan(slope)*Mathf.Rad2Deg;
            wake.BreakTrack();
        }
        landingPoseTime=Mathf.Max(0,landingPoseTime-dt);
        if(airborne){
            airTime+=dt;
            if(!fallen)AnimateTrick(dt,trick,hold);
            float groundRise = course.Ground(x, z) - oldGround;
            h += (vy - .5f * SkiPhysics.Gravity * dt) * dt - groundRise;
            vy -= SkiPhysics.Gravity * dt;
            if (h <= 0) Land(SkiPhysics.LandingSpeed(vy, groundRise, dt));
        }
        bool touchingIce = !airborne && course.IsOnIce(x, z);
        if (touchingIce && !onIce) Say("ICE  /  WIDE TURNS");
        onIce = touchingIce;
        float bodyRadius=encounters.Companion==MountainEncounters.Ride.None?.38f:.85f;
        bool solid=course.HitSolid(new Vector3(oldX,oldGround+oldH,oldZ),course.At(x,z)+Vector3.up*h,bodyRadius);
        if(solid && !insideSolid)Stumble("IMPACT  /  RECOVER");
        if(solid && !airborne)course.ClearSolid(ref x,ref z,bodyRadius);
        insideSolid=solid;
        for(int i=0;i<course.markers.Count && stage==Stage.Skiing && !fallen;i++)
        {
            var ob=course.markers[i];
            if(ob.kind==Feature.Gate || ob.used || z<ob.z-ob.depth || oldZ>ob.z+ob.depth)continue;
            float t=Mathf.Clamp01((ob.z-oldZ)/Mathf.Max(.001f,z-oldZ));
            if(Mathf.Abs(Mathf.Lerp(oldX,x,t)-ob.x)>ob.width)continue;
            switch(ob.kind){
                case Feature.Kicker:
                    if(oldZ>=ob.z || z<ob.z)continue;
                    Jump(Mathf.Max(SkiPhysics.KickerSpeed, charging ? SkiPhysics.JumpSpeed(jumpStroke) : 0f));break;
                case Feature.Ice: continue;
                default: if(Mathf.Lerp(oldH,h,t)>ob.height)continue;Stumble("IMPACT  /  RECOVER");break;
            }
            ob.used=true;
        }
        if(stage!=Stage.Skiing)return;
        if(!practice) {
            int energy=aurora.Cross(origin,new Vector3(oldX,oldH,oldZ),new Vector3(x,h,z),!fallen);
            if(energy>0) {
                sound.Gate();
                Reward(energy*75,energy,energy==1?"CRYSTAL":"SKY CRYSTAL");
            }
        }
        if(encounters.Advance(dt,velocity.y,Distance,practice) && !practice){Rescue("Caught by avalanche");return;}
        if(Distance>=checkpoint+400){
            checkpoint+=400;checkpointGates=gates;checkpointScore=score;RecordDistance();
            if(!fallen)Say("CHECKPOINT");
        }
        if(course.ResortActive && z>=ChairliftMountain.RunLength){
            Vector3 shift=-ChairliftMountain.SectionStep;
            origin+=ChairliftMountain.RunLength;z+=shift.z;x+=shift.x;
            wake.Shift(shift);
        }else if(!course.ResortActive && z>=Cycle){
            z-=Cycle;origin+=Cycle;
            wake.Shift(new Vector3(0,MeanGrade*Cycle,-Cycle));
        }
        course.Stream(origin,z);
    }
    // A short flick can cross the threshold only in the touch-up event, even
    // on a display frame that has no fixed step. Consume that impulse exactly once.
    void EndFlick(Vector2 stroke,bool completed) {
        pendingFlick=completed && airborne && !charging && !committed && !stunt &&
            stroke.magnitude>.52f?stroke:Vector2.zero;
    }
    void AnimateTrick(float dt,Vector2 stick,bool hold)
    {
        if(pendingFlick!=Vector2.zero){
            if(stick.magnitude<.30f)stick=pendingFlick;
            pendingFlick=Vector2.zero;
        }
        if(stick.magnitude<.30f)committed=false;
        if(!stunt && !committed && stick.magnitude>.52f){
            var direction=stick.normalized;
            if(Mathf.Min(Mathf.Abs(direction.x),Mathf.Abs(direction.y))>.38f){
                bool cork=stick.y>0;
                turnAxis=cork?new Vector3(.60f,Mathf.Sign(stick.x),.42f*Mathf.Sign(stick.x)).normalized:Vector3.forward*Mathf.Sign(stick.x);
                activeTrick=cork?"CORK 360":"BARREL ROLL";
            }else if(Mathf.Abs(stick.y)>Mathf.Abs(stick.x)){
                turnAxis=Vector3.right*Mathf.Sign(stick.y);activeTrick="FLIP";
            }else{turnAxis=Vector3.up*Mathf.Sign(stick.x);activeTrick="SPIN 360";}
            sound.Trick(trickSoundStyle);
            turnTime=0;stunt=committed=true;
        }
        if(stunt){
            // Landing reads this reference rotation independently of the selected visual phrasing.
            turnTime+=dt;trickRotation=Quaternion.AngleAxis(360*Mathf.SmoothStep(0,1,turnTime/TurnDuration),turnAxis);
            if(turnTime>=TurnDuration){
                trickRotation=Quaternion.identity;stunt=false;finishedTurns++;lastTrick=activeTrick;
                trickPoints+=activeTrick=="CORK 360"?480:activeTrick=="BARREL ROLL"?400:300;
            }
        }
        grab=hold&&!stunt&&h>.45f;
        if(grab)didGrab=true;
    }
    void PushPoles(float dt,float grade,bool brake){
        float effort=(1-streamline)*(1-Mathf.InverseLerp(15,23,speed))*(1-Mathf.InverseLerp(.24f,.49f,grade));
        poleStrength=Mathf.MoveTowards(poleStrength,brake || charging?0:effort,dt*5);
        float previous=polePhase;
        polePhase=Mathf.Repeat(polePhase+dt*Mathf.Lerp(.80f,1.02f,poleStrength),1);
        if(poleStrength<.02f)return;
        if(previous<.22f && polePhase>=.22f)sound.PolePlant();
        float push=Mathf.InverseLerp(.22f,.60f,polePhase);
        float impulse=polePhase>.22f && polePhase<.60f?6.3f*Mathf.Sin(push*Mathf.PI):-.95f;
        velocity=velocity.normalized*Mathf.Clamp(velocity.magnitude+impulse*poleStrength*dt,5,27);
    }
    void RecoverFromImpact(float compression)
    {
        impactCompression = compression;
        recovery = 0;
    }

    void Land(float impact)
    {
        h = 0;
        airborne = false;
        RecoverFromImpact(SkiPhysics.LandingCompression(impact));
        sound.TouchDown(impact,encounters.Companion);
        wake.Spray(course.At(x,z), Mathf.RoundToInt(Mathf.Lerp(6f, 28f, Mathf.InverseLerp(4f, 13f, impact))), steer);
        float error=Quaternion.Angle(Quaternion.identity,trickRotation);
        if(error>52)Stumble("UNEVEN LANDING");
        else if(finishedTurns>0||didGrab){
            sound.TrickLanding(trickSoundStyle);
            combo=Mathf.Min(5,combo+1);int points=(trickPoints+(didGrab?80:0))*combo;
            Reward(points,finishedTurns>0?1:0,finishedTurns>0?lastTrick:"TUCK GRAB");
        }
        ClearTrick();
        landingPoseTime=.24f;
    }
    void Pose(float dt,bool snap)
    {
        var p = course.At(x, z);
        Vector3 snow=new Vector3(x,course.SnowHeight(x,z),z);
        var surface=SnowSupport.Orientation(course,snow,heading);


        float carve = airborne ? 0f : steer * (onIce ? 9f : 21f);
        float crouch = dip + Mathf.Abs(carve) * .0045f + (grab ? .18f : 0f);
        float hipHeight = .87f * (1f - crouch);
        var ride=encounters.Companion;
        bool mounted=ride!=MountainEncounters.Ride.None;
        Quaternion baseRotation=airborne?Quaternion.Euler(takeoffPitch,heading,0):surface;
        if(!airborne)p=snow+Vector3.up*SnowSupport.Lift(course,snow,surface,ride);
        float jumpFrame=-1;
        if(airborne){
            float ascent=vy-SurfaceRise(x,z,velocity.normalized)*speed;
            float untilLanding=(ascent+Mathf.Sqrt(ascent*ascent+2*SkiPhysics.Gravity*Mathf.Max(0,h)))/SkiPhysics.Gravity;
            jumpFrame=airTime<.20f?Mathf.Lerp(7,15,airTime/.20f):Mathf.Lerp(18,26,1-Mathf.Clamp01(untilLanding/.35f));
        }else if(landingPoseTime>0)jumpFrame=Mathf.Lerp(27,36,1-landingPoseTime/.24f);
        else if(charging)jumpFrame=6*jumpStroke;
        TrickBodyPose(out float tuck,out float twist,out float reach);
        encounters.SampleMounted(airborne,steer,jumpFrame,tuck,twist,fallStyle);
        Vector3 seat=encounters.Seat;
        float supportToPivot=mounted?0:hipHeight;
        bool solo=ride==MountainEncounters.Ride.Penguin || ride==MountainEncounters.Ride.Yeti;
        // Fur and flipper tips extend up to 3.5 cm below the simplified animated contact surface.
        float contactMargin=solo?.039f:.012f;
        if(solo && !airborne)contactMargin+=encounters.AnimatedSoleLift(course,p,surface);
        pivot.position = p + Vector3.up*(h+contactMargin) + baseRotation*(seat+Vector3.up*supportToPivot);
        pivot.rotation = baseRotation * DisplayedTrickRotation * Quaternion.Euler(0,0,grab?24:0);
        // The pivot is at the animated contact patch. Place the seated pelvis one
        // thigh radius above it while the skier's soles stay on the ski bindings.
        rider.localPosition=mounted?new Vector3(0,(solo?.14f:.105f)-.84f,.09f):Vector3.down*hipHeight;
        athlete.Sample(ride,steer,Mathf.Clamp01(speed/35),time,poseLean,poseMobility,tuck,twist,reach,
            crouch,airborne,fallen,struggles,fallStyle,polePhase,poleStrength,dt,course,braking,Mathf.Max(charging?jumpStroke:0,mounted?0:streamline),grab);
        encounters.MountPose(pivot,supportToPivot,seat);
        orbit.Frame(chase,course,p+Vector3.up*h,ride,seat.y,speed,dt,snap);
    }
}

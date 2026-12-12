using UnityEngine;

public sealed class AlpineAudio
{
    readonly AudioSource[] decks;
    readonly AudioSource snow,wind,events,blade,rumble,preview,previewLanding;
    readonly AudioSource ui;
    readonly AudioClip uiPress,uiRelease,uiSnow;
    readonly AudioSource[] mountVoices;
    enum Cue { Penguin, Yeti, Sled, Rotate, Settle, PenguinExit, YetiExit, SledBreak, Pole }
    readonly AudioClip[,] palette;
    readonly AudioClip lodge,window,descent,forest,afterSnow,landing,impact,gate,paw;
    readonly AudioClip ensemble,palm,push,takeoff,heavyLanding;
    bool heavyStep;
    public bool OriginalOnly{get;private set;}=PlayerPrefs.GetInt("scoreOriginal",0)!=0;
    float musicLevel=Mathf.Clamp01(PlayerPrefs.GetFloat("musicVolume",.52f));
    float effectsLevel=Mathf.Clamp01(PlayerPrefs.GetFloat("effectsVolume",.82f));
    float angle,master;
    int target,programme=-1;
    bool transportPaused,dark;
    public float MusicLevel=>musicLevel;
    public float EffectsLevel=>effectsLevel;

    public AlpineAudio(GameObject root)
    {
        AudioSource Source(bool loop){
            var s=root.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=loop;s.spatialBlend=0;s.volume=0;return s;
        }
        ui=Source(false);ui.volume=effectsLevel;
        uiPress=Load("UiPress");uiRelease=Load("UiRelease");uiSnow=Load("UiSnow");
        decks=new[]{Source(true),Source(true)};
        snow=Source(true);wind=Source(true);blade=Source(true);rumble=Source(true);events=Source(false);
        preview=Source(false);previewLanding=Source(false);
        mountVoices=new[]{Source(false),Source(false),Source(false)};
        string[] styles={"Natural","Arcade","Cartoon"};
        var cues=(Cue[])System.Enum.GetValues(typeof(Cue));
        palette=new AudioClip[styles.Length,cues.Length];
        for(int i=0;i<styles.Length;i++)
            foreach(var cue in cues)palette[i,(int)cue]=Load(styles[i]+cue);
        lodge=Load("Lodge");descent=Load("Descent");window=Load("Window");forest=Load("Forest");afterSnow=Load("AfterSnow");
        landing=Load("Landing");impact=Load("Impact");gate=Load("Gate");paw=Load("Paw");
        ensemble=Load("HighPass");palm=Load("Palm");push=Load("Push");takeoff=Load("Lift");heavyLanding=Load("HeavyLanding");
        snow.clip=Load("Carve");wind.clip=Load("Wind");blade.clip=Load("Edge");rumble.clip=Load("Avalanche");
        snow.Play();wind.Play();blade.Play();rumble.Play();events.volume=effectsLevel;
    }
    readonly System.Collections.Generic.List<AudioClip> generated=new System.Collections.Generic.List<AudioClip>();
    AudioClip Load(string name){
        var clip=Resources.Load<AudioClip>("Audio/"+name);
        if(clip)return clip;
        clip=TrailSound.Create(name);
        generated.Add(clip);
        return clip;
    }
    public void Dispose(){
        foreach(var clip in generated)Object.Destroy(clip);
        generated.Clear();
    }

    void CrossTo(AudioClip clip){
        for(int i=0;i<2;i++)if(decks[i].isPlaying && decks[i].clip==clip){target=i;return;}
        target=angle>Mathf.PI/4?0:1;
        var deck=decks[target];deck.Stop();deck.clip=clip;deck.volume=0;deck.Play();
    }
    void Score(bool racing,float daylight,float dt){
        if(daylight<.22f)dark=true;
        if(daylight>.6f)dark=false;
        int wanted=!racing?0:dark?2:1;
        AudioClip lead=wanted==0?lodge:wanted==1?ensemble:afterSnow;
        if(OriginalOnly)lead=racing?descent:lodge;
        if(wanted!=programme){programme=wanted;CrossTo(lead);}
        else{
            var current=decks[target];
            if(!OriginalOnly && current.clip && current.isPlaying && current.clip.length-current.time<3f){
                var next=wanted==0?(current.clip==lodge?window:lodge):wanted==2?(current.clip==afterSnow?forest:afterSnow):
                         current.clip==ensemble?descent:current.clip==descent?forest:ensemble;
                CrossTo(next);
            }
        }
        angle=Mathf.MoveTowards(angle,target*Mathf.PI*.5f,dt*Mathf.PI/6);
        float volume=musicLevel*.57f*master;
        decks[0].volume=volume*Mathf.Cos(angle);decks[1].volume=volume*Mathf.Sin(angle);
        int idle=1-target;
        if(decks[idle].volume<.0001f && Mathf.Abs(angle-target*Mathf.PI*.5f)<.001f && decks[idle].isPlaying)
            decks[idle].Stop();
    }
    void Transport(bool pause){
        void Set(AudioSource src){if(pause)src.Pause();else src.UnPause();}
        foreach(var deck in decks)Set(deck);
        foreach(var voice in mountVoices)Set(voice);
        Set(snow);Set(wind);Set(blade);Set(rumble);Set(events);transportPaused=pause;
    }
    public void Mix(bool racing,bool pause,bool air,bool ice,float speed,float edge,bool brake,
                    float gap,float storm,float daylight,MountainEncounters.Ride ride)
    {
        float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
        master=Mathf.MoveTowards(master,pause?0:1,dt*(pause?4:2));
        if(transportPaused){if(pause)return;Transport(false);}
        if(!pause)Score(racing,daylight,dt);
        else{
            decks[0].volume=musicLevel*.57f*master*Mathf.Cos(angle);
            decks[1].volume=musicLevel*.57f*master*Mathf.Sin(angle);
        }
        float pace=Mathf.Clamp01(speed/28),gain=effectsLevel*master;
        float ground=racing && !air?pace:0;
        bool belly=(ride&MountainEncounters.Ride.Penguin)!=0;
        float pressure=Mathf.Clamp01(Mathf.Abs(edge)*.75f+(brake?.8f:0)+(ice?.55f:0));
        float blend=1-Mathf.Exp(-dt*5);
        void Layer(AudioSource src,float volume,float pitch){
            src.volume=Mathf.Lerp(src.volume,gain*volume,blend);src.pitch=Mathf.Lerp(src.pitch,pitch,blend);
        }
        Layer(snow,ride==MountainEncounters.Ride.Yeti?0:ground*(belly?.50f:.22f+.25f*Mathf.Abs(edge)),(belly?.60f:.8f)+pace*.32f);
        if(ride==MountainEncounters.Ride.Yeti){snow.volume=0;blade.volume=0;}
        Layer(blade,ride==MountainEncounters.Ride.None?ground*pressure*.57f:0,(ice?1.25f:.79f)+pace*.23f);
        float proximity=1-Mathf.InverseLerp(0,100,gap);
        Layer(rumble,racing?.025f+.77f*proximity*proximity:0,.85f+.2f*proximity);
        Layer(wind,(racing?pace*(air?.42f:.16f):.033f)+storm*.27f,.80f+pace*.2f+storm*.13f);
        events.volume=gain;
        foreach(var voice in mountVoices)voice.volume=gain;
        if(pause && master<=0)Transport(true);
    }
    public void Paw(float speed){
        heavyStep=!heavyStep;
        events.PlayOneShot(speed<12?paw:heavyStep?palm:push,.085f+.045f*Mathf.Clamp01(speed/45));
    }
    public void LiftOff()=>events.PlayOneShot(takeoff,.18f);
    AudioClip Clip(int style,Cue cue)=>palette[Mathf.Clamp(style,0,palette.GetLength(0)-1),(int)cue];
    int MountStyle=>PlayerPrefs.GetInt("mountSoundStyle",0);
    AudioSource Preview(){
        previewLanding.Stop();
        preview.Stop();preview.volume=effectsLevel;preview.pitch=1;
        return preview;
    }
    public void Trick(int style,bool audition=false){
        var source=audition?Preview():events;
        var rotate=Clip(style,Cue.Rotate);
        source.PlayOneShot(rotate,.45f);
        if(audition){
            previewLanding.clip=Clip(style,Cue.Settle);
            previewLanding.volume=effectsLevel*.40f;
            previewLanding.PlayDelayed(rotate.length+.06f);
        }
    }
    public void TrickLanding(int style)=>events.PlayOneShot(Clip(style,Cue.Settle),.40f);
    public void Mount(int style,MountainEncounters.Ride ride,bool audition=false){
        if(ride==MountainEncounters.Ride.None)return;
        Cue cue=ride==MountainEncounters.Ride.Penguin?Cue.Penguin:ride==MountainEncounters.Ride.Yeti?Cue.Yeti:Cue.Sled;
        var source=audition?Preview():mountVoices[(int)cue];
        source.volume=audition?effectsLevel:effectsLevel*master;
        source.PlayOneShot(Clip(style,cue),cue==Cue.Penguin?.50f:cue==Cue.Yeti?.58f:.61f);
    }
    public void AnimalExit(bool yeti)=>events.PlayOneShot(Clip(MountStyle,yeti?Cue.YetiExit:Cue.PenguinExit),.43f);
    public void SledBreak()=>events.PlayOneShot(Clip(MountStyle,Cue.SledBreak),.63f);
    public void PolePlant()=>events.PlayOneShot(Clip(MountStyle,Cue.Pole),.18f);
    public void TouchDown(float speed,MountainEncounters.Ride ride)=>events.PlayOneShot((ride&MountainEncounters.Ride.Yeti)!=0?heavyLanding:landing,Mathf.Lerp(.23f,.90f,Mathf.InverseLerp(4,17,speed)));
    public void Collision()=>events.PlayOneShot(impact,.77f);
    public void PressButton()=>ui.PlayOneShot(uiPress,.36f);
    public void ReleaseButton()=>ui.PlayOneShot(uiRelease,.31f);
    public void OpenPanel()=>ui.PlayOneShot(uiSnow,.42f);
    public void Gate()=>events.PlayOneShot(gate,.38f);
    public void ToggleScore(){OriginalOnly=!OriginalOnly;programme=-1;PlayerPrefs.SetInt("scoreOriginal",OriginalOnly?1:0);PlayerPrefs.Save();}
    public void SetVolumes(float melody,float effects){
        if(Mathf.Approximately(musicLevel,melody) && Mathf.Approximately(effectsLevel,effects))return;
        musicLevel=melody;effectsLevel=effects;ui.volume=effects;
        preview.volume=effects;previewLanding.volume=effects*.40f;
        PlayerPrefs.SetFloat("musicVolume",melody);PlayerPrefs.SetFloat("effectsVolume",effects);
    }
}

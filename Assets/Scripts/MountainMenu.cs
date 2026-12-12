using UnityEngine;

public sealed partial class DownhillRun
{
    static readonly Color Frost=new Color(.94f,.98f,.99f,.95f);
    static readonly Color Pine=new Color(.04f,.26f,.29f);
    static readonly Color Slate=new Color(.16f,.28f,.32f);
    const string TurnRadiiKey="trialTurnRadii";
    const string RadiusVersionKey="ridingRadiusVersion";
    readonly int[] turnRadii={112,100,100,100};
    bool radiusPanel,stylePanel,lodgeResort;
    float poseLean=10f,poseMobility=.6f;
    int mountVfxStyle,mountSoundStyle,trickStyle,trickSoundStyle;

    static int DefaultRadius(int ride)=>ride==0?112:100;
    static int MinRadius(int ride)=>ride==0?100:50;
    static int MaxRadius(int ride)=>ride==0?120:150;

    void LoadRideSettings(){
        poseLean=Mathf.Clamp(PlayerPrefs.GetInt("riderLeanDegrees",10),0,20);
        poseMobility=Mathf.Clamp(PlayerPrefs.GetInt("riderMobilityPercent",60),0,100)/100f;
        mountVfxStyle=ReadStyle("mountVfxStyle");
        mountSoundStyle=ReadStyle("mountSoundStyle");
        trickStyle=ReadStyle("trickStyle");
        trickSoundStyle=ReadStyle("trickSoundStyle");
        fallStyle=ReadStyle("fallStyle");
        lodgeResort=PlayerPrefs.GetInt("lodgeResort",0)!=0;
    }
    static int ReadStyle(string key)=>Mathf.Clamp(PlayerPrefs.GetInt(key,0),0,2);
    static long GetMapRecord(bool resort){
        long.TryParse(PlayerPrefs.GetString(resort?"bestResortDistance":"bestDistance","0"),out long record);
        return System.Math.Max(0,record);
    }

    void LoadTurnRadii(){
        if(PlayerPrefs.GetInt(RadiusVersionKey,0)<2){ResetTurnRadii();return;}
        var saved=PlayerPrefs.GetString(TurnRadiiKey,"").Split(',');
        for(int i=0;i<turnRadii.Length;i++)
            turnRadii[i]=i<saved.Length && int.TryParse(saved[i],out int radius)?Mathf.Clamp(radius,MinRadius(i),MaxRadius(i)):DefaultRadius(i);
    }
    void SaveTurnRadii(){PlayerPrefs.SetString(TurnRadiiKey,string.Join(",",turnRadii));PlayerPrefs.Save();}
    void SetTurnRadius(int ride,int radius){
        radius=Mathf.Clamp(radius,MinRadius(ride),MaxRadius(ride));
        if(turnRadii[ride]==radius)return;
        turnRadii[ride]=radius;
        SaveTurnRadii();
    }
    void ResetTurnRadii(){
        PlayerPrefs.DeleteKey(TurnRadiiKey);
        PlayerPrefs.SetInt(RadiusVersionKey,2);
        for(int i=0;i<turnRadii.Length;i++)turnRadii[i]=DefaultRadius(i);
        PlayerPrefs.Save();
    }

    string WeatherLabel(string id){
        switch(id){
            case "Auto": return L("Auto","自动");
            case "CLEAR": case "Clear": return L("Clear","晴朗");
            case "SNOW": case "Snow": return L("Snow","降雪");
            case "Heavy snow": case "HEAVY SNOW": return L("Heavy snow","大雪");
            default: return L("Blizzard","暴风雪");
        }
    }
    string RideName(){
        switch(encounters.Companion){
            case MountainEncounters.Ride.Both: return L("DUO","双骑");
            case MountainEncounters.Ride.Yeti: return L("YETI","雪怪");
            default: return L("PENGUIN","企鹅");
        }
    }
    string FeedbackText(string id){
        if(!chinese)return id;
        switch(id){
            case "SLED BREAK / PENGUIN AWAY": return "雪橇散架 · 企鹅逃走了";
            case "PENGUIN AWAY": return "企鹅逃走了";
            case "YETI / BELLY SLIDE": return "雪怪扑倒 · 开始腹滑";
            case "YETI AWAY": return "雪怪逃走了";
            case "FALL / TAP TO RISE": return "摔倒了 · 连点挣扎起身";
            case "BACK ON SKIS": return "已重新站稳";
            case "CHECKPOINT": return "通过检查点";
            case "DUO  /  BOOST + SHIELD": return "双骑加速 · 护盾就绪";
            case "PENGUIN  /  SPEED BOOST": return "骑上企鹅 · 加速";
            case "YETI  /  BOOST + SHIELD": return "骑上雪怪 · 加速与护盾";
            case "FLAG BRUSH": return "擦过旗杆";
            case "AURORA  x2  /  7s": return "极光时刻 · 7 秒双倍得分";
            case "ICE  /  WIDE TURNS": return "冰面 · 转弯半径增大";
            case "UNEVEN LANDING": return "落地不稳";
            case "Caught by avalanche": return "被雪崩追上";
        }
        int split=id.IndexOf("   +",System.StringComparison.Ordinal);
        if(split<0)return id;
        string trick=id.Substring(0,split);
        string label=trick switch {
            "CORK 360"=>"斜轴转体", "BARREL ROLL"=>"侧滚翻", "FLIP"=>"空翻",
            "SPIN 360"=>"转体 360", "TUCK GRAB"=>"收身抓板", "GATE"=>"穿过旗门",
            "BULLSEYE"=>"正中穿旗", "CRYSTAL"=>"极光水晶", "SKY CRYSTAL"=>"高空水晶",
            _=>trick
        };
        return label+id.Substring(split);
    }

    string GripName()=>handling==SkiPhysics.Handling.QuickClassic?L("D  Quick original","D  原版快转"):handling==SkiPhysics.Handling.Classic?L("A  Original","A  原版"):handling==SkiPhysics.Handling.Carve?L("B  Carve","B  刻滑"):L("C  Drift","C  侧滑");
    string PaceName()=>testPace==0?L("Slow","慢速"):testPace==1?L("Normal","标准"):testPace==2?L("Fast","快速"):L("Sprint","冲刺");
    string TestRideName()=>testRide==MountainEncounters.Ride.None?L("Skis / free animals","雪板 · 自主动物"):
        testRide==MountainEncounters.Ride.Yeti?L("Yeti","雪怪"):testRide==MountainEncounters.Ride.Both?L("Duo","双骑"):L("Penguin","企鹅");

    void ApplyTrial(bool restart){
        var previousRide=encounters.Companion;
        practice=true;
        ActiveHandling=handling;
        restart |= course.SetResort(testResort);
        if(restart)Restart();
        else encounters.PinTrialGap();
        encounters.SetPace(testPace==0?.65f:testPace==1?1:testPace==2?1.55f:4.5f);
        encounters.SetTestRide(testRide,Distance,restart || encounters.Companion!=testRide);
        encounters.Present(origin,z,x,h,heading,false);
        gateContact.Reset();wake.BreakTrack();Pose(0,restart);
        ReleaseSticks();stage=Stage.Skiing;tuningPanel=false;
        EmitMountChange(previousRide,encounters.Companion);
    }
    void Tuning(float w,float h){
        if(radiusPanel){if(stylePanel)StyleMenu(w,h);else TurnRadiusMenu(w,h);return;}
        float x=(w-600)*.5f,y=(h-374)*.5f;
        Round(new Rect(x,y,600,374),Frost,20);
        Text(new Rect(x+22,y+8,420,42),L("On-snow trials","雪道调试"),28,Pine,true);
        bool Choice(int row,string label,string value){
            float top=y+86+row*42;
            Text(new Rect(x+24,top,160,36),label,17,Slate);
            return Button(new Rect(x+186,top,360,37),value+"   ›");
        }
        var oldRide=testRide;var oldGrip=handling;int oldPace=testPace;
        bool oldResort=testResort;
        bool preset=false;
        bool presetSettings=testPace==2 && handling==SkiPhysics.Handling.QuickClassic;
        if(Button(new Rect(x+22,y+46,174,35),L("Penguin turns","企鹅快转"),selected:presetSettings && testRide==MountainEncounters.Ride.Penguin)){testRide=MountainEncounters.Ride.Penguin;preset=true;}
        if(Button(new Rect(x+208,y+46,174,35),L("Yeti sprint","雪怪冲刺"),selected:presetSettings && testRide==MountainEncounters.Ride.Yeti)){testRide=MountainEncounters.Ride.Yeti;preset=true;}
        if(Button(new Rect(x+394,y+46,174,35),L("Duo airtime","双骑特技"),selected:presetSettings && testRide==MountainEncounters.Ride.Both)){testRide=MountainEncounters.Ride.Both;preset=true;}
        if(preset){testPace=2;handling=SkiPhysics.Handling.QuickClassic;}
        if(Choice(0,L("Ride","测试对象"),TestRideName()))testRide=(MountainEncounters.Ride)(((int)testRide+1)%4);
        if(Button(new Rect(x+24,y+128,244,37),L("Turn radius   ›","转弯半径   ›"))){stylePanel=false;radiusPanel=true;}
        if(Button(new Rect(x+281,y+128,265,37),L("Motion & effects   ›","动作与特效   ›"))){stylePanel=true;radiusPanel=true;}
        if(Choice(2,L("Yeti pace","雪怪速度"),PaceName()))testPace=(testPace+1)%4;
        if(Choice(3,L("Ski handling","滑行手感"),GripName()))handling=(SkiPhysics.Handling)(((int)handling+1)%4);
        if(Choice(4,L("Mountain","场景"),testResort?L("Chairlift resort","索道雪山"):L("Original course","原版雪道")))testResort=!testResort;
        if(oldRide!=testRide || oldGrip!=handling || oldPace!=testPace || oldResort!=testResort){
            PlayerPrefs.SetInt("trialResort",testResort?1:0);
            PlayerPrefs.SetInt("testRide",(int)testRide);
            PlayerPrefs.SetInt("resortTrialPace",testPace);PlayerPrefs.SetInt("testHandling",(int)handling);PlayerPrefs.Save();
        }
        if(Button(new Rect(x+22,y+312,170,43),L("From start","从起点试滑"),true))ApplyTrial(true);
        if(practice && testResort==course.ResortActive && Button(new Rect(x+204,y+312,180,43),L("From here","原地切换并继续")))ApplyTrial(false);
        if(Button(new Rect(x+402,y+312,160,43),L("Back","返回")))tuningPanel=false;
    }
    void TurnRadiusMenu(float w,float h){
        float x=(w-600)*.5f,y=(h-334)*.5f;
        Round(new Rect(x,y,600,334),Frost,20);
        Text(new Rect(x+22,y+8,430,42),L("Turn radius","转弯半径"),28,Pine,true);
        Text(new Rect(x+24,y+53,550,30),L("A larger radius gives a wider turn on both mountains.","半径越大，转弯越宽。设置在两张地图上都生效。"),16,Slate);
        for(int i=0;i<turnRadii.Length;i++){
            float top=y+92+i*43;
            string ride=i==0?L("Skis","雪板"):i==1?L("Penguin","企鹅"):i==2?L("Yeti","雪怪"):L("Duo","双骑");
            Text(new Rect(x+24,top,142,35),ride,18,Slate,true);
            float value=GUI.HorizontalSlider(new Rect(x+176,top+13,310,22),turnRadii[i],MinRadius(i),MaxRadius(i));
            int step=i==0?1:5;
            if(value!=turnRadii[i])SetTurnRadius(i,Mathf.RoundToInt(value/step)*step);
            Text(new Rect(x+493,top,64,35),turnRadii[i]+"%",18,Pine,true,TextAnchor.MiddleRight);
        }
        if(Button(new Rect(x+24,y+278,199,38),L("Restore defaults","恢复默认")))ResetTurnRadii();
        if(Button(new Rect(x+401,y+278,160,38),L("Back","返回"),true))radiusPanel=false;
    }
    static readonly string[] StyleNames={
        "Powder burst","Ice ring","Twin snow fans","Natural foley","Light arcade","Playful cartoon",
        "Quick tuck","Shoulder twist","Open & settle","Natural foley","Light arcade","Playful cartoon"
    };
    static readonly string[] StyleNamesZh={
        "雪粉扩散","冰晶环","双扇雪幕","自然拟音","轻快街机","俏皮卡通",
        "收身快转","肩髋扭转","展开收稳","自然拟音","轻快街机","俏皮卡通"
    };
    string FallStyleName()=>fallStyle==0?L("Outstretched","向前伸展"):fallStyle==1?L("Elbow brace","屈肘撑地"):L("One-knee tuck","单膝收拢");
    void NextFallStyle(){
        fallStyle=(fallStyle+1)%3;
        PlayerPrefs.SetInt("fallStyle",fallStyle);PlayerPrefs.Save();
    }
    void StyleMenu(float w,float h){
        float x=(w-754)*.5f,y=(h-414)*.5f;
        Round(new Rect(x,y,754,414),Frost,20);
        Text(new Rect(x+24,y+9,530,40),L("Motion & effects","动作与特效"),28,Pine,true);
        float PoseSlider(float top,string label,int value,int max,string unit,string key){
            Text(new Rect(x+24,top,150,32),label,17,Slate);
            int setting=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x+176,top+11,270,22),value,0,max));
            Text(new Rect(x+449,top,66,32),setting+unit,17,Pine,true,TextAnchor.MiddleRight);
            if(setting!=value){PlayerPrefs.SetInt(key,setting);PlayerPrefs.Save();}
            return setting;
        }
        poseLean=PoseSlider(y+56,L("Forward lean","前倾角度"),Mathf.RoundToInt(poseLean),20,"°","riderLeanDegrees");
        poseMobility=PoseSlider(y+95,L("Mobility","灵活度"),Mathf.RoundToInt(poseMobility*100),100,"%","riderMobilityPercent")/100f;
        int Choice(int index,string label,string key,int value){
            float top=y+147+index*43;
            Text(new Rect(x+24,top,148,35),label,17,Slate);
            string caption=(chinese?StyleNamesZh:StyleNames)[index*3+value]+"   ›";
            if(Button(new Rect(x+173,top,191,35),caption)){
                value=(value+1)%3;
                PlayerPrefs.SetInt(key,value);PlayerPrefs.Save();
            }
            return value;
        }
        mountVfxStyle=Choice(0,L("Mount effect","上车特效"),"mountVfxStyle",mountVfxStyle);
        mountSoundStyle=Choice(1,L("Mount sound","上车音效"),"mountSoundStyle",mountSoundStyle);
        trickStyle=Choice(2,L("Trick motion","特技动作"),"trickStyle",trickStyle);
        trickSoundStyle=Choice(3,L("Trick sound","特技音效"),"trickSoundStyle",trickSoundStyle);
        Text(new Rect(x+24,y+319,148,35),L("Fall pose","倒地姿态"),17,Slate);
        if(Button(new Rect(x+173,y+319,191,35),FallStyleName()+"   ›"))NextFallStyle();
        if(Button(new Rect(x+377,y+147,124,35),L("Preview","试看")))PreviewMountEffect();
        if(Button(new Rect(x+377,y+190,124,35),L("Listen","试听")))PreviewMountSound();
        if(Button(new Rect(x+377,y+276,124,35),L("Listen","试听")))PreviewTrickSound();
        var preview=new Rect(x+535,y+91,192,166);
        Round(preview,Navy,12);
        DrawMountPreview(preview);
        Text(new Rect(preview.x,y+263,preview.width,32),L("Mount preview","上车特效预览"),15,Slate,false,TextAnchor.MiddleCenter);
        if(Button(new Rect(x+557,y+355,170,39),L("Back","返回"),true))radiusPanel=false;
    }
    void ReturnToLodge(){
        practice=false;ActiveHandling=SkiPhysics.Handling.QuickClassic;
        course.SetResort(lodgeResort);encounters.SetPace(1.55f);
        bestDistance=GetMapRecord(lodgeResort);
        Restart();stage=Stage.Lodge;Panorama(0);
    }
    void SelectMountain(bool resort){
        if(lodgeResort==resort)return;
        lodgeResort=resort;
        PlayerPrefs.SetInt("lodgeResort",resort?1:0);PlayerPrefs.Save();
        ReturnToLodge();
    }
    void Menu(float w,float h){
        if(tuningPanel){Tuning(w,h);return;}
        float left=32, bottom=h-24;
        Round(new Rect(left,19,142,32),Pine,7);
        Text(new Rect(left,19,142,32),"F R O S T L I N E",14,White,true,TextAnchor.MiddleCenter);
        if(Button(new Rect(w-226,16,116,42),chinese?"English":"简体中文"))SwitchLanguage();
        if(Button(new Rect(w-100,16,76,42),L("Exit","退出")))Application.Quit();
        if(!help && !audioSettings && Button(new Rect(w-380,16,144,42),L("Debug trials","雪道调试")))tuningPanel=true;

        if(help || audioSettings){
            float sheetHeight=help?365:270;
            float top=(h-sheetHeight)*.5f;
            Round(new Rect(left,top,help?518:466,sheetHeight),Frost,22);
            float a=left+22;
            Text(new Rect(a,top+12,400,42),audioSettings?L("Sound","声音设置"):L("Controls","操作指南"),29,Pine,true);
            if(audioSettings){
                Text(new Rect(a,top+71,130,32),L("Music","音乐"),18,Slate);
                Text(new Rect(a,top+124,130,32),L("Effects","音效"),18,Slate);
                float music=GUI.HorizontalSlider(new Rect(a+122,top+84,254,24),sound.MusicLevel,0,1);
                float effects=GUI.HorizontalSlider(new Rect(a+122,top+137,254,24),sound.EffectsLevel,0,1);
                sound.SetVolumes(music,effects);
                if(Button(new Rect(a+176,top+182,220,42),sound.OriginalOnly?L("Score · Original","配乐 · 初代原曲"):L("Score · Ensemble","配乐 · 合奏曲单")))sound.ToggleScore();
            }else{
                Text(new Rect(a,top+60,408,27),L("Left stick · steer, up to tuck, down to brake","左摇杆左右转向，上推收身加速，下拉刹车"),17,Slate);
                Text(new Rect(a,top+91,408,27),L("Right stick: drag farther for a higher jump","右摇杆拖得越远，松手后跳得越高"),17,Slate);
                Text(new Rect(a,top+122,408,27),L("In the air: flick vertically to flip, sideways to spin","空中上下拨杆空翻，左右拨杆转体"),16,Slate);
                Text(new Rect(a,top+151,422,25),L("Diagonal up: cork / diagonal down: barrel roll","空中斜上拨：斜轴转体；斜下拨：侧滚翻"),16,Slate);
                Text(new Rect(a,top+180,422,25),L("After a fall: tap Struggle or press Space "+StrugglesToStand+" times","倒地后点按「挣扎」或空格 "+StrugglesToStand+" 次起身"),16,Slate);
                Text(new Rect(a,top+210,473,25),L("Drag outside the sticks to look. Release to keep the view.","在摇杆外滑动环视，松手保留当前视角。"),16,Slate);
                Text(new Rect(a,top+240,473,25),L("Gems, clean spins and centre passes charge your meter.","捡水晶、正中穿旗或完成翻转可充能，金色水晶算两格。"),15,Pine,true);
                Text(new Rect(a,top+267,473,25),L("Gold gives 2. Fill 3 for 7s at ×2 and 12 m of safety.","集满三格，得分翻倍 7 秒，雪崩后退 12 米。"),15,Pine,true);
            }
            if(Button(new Rect(a,top+sheetHeight-56,138,42),L("Back","返回"),true)){audioSettings=help=false;PlayerPrefs.Save();}
            return;
        }

        bool lodge=stage==Stage.Lodge, paused=stage==Stage.Paused;
        float y=bottom-230;
        if(lodge){
            if(Button(new Rect(left,y-51,168,40),L("Original course","原版雪道"),selected:!lodgeResort))SelectMountain(false);
            if(Button(new Rect(left+177,y-51,168,40),L("Chairlift resort","索道雪山"),selected:lodgeResort))SelectMountain(true);
        }
        string title=lodge?L("Downhill","雪线之下"):paused?L("Paused","已暂停"):L("Ski patrol","雪地救援");
        string detail=lodge?L("Outrun the avalanche","赶在雪崩之前"):paused?
            L($"{Distance} m  /  {score} pts",$"{Distance} 米  /  {score} 分"):
            FeedbackText(rescueCause)+"   /   "+Distance+" m";
        // A compact snow-coloured title plate keeps the mountain and skier in view.
        Round(new Rect(left,y,298,115),Frost,18);
        Text(new Rect(left+18,y+7,265,56),title,42,Pine,true);
        Text(new Rect(left+19,y+61,270,24),detail,17,Slate);
        Text(new Rect(left+19,y+85,270,22),practice?L("Debug trial","雪道调试中"):L($"Course record   {bestDistance} m",$"本图最远纪录   {bestDistance} 米"),14,Slate);
        string action=lodge?L("Start descent","开始滑行"):paused?L("Resume","继续滑行"):
            L($"Continue from {checkpoint} m",$"从 {checkpoint} 米继续");
        if(Button(new Rect(left,y+128,248,54),action,true,true)){
            if(lodge)Launch();
            else if(paused)ResumeRun();
            else Respawn();
        }
        if(Button(new Rect(left,bottom-38,105,38),L("Controls","操作")))help=true;
        if(Button(new Rect(left+113,bottom-38,82,38),L("Sound","声音")))audioSettings=true;
        if(Button(new Rect(left+203,bottom-38,154,38),L("Weather · ","天气 · ")+WeatherLabel(weather.Setting))){
            weather.Next();weather.Update(Distance,chase,0,true,time);
        }
        string skyMode=weather.TimeMode==0?L("Cycle","昼夜循环"):weather.TimeMode==1?L("Day","白天"):L("Night","夜晚");
        if(Button(new Rect(left+365,bottom-38,154,38),L("Sky  /  ","天色  /  ")+skyMode)){
            weather.NextTime();weather.Update(Distance,chase,0,true,time);
        }
        if(!lodge && Button(new Rect(w-156,bottom-42,132,42),L("Main menu","主菜单")))ReturnToLodge();
    }
}

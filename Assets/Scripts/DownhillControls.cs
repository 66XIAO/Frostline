using UnityEngine;

public sealed partial class DownhillRun
{
    const float Radius=57;
    Texture2D disc,trailSign;
    GUIStyle words;
    bool chinese;
    int releasedButton,lastMenu=-1;
    float buttonReleasedAt=-1,menuOpenedAt,struggleTapAt=-1;
    int keyHeldButton;
    string L(string en,string zh)=>chinese?zh:en;
    void SwitchLanguage(){
        chinese=!chinese;PlayerPrefs.SetInt("menuChinese",chinese?1:0);PlayerPrefs.Save();
    }
    static readonly Color Navy=new Color(.045f,.115f,.15f,.94f),Muted=new Color(.70f,.84f,.86f),
        Gold=new Color(1,.77f,.35f),White=Color.white;
    float UIScale=>Mathf.Max(.1f,Mathf.Min(Screen.safeArea.width/900,Screen.safeArea.height/450));
    float Width=>Screen.safeArea.width/UIScale;
    float Height=>Screen.safeArea.height/UIScale;
    Vector2 LeftPad=>new Vector2(85,Height-79);
    Vector2 RightPad=>new Vector2(Width-85,Height-79);
    const int MouseOrbit = -2;
    int orbitPointer = -1;
    Rect feedbackHitRect;
    bool OrbitArea(Vector2 p)
    {
        if (Vector2.Distance(p, LeftPad) < Radius * 1.42f || Vector2.Distance(p, RightPad) < Radius * 1.42f) return false;
        if (new Rect(18,14,282,76).Contains(p) || new Rect(Width-254,14,237,56).Contains(p)
            || new Rect(Width-254,77,235,36).Contains(p)) return false;
        if (encounters.Companion != MountainEncounters.Ride.None && new Rect(Width-254,117,235,24).Contains(p)) return false;
        if (!practice && AuroraRect.Contains(p))return false;
        if (practice && (new Rect(Width/2-85,12,170,28).Contains(p) || new Rect(Width/2-137,45,131,35).Contains(p)
            || ((!airborne || fallen || encounters.YetiProne) && new Rect(Width/2+4,45,141,35).Contains(p)))) return false;
        return feedbackTime <= 0 || !feedbackHitRect.Contains(p);
    }
    void EndOrbit() { orbitPointer = -1; orbit.End(); }
    Vector2 UIPosition(Vector2 screen)=>new Vector2(screen.x-Screen.safeArea.x,Screen.safeArea.yMax-screen.y)/UIScale;
    static Vector2 Stick(Vector2 point,Vector2 center)
    {
        Vector2 v=(point-center)/Radius;
        return Vector2.ClampMagnitude(new Vector2(v.x,-v.y),1);
    }
    void ReadOrbit(int touchCount)
    {
        bool orbitPresent=false;
        if(touchCount>0 && orbitPointer==MouseOrbit)EndOrbit();
        for(int i=0;i<touchCount;i++){
            var t=Input.GetTouch(i);
            int id=t.fingerId;
            Vector2 p=UIPosition(t.position);
            if(t.phase==TouchPhase.Began && orbitPointer==-1 && OrbitArea(p)){
                orbitPointer=id;orbit.Begin(p);
            }
            bool up=t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled;
            if(id==orbitPointer){
                orbitPresent=!up;
                if(t.phase!=TouchPhase.Canceled)orbit.Move(p,Height);
                if(up)EndOrbit();
            }
        }
        if(orbitPointer>=0 && !orbitPresent)EndOrbit();
        if(touchCount==0){
            Vector2 p=UIPosition(Input.mousePosition);
            if(orbitPointer==-1 && Input.GetMouseButtonDown(0) && OrbitArea(p)){
                orbitPointer=MouseOrbit;orbit.Begin(p);
            }
            if(orbitPointer==MouseOrbit){
                orbit.Move(p,Height);
                if(!Input.GetMouseButton(0))EndOrbit();
            }
        }
    }
    void ReadControls(out float edge,out bool brake,out Vector2 trick,out bool hold)
    {
        int touchCount=Input.touchCount;
        ReadOrbit(touchCount);
        if(fallen){
            edge=0;brake=hold=false;trick=Vector2.zero;
            if(Input.GetKeyDown(KeyCode.Space))TapToRise();
            for(int i=0;i<touchCount && fallen;i++){
                var touch=Input.GetTouch(i);
                if(touch.phase==TouchPhase.Began && InsideStrugglePad(touch.position))TapToRise();
            }
            // Unity can mirror the first touch as a mouse event.
            if(fallen && touchCount==0 && Input.GetMouseButtonDown(0) && InsideStrugglePad(Input.mousePosition))TapToRise();
            return;
        }
        if(Input.GetKeyDown(KeyCode.Space) && !airborne)
            queuedJump=SkiPhysics.JumpSpeed(Input.GetKey(KeyCode.LeftShift) ? 1f : 0f);
        bool leftPresent=false,rightPresent=false;
        for(int i=0;i<touchCount;i++){
            var t=Input.GetTouch(i);Vector2 p=UIPosition(t.position);int id=t.fingerId;
            if(t.phase==TouchPhase.Began){
                if(leftId<0 && Vector2.Distance(p,LeftPad)<Radius*1.42f)leftId=id;
                else if(rightId<0 && Vector2.Distance(p,RightPad)<Radius*1.42f){
                    rightId=id;
                    pendingFlick=Vector2.zero;
                    charging=!airborne;
                    jumpOrigin=p;
                    jumpStroke=0;
                }
            }
            bool up=t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled;
            if(id==leftId){leftPresent=!up;leftStick=up?Vector2.zero:Stick(p,LeftPad);if(up)leftId=-1;}
            if(id==rightId){
                rightPresent=!up;
                rightStick=Stick(p,charging?jumpOrigin:RightPad);
                if(charging){
                    jumpStroke=rightStick.magnitude;
                    if(t.phase==TouchPhase.Ended && !airborne)queuedJump=SkiPhysics.JumpSpeed(jumpStroke);
                }
                if(up){
                    EndFlick(rightStick,t.phase==TouchPhase.Ended);
                    rightId=-1;charging=false;rightStick=Vector2.zero;
                }
            }
        }
        if(!leftPresent){leftId=-1;leftStick=Vector2.zero;}
        if(!rightPresent){rightId=-1;rightStick=Vector2.zero;charging=false;jumpStroke=0;}
        edge=leftId>=0?leftStick.x:(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
        brake=leftStick.y<-.55f||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow);
        streamline=brake?0:Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:
            Mathf.InverseLerp(.3f,1,leftStick.y);
        trick=rightStick;
        Vector2 keys=new Vector2((Input.GetKey(KeyCode.L)?1:0)-(Input.GetKey(KeyCode.J)?1:0),
                                 (Input.GetKey(KeyCode.I)?1:0)-(Input.GetKey(KeyCode.K)?1:0));
        if(keys!=Vector2.zero)trick=keys.normalized;
        hold=(rightId>=0 && rightStick.magnitude<.3f)||Input.GetKey(KeyCode.G);
    }
    bool InsideStrugglePad(Vector2 screen)=>Vector2.Distance(UIPosition(screen),RightPad)<=Radius*1.12f;
    void TapToRise(){
        struggleTapAt=Time.unscaledTime;
        Struggle();
    }
    void InitUI()
    {
        if(disc!=null)return;
        const int n=96;disc=new Texture2D(n,n,TextureFormat.RGBA32,false);
        disc.wrapMode=TextureWrapMode.Clamp;disc.filterMode=FilterMode.Bilinear;
        var pix=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float r=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(n/2,n/2));
            pix[y*n+x]=new Color(1,1,1,Mathf.Clamp01(n*.5f-r));
        }
        disc.SetPixels32(pix);disc.Apply(false,true);
        // A trail-marker silhouette for the downhill action, with a curved tail and pointed nose.
        const int signW=248,signH=54;
        trailSign=new Texture2D(signW,signH,TextureFormat.RGBA32,false);
        trailSign.wrapMode=TextureWrapMode.Clamp;
        var signPixels=new Color32[signW*signH];
        for(int y=0;y<signH;y++)for(int x=0;x<signW;x++){
            float dy=Mathf.Abs(y+.5f-signH*.5f);
            float tail=signH*.5f-Vector2.Distance(new Vector2(Mathf.Min(x+.5f,27),dy),new Vector2(27,0));
            float nose=signW-x-.5f-dy*.73f;
            signPixels[y*signW+x]=new Color(1,1,1,Mathf.Clamp01(Mathf.Min(tail,nose)));
        }
        trailSign.SetPixels32(signPixels);trailSign.Apply(false,true);
        words=new GUIStyle(GUI.skin.label);
        words.font=Resources.Load<Font>("MountainType");
        chinese=PlayerPrefs.GetInt("menuChinese",Application.systemLanguage==SystemLanguage.English?0:
            (Application.systemLanguage==SystemLanguage.Chinese || Application.systemLanguage==SystemLanguage.ChineseSimplified || Application.systemLanguage==SystemLanguage.ChineseTraditional?1:0))==1;
        words.padding=new RectOffset();words.clipping=TextClipping.Clip;words.wordWrap=false;
    }
    static void Fill(Rect rect,Color c,Texture tex=null)
    {
        var old=GUI.color;GUI.color=c;GUI.DrawTexture(rect,tex?tex:Texture2D.whiteTexture);GUI.color=old;
    }
    void Text(Rect r,string s,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
    {
        words.fontSize=size;words.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        words.alignment=align;words.normal.textColor=color;GUI.Label(r,s,words);
    }
    static void Round(Rect r,Color tint,float radius){
        GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius);
    }
    void Pad(Vector2 p,Vector2 value,string tag)
    {
        Rect Circle(Vector2 c,float radius)=>new Rect(c.x-radius,c.y-radius,2*radius,2*radius);
        Fill(Circle(p,Radius),new Color(.93f,.98f,1,.83f),disc);
        Fill(Circle(p,Radius-2),new Color(.06f,.15f,.20f,.64f),disc);
        var knob=p+new Vector2(value.x,-value.y)*31;
        Fill(Circle(knob,17),Gold,disc);
        Text(new Rect(p.x-70,p.y+Radius-6,140,25),tag,13,Navy,true,TextAnchor.MiddleCenter);
    }
    void StrugglePad(){
        Vector2 p=RightPad;
        float pulse=1-Mathf.Clamp01((Time.unscaledTime-struggleTapAt)/.24f);
        float radius=Radius-4*pulse;
        var ring=new Rect(p.x-radius,p.y-radius,2*radius,2*radius);
        Fill(ring,Gold,disc);
        Fill(new Rect(ring.x+3,ring.y+3,ring.width-6,ring.height-6),Navy,disc);
        Text(new Rect(p.x-56,p.y-28,112,30),L("STRUGGLE","挣扎"),16,White,true,TextAnchor.MiddleCenter);
        for(int i=0;i<StrugglesToStand;i++){
            float offset=(i-(StrugglesToStand-1)*.5f)*14;
            Fill(new Rect(p.x+offset-4,p.y+11,8,8),i<struggles?Gold:Slate,disc);
        }
        Text(new Rect(p.x-77,p.y+Radius-5,154,24),L("TAP / SPACE","点按 / 空格"),13,Navy,true,TextAnchor.MiddleCenter);
    }
    string ProtectionText(){
        if(fallen)return L($"STRUGGLE   {struggles}/{StrugglesToStand}",$"倒地挣扎   {struggles}/{StrugglesToStand}");
        switch(encounters.Companion){
            case MountainEncounters.Ride.Both:return L("SLED PROTECTION","雪橇保护");
            case MountainEncounters.Ride.Penguin:return L("PENGUIN COVER","企鹅保护");
            case MountainEncounters.Ride.Yeti:return encounters.YetiProne?L("YETI BELLY SLIDE","雪怪腹滑中"):L("YETI COVER","雪怪保护");
            default:return L("ON SKIS","雪板滑行");
        }
    }
    Rect AuroraRect=>new Rect(Width*.5f-99,14,198,48);
    void DrawAurora() {
        var box=AuroraRect;
        float left=box.x+12;
        bool live=aurora.Active;
        var mint=new Color(.36f,.95f,.86f);
        Round(box,live?Pine:Navy,10);
        string title=live?L($"AURORA   ×2    {aurora.Remaining:0.0}s",$"极光   ×2    {aurora.Remaining:0.0} 秒"):
            L($"AURORA    {aurora.Charge} / 3",$"极光充能    {aurora.Charge} / 3");
        Text(new Rect(left,17,174,24),title,14,live?Gold:White,true,TextAnchor.MiddleCenter);
        if(live) {
            Round(new Rect(left,45,174,6),Slate,3);
            Round(new Rect(left,45,174*aurora.Remaining/AuroraLine.Duration,6),Gold,3);
        }else for(int i=0;i<3;i++)
            Round(new Rect(left+i*60,45,54,6),i<aurora.Charge?mint:Slate,3);
    }

    void OnGUI()
    {
        InitUI();Matrix4x4 original=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.safeArea.x,Screen.height-Screen.safeArea.yMax,0),Quaternion.identity,new Vector3(UIScale,UIScale,1));
        float w=Width,hudH=Height;
        if(stage==Stage.Skiing){
            lastMenu=-1;
            if(practice){
                Round(new Rect(w/2-85,12,170,28),Navy,8);
                Text(new Rect(w/2-85,12,170,28),L("DEBUG TRIAL","雪道调试中"),15,Gold,true,TextAnchor.MiddleCenter);
                if(Button(new Rect(w/2-137,45,131,35),fallen?L("Reset trial","重新试滑"):L("Test impact","测试碰撞"))){
                    if(fallen)ApplyTrial(true);else DebugImpact();
                }
                if(fallen || encounters.YetiProne){
                    if(Button(new Rect(w/2+4,45,141,35),L("Pose","姿态")+" "+(fallStyle+1)+" / 3"))NextFallStyle();
                }else if(!airborne && Button(new Rect(w/2+4,45,141,35),L("Test jump","试跳")))queuedJump=SkiPhysics.JumpSpeed(1);
            }
            if(!practice)DrawAurora();
            Round(new Rect(18,14,282,76),Navy,10);
            string route=course.ResortActive?L($"CHAIRLIFT  /  LAP {Distance/ChairliftMountain.RunLength+1}",$"索道雪山  /  第 {Distance/ChairliftMountain.RunLength+1} 圈"):
                (Distance/400)%3==0?L("PINE VILLAGE","松林雪村"):(Distance/400)%3==1?L("GONDOLA PASS","缆车山口"):L("SUMMIT PARK","山顶公园");
            Text(new Rect(30,20,174,19),route,14,Gold,true);
            Text(new Rect(190,20,96,19),WeatherLabel(weather.Condition),11,White,false,TextAnchor.MiddleRight);
            Text(new Rect(30,41,250,29),$"{Distance} m    {speed*3.6f:0} km/h",22,White,true);
            int segment=course.ResortActive?ChairliftMountain.RunLength:400;
            Fill(new Rect(30,77,252,3),Muted);Fill(new Rect(30,77,252*(Distance%segment)/segment,3),Gold);
            Round(new Rect(w-254,14,167,56),Navy,10);
            Text(new Rect(w-242,18,144,22),score+L("  PTS","  分"),18,White,true);
            Text(new Rect(w-242,42,150,18),ProtectionText(),13,Gold);
            if(Button(new Rect(w-78,14,61,56),"II"))PauseRun();
            float gap=encounters.Gap;
            float danger=Mathf.SmoothStep(0,1,Mathf.InverseLerp(58,4,gap));
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*Mathf.PI*1.4f);
            Color warning=Color.Lerp(new Color(.62f,.87f,.89f),new Color(1,.32f,.16f),danger);
            Round(new Rect(w-254,77,235,36),Color.Lerp(Navy,new Color(.44f,.13f,.08f),danger*(.44f+.4f*pulse)),8);
            Text(new Rect(w-244,78,219,22),L($"AVALANCHE   {gap:0} m behind",$"雪崩距离   {gap:0} 米"),13,White,true);
            Fill(new Rect(w-244,103,215,4),new Color(.38f,.46f,.48f));
            Fill(new Rect(w-244,103,215*Mathf.Clamp01(gap/110),4),warning);
            if(encounters.Companion!=MountainEncounters.Ride.None){
                Round(new Rect(w-254,117,235,24),Navy,6);
                Text(new Rect(w-244,117,219,24),$"{RideName()}   +{rideBoost*3.6f:0} km/h",13,Gold,true);
            }
            if(feedbackTime>0){
                words.fontSize=14;
                words.fontStyle=FontStyle.Bold;
                string caption=FeedbackText(feedback);
                var content=new GUIContent(caption);
                float messageWidth=Mathf.Min(w-520,words.CalcSize(content).x+38);
                var messageRect=new Rect((w-messageWidth)/2,100,messageWidth,32);
                feedbackHitRect=messageRect;
                Fill(messageRect,Navy);
                Text(messageRect,caption,14,Gold,true,TextAnchor.MiddleCenter);
            }
            Pad(LeftPad,leftStick,L("TUCK / BRAKE","上推收身 / 下拉刹车"));
            if(fallen)StrugglePad();
            else Pad(RightPad,rightStick,charging ? L($"POWER  {jumpStroke:P0}",$"蓄力  {jumpStroke:P0}") : airborne ? L("TRICK","特技") : L("JUMP","跳跃"));
        }else if(stage!=Stage.Launch){
            PresentMenu(w,hudH);
        }
        GUI.matrix=original;
    }
}

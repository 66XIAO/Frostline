using UnityEngine;

public sealed partial class DownhillRun
{
    bool Button(Rect r,string s,bool primary=false,bool trail=false,bool selected=false){
        int id=GUIUtility.GetControlID(FocusType.Keyboard,r);
        var e=Event.current;
        bool inside=r.Contains(e.mousePosition);
        bool held=GUIUtility.hotControl==id;
        bool clicked=false;
        switch(e.GetTypeForControl(id)){
            case EventType.MouseDown:
                if(e.button==0 && GUI.enabled && inside){
                    sound.PressButton();GUIUtility.hotControl=id;GUIUtility.keyboardControl=id;e.Use();
                }
                break;
            case EventType.MouseDrag:
                if(held)e.Use();
                break;
            case EventType.MouseUp:
                if(held && e.button==0){
                    clicked=GUI.enabled && inside;GUIUtility.hotControl=0;e.Use();
                }
                break;
            case EventType.KeyDown:
                if(GUI.enabled && GUIUtility.keyboardControl==id && ButtonKey(e.keyCode)){
                    if(keyHeldButton!=id)sound.PressButton();
                    keyHeldButton=id;e.Use();
                }
                break;
            case EventType.KeyUp:
                if(keyHeldButton==id && ButtonKey(e.keyCode)){
                    clicked=GUI.enabled && GUIUtility.keyboardControl==id;keyHeldButton=0;e.Use();
                }
                break;
        }
        if(clicked){sound.ReleaseButton();releasedButton=id;buttonReleasedAt=Time.unscaledTime;}
        bool down=(held && inside) || keyHeldButton==id;
        float phase=releasedButton==id?Mathf.Clamp01((Time.unscaledTime-buttonReleasedAt)/.26f):1;
        float spring=Mathf.Sin(phase*Mathf.PI*2)*(1-phase)*(1-phase);
        Rect face=r;
        face.y+=down?3:-spring*(trail?4:2);
        float inset=down?2:-spring;
        face.xMin+=inset;face.xMax-=inset;
        if(trail)face.x+=down?3:spring*4;
        Color tint=primary || trail?Gold:selected?new Color(.58f,.89f,.88f):new Color(.09f,.23f,.27f,.96f);
        tint=down?Color.Lerp(tint,Pine,.25f):Color.Lerp(tint,Color.white,(1-phase)*.30f);
        var shadow=face;shadow.y+=down?1:3;
        if(trail){Fill(shadow,Navy,trailSign);Fill(face,tint,trailSign);}
        else{Round(shadow,Navy,face.height*.5f);Round(face,tint,face.height*.5f);}
        if(selected){
            float d=7+spring*2;
            Fill(new Rect(face.x+10,face.center.y-d/2,d,d),Pine,disc);
        }
        Text(face,s,17,(primary || selected || trail)?Navy:White,true,TextAnchor.MiddleCenter);
        if(phase<1)SnowDust(new Vector2(face.xMax-17,face.y+4),phase,trail?9:5);
        return clicked;
    }

    bool ButtonKey(KeyCode key)=>key==KeyCode.Return || key==KeyCode.KeypadEnter || (stage!=Stage.Skiing && key==KeyCode.Space);

    void SnowDust(Vector2 origin,float t,int count){
        if(Event.current.type!=EventType.Repaint)return;
        for(int i=0;i<count;i++){
            float size=2+i%3;
            float x=origin.x+(i-count*.48f)*(3+7*t);
            float y=origin.y-(12+(i*7)%19)*Mathf.Sin(t*2.1f)+8*t*t;
            Fill(new Rect(x,y,size,size),new Color(.85f,.97f,1,(1-t)*.96f),disc);
        }
    }

    void PresentMenu(float width,float height){
        int page=tuningPanel?(radiusPanel?(stylePanel?13:12):11):audioSettings?10:help?9:(int)stage;
        if(page!=lastMenu){
            if(lastMenu>=0 || stage==Stage.Paused || stage==Stage.Rescue)sound.OpenPanel();
            lastMenu=page;menuOpenedAt=Time.unscaledTime;releasedButton=keyHeldButton=0;
        }
        float t=Mathf.Clamp01((Time.unscaledTime-menuOpenedAt)/.34f);
        float rest=(1-t)*(1-t)*(1-t);
        bool sideSheet=help || audioSettings || radiusPanel;
        float slide=sideSheet?-18*rest:0;
        float lift=sideSheet?0:18*rest-2*Mathf.Sin(Mathf.PI*t);
        GUI.BeginGroup(new Rect(slide,lift,width,height));
        Menu(width,height);
        if(t<1){
            float x=tuningPanel?width/2-175:123;
            float panelHeight=tuningPanel?(radiusPanel?(stylePanel?414:334):374):help?306:270;
            float y=tuningPanel || sideSheet?(height-panelHeight)/2:height-254;
            SnowDust(new Vector2(x,y),t,14);
        }
        GUI.EndGroup();
    }
}

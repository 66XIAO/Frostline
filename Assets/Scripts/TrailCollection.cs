using System;
using UnityEngine;
using static AlpineArt;

// Original art for the public source distribution. Dimensions are metres, +Z is downhill.
// Names and pivots intentionally match the optional FBX catalogue.
public static class TrailCollection
{
    static readonly Color Midnight = new Color(.055f,.125f,.195f), Coral = new Color(.99f,.27f,.095f),
        Marine = new Color(.035f,.35f,.43f), Glass = new Color(.18f,.74f,.84f),
        Pine = new Color(.045f,.28f,.29f), Frost = new Color(.68f,.86f,.95f),
        Cedar = new Color(.53f,.245f,.13f), Gold = new Color(1,.72f,.20f);
    public static readonly string[] Equipment = {
        "RaceSkis","RaceSeatedLegs","RaceTorso","RaceHelmet","RaceScarf",
        "RaceThighL","RaceThighR","RaceShinL","RaceShinR","RaceBootL","RaceBootR",
        "RaceArmL","RaceArmR","RaceForearmL","RaceForearmR","RacePoleL","RacePoleR"
    };
    public static readonly string[] Landscape = {
        "SnowFir","SnowSpruce","BaseChalet","SummitChalet","CourseBoulder","TrailSign",
        "LiftTower","RedGate","BlueGate","SnowCliff","IceCliff","CourseLog","CourseFence",
        "LiftCabin","Massif","FrozenFalls","IceArch"
    };
    public static readonly string[] Companions = {
        "TrailBirdBody","TrailBirdHead","BirdFin","BearBody","BearHead","BearPaw","RescueSled"
    };

    static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);

    public static Mesh Make(string name, int resolution) {
        var m = new AlpineGeometry(resolution);
        if (name=="Racer") {
            foreach (string part in Equipment)
                if (part!="RaceSeatedLegs") Outfit(m,part);
        } else if (name.StartsWith("Race",StringComparison.Ordinal)) Outfit(m,name);
        else if (name=="RescueSled") Sled(m);
        else if (Array.IndexOf(Companions,name)>=0) Animal(m,name);
        else Scenery(m,name);
        return m.Build(name);
    }

    static void Outfit(AlpineGeometry m,string part) {
        switch (part) {
            case "RaceSkis":
                for (int side=-1;side<=1;side+=2) {
                    float x=side*.22f;
                    m.Block(V(x,.046f,.035f),V(.18f,.05f,2.16f),Midnight,0,.15f);
                    m.Block(V(x,.076f,.035f),V(.17f,.018f,2.16f),Glass,0,.15f);
                    m.Block(V(x,.09f,-.58f),V(.145f,.014f,.35f),Gold);
                    m.Block(V(x,.115f,0),V(.195f,.084f,.455f),Midnight);
                }
                return;
            case "RaceSeatedLegs":
                m.Ellipsoid(V(0,.844f,-.09f),V(.285f,.128f,.17f),Ink);
                return;
            case "RaceTorso":
                m.Ellipsoid(V(0,.872f,-.09f),V(.273f,.16f,.19f),Midnight);
                m.Rail(V(0,.905f,-.06f),V(0,1.30f,.09f),.245f,.286f,Coral,10);
                m.Ellipsoid(V(0,1.32f,.1f),V(.32f,.146f,.22f),Coral);
                m.Rail(V(0,.91f,-.06f),V(0,.96f,-.04f),.249f,.255f,Midnight,10);
                m.Rail(V(0,1.366f,.11f),V(0,1.445f,.14f),.218f,.199f,Gold,10);
                // Expedition pack with lash tabs, a flap and a contrasting rescue cross.
                m.Block(V(0,1.177f,-.231f),V(.344f,.36f,.193f),Marine);
                m.Block(V(0,1.311f,-.273f),V(.356f,.108f,.132f),Teal);
                m.Block(V(0,1.145f,-.333f),V(.13f,.043f,.017f),Snow);
                m.Block(V(0,1.145f,-.333f),V(.043f,.13f,.018f),Snow);
                for(int i=-1;i<=1;i+=2) {
                    m.Block(V(i*.132f,1.235f,-.339f),V(.027f,.09f,.025f),Gold);
                    m.Rail(V(i*.172f,1.31f,-.21f),V(i*.166f,1.4f,.16f),.036f,.037f,Ink);
                }
                return;
            case "RaceHelmet":
                m.Ellipsoid(V(0,1.606f,.175f),V(.215f,.215f,.225f),Snow);
                m.Ellipsoid(V(0,1.578f,.19f),V(.221f,.137f,.231f),Midnight);
                m.Ellipsoid(V(0,1.614f,.332f),V(.212f,.107f,.117f),Gold);
                m.Ellipsoid(V(0,1.617f,.349f),V(.205f,.09f,.111f),Marine);
                m.Ellipsoid(V(-.065f,1.65f,.443f),V(.082f,.016f,.014f),Glass,6,2);
                m.Block(V(0,1.626f,-.044f),V(.148f,.056f,.028f),Coral);
                for(int i=-1;i<=1;i+=2)
                    m.Ellipsoid(V(i*.202f,1.566f,.172f),V(.041f,.084f,.075f),Ink,6,2);
                return;
            case "RaceScarf":
                m.Block(V(-.158f,1.393f,-.294f),V(.113f,.044f,.505f),Gold);
                m.Block(V(-.158f,1.393f,-.47f),V(.115f,.047f,.045f),Coral);
                return;
        }
        float s=part.EndsWith("L",StringComparison.Ordinal)?-1:1;
        var hip=V(s*.17f,.85f,-.10f); var knee=V(s*.26f,.56f,.21f); var ankle=V(s*.22f,.27f,0);
        var shoulder=V(s*.28f,1.32f,.095f); var elbow=V(s*.44f,1.02f,-.07f); var hand=V(s*.47f,1.08f,.27f);
        var point=V(s*.59f,.08f,-.83f);
        switch(part.Substring(0,part.Length-1)) {
            case "RaceThigh":
                m.Rail(hip,knee,.136f,.106f,Marine,8);
                m.Ellipsoid(hip,Vector3.one*.133f,Marine,6,2);
                break;
            case "RaceShin":
                m.Rail(knee,ankle,.117f,.092f,Marine,8);
                m.Ellipsoid(knee,V(.115f,.116f,.121f),Teal,6,2);
                break;
            case "RaceBoot":
                m.Block(ankle+V(0,-.062f,.042f),V(.19f,.14f,.365f),Ink);
                m.Rail(ankle-Vector3.up*.061f,ankle+Vector3.up*.119f,.114f,.115f,Midnight,8);
                m.Rail(ankle+Vector3.up*.04f,ankle+Vector3.up*.079f,.12f,.121f,Gold,8);
                break;
            case "RaceArm":
                m.Ellipsoid(shoulder,V(.121f,.122f,.12f),Coral,6,2);
                m.Rail(shoulder,elbow,.116f,.092f,Coral,8);
                m.Rail(Vector3.Lerp(shoulder,elbow,.36f),Vector3.Lerp(shoulder,elbow,.50f),.117f,.114f,Snow,8);
                break;
            case "RaceForearm":
                m.Ellipsoid(elbow,Vector3.one*.10f,Coral,6,2);
                m.Rail(elbow,hand,.103f,.079f,Coral,8);
                m.Rail(Vector3.Lerp(elbow,hand,.69f),hand,.091f,.084f,Ink);
                m.Ellipsoid(hand,V(.095f,.098f,.111f),Midnight,6,2);
                break;
            case "RacePole":
                m.Rail(hand,point,.015f,.009f,Midnight);
                m.Rail(Vector3.Lerp(hand,point,.12f),Vector3.Lerp(hand,point,.39f),.016f,.015f,Gold);
                m.Rail(Vector3.Lerp(hand,point,.925f),Vector3.Lerp(hand,point,.945f),.077f,.07f,Coral);
                break;
            default: throw new ArgumentException("Unknown clothing part: "+part);
        }
    }

    static void Sled(AlpineGeometry m) {
        for(int i=-1;i<=1;i+=2) {
            m.Block(V(i*.61f,.039f,.035f),V(.144f,.104f,5.31f),Midnight,0,.32f);
            m.Rail(V(i*.84f,.73f,-1.95f),V(i*.84f,.73f,1.86f),.048f,.048f,Gold);
            for(int j=-1;j<=1;j++)
                m.Rail(V(i*.61f,.065f,j*1.66f),V(i*.84f,.73f,j*1.66f),.045f,.045f,Ink);
        }
        m.Block(V(0,.348f,-2.27f),V(1.7f,.14f,.46f),Coral);
        m.Block(V(0,.348f,-.21f),V(1.7f,.14f,3.66f),Coral);
        m.Block(V(0,.382f,1.97f),V(1.7f,.16f,.71f),Coral);
        m.Block(V(0,.46f,2.517f),V(1.23f,.17f,.41f),Coral,0,.14f);
        foreach(float z in new[]{-1.55f,-.04f,1.43f}) {
            m.Block(V(0,.539f,z),V(1,.24f,.72f),Marine);
            m.Block(V(0,.668f,z),V(1.04f,.065f,.76f),Frost);
        }
    }

    static void Animal(AlpineGeometry m,string name) {
        bool bear=name=="BearBody";
        if(name=="BearPaw") {
            m.Ellipsoid(V(0,.235f,0),V(.202f,.34f,.2f),Snow);
            m.Ellipsoid(V(0,0,.04f),V(.212f,.142f,.265f),Marine);
            return;
        }
        if(name=="BirdFin") {
            m.Ellipsoid(V(.22f,0,0),V(.35f,.069f,.167f),Midnight);
            return;
        }
        if(name=="BearHead" || name=="TrailBirdHead"){
            Face(m,name=="BearHead");
            return;
        }
        m.Ellipsoid(bear?V(0,.74f,-.08f):V(0,.338f,0),
            bear?V(.585f,.466f,.9f):V(.478f,.332f,.91f),bear?Snow:Midnight);
        if(bear) {
            // A short overlapping ruff leaves the rider's saddle clear.
            for(int i=-2;i<=2;i++) {
                float x=i*.191f;
                m.Ellipsoid(V(x,.694f-.024f*Mathf.Abs(i),.649f-x*x),V(.183f,.24f,.18f),i%2==0?Snow:Frost);
            }
        } else {
            m.Ellipsoid(V(0,.235f,.062f),V(.45f,.226f,.86f),Snow);
            m.Rail(V(0,.407f,.493f),V(0,.43f,.595f),.343f,.324f,Coral,10);
            m.Rail(V(0,.419f,.551f),V(0,.423f,.572f),.34f,.337f,Gold,10);
            for(int i=-1;i<=1;i+=2)
                m.Ellipsoid(V(.175f*i,.166f,-.811f),V(.11f,.054f,.20f),Gold,6,2);
        }
    }

    public static Vector3 Neck(bool bear) => bear?V(0,.83f,.8f):V(0,.45f,.75f);

    // Local origin at the centre of the skull, shared with the moving neck joint.
    static void Face(AlpineGeometry m,bool bear) {
        m.Ellipsoid(Vector3.zero,Vector3.one*(bear?.423f:.331f),bear?Frost:Midnight);
        m.Ellipsoid(V(0,-.046f,bear?.3f:.196f),V(.31f,.231f,.174f),bear?Marine:Snow);
        m.Ellipsoid(V(0,-.078f,bear?.478f:.376f),bear?V(.136f,.075f,.096f):V(.13f,.058f,.15f),bear?Midnight:Gold,6,2);
        for(int i=-1;i<=1;i+=2) {
            if(bear) {
                var middle=V(.441f*i,.256f,0);
                m.Rail(V(.256f*i,.148f,0),middle,.123f,.098f,Gold);
                m.Rail(middle,middle+V(.086f*i,.228f,0),.099f,.013f,Amber);
                m.Rail(V(.046f*i,.29f,.133f),V(.175f*i,.479f,.08f),.137f,.021f,Snow,6);
                m.Ellipsoid(V(.178f*i,-.076f,.434f),V(.055f,.025f,.021f),Glass,6,2);
            } else {
                m.Ellipsoid(V(.172f*i,-.059f,.336f),V(.051f,.025f,.018f),new Color(1,.49f,.31f),6,2);
            }
            m.Ellipsoid(V(.136f*i,.046f,bear?.442f:.324f),V(.052f,.064f,.041f),Midnight,6,2);
            m.Ellipsoid(V(.136f*i-.013f,.068f,bear?.479f:.361f),Vector3.one*.016f,Snow,6,2);
        }
    }

    static void Scenery(AlpineGeometry m,string name) {
        switch(name) {
            case "SnowFir": case "SnowSpruce":
                bool fir=name=="SnowFir";
                m.Rail(V(0,-.14f,0),V(0,.53f,0),.04f,.027f,Cedar);
                for(int j=0;j<3;j++) {
                    float r=(fir?.253f:.202f)-.045f*j,y=.15f+j*.231f;
                    m.Rail(V(0,y,0),V(0,y+.38f,0),r,.014f,Pine,7,.11f);
                    m.Rail(V(0,y+.089f,0),V(0,y+.408f,0),r*.915f,.008f,j==0?Frost:Snow,7,.14f);
                }
                break;
            case "BaseChalet": case "SummitChalet":
                bool summit=name=="SummitChalet";
                m.Block(V(0,1.72f,0),V(7.6f,3.45f,6),summit?Marine:Cedar);
                m.Block(V(0,2.96f,0),V(7.93f,.27f,6.23f),Ink);
                m.Block(V(0,3.53f,0),V(4.82f,1.57f,6),Cedar);
                m.Block(V(0,4.33f,0),V(2.37f,.82f,6),Cedar);
                m.Block(V(0,1.16f,-3.06f),V(1.23f,2.26f,.21f),Midnight);
                for(int i=-1;i<=1;i+=2) {
                    m.Block(V(i*2.11f,4.19f,0),V(4.99f,.51f,7.07f),Ink,-i*25);
                    m.Block(V(i*2.11f,4.53f,0),V(5.13f,.44f,7.13f),Snow,-i*25);
                    for(int j=-1;j<=1;j+=2) {
                        m.Block(V(i*2.35f,1.78f,3.044f*j),V(1.59f,1.26f,.18f),Ink);
                        m.Block(V(i*2.35f,1.78f,3.124f*j),V(1.34f,1.017f,.068f),Gold);
                        m.Block(V(i*2.35f,1.78f,3.179f*j),V(.087f,1.1f,.06f),Cedar);
                    }
                    m.Block(V(i*3.84f,1.77f,0),V(.19f,1.22f,3.67f),Gold);
                }
                m.Block(V(2.31f,4.96f,1.3f),V(.78f,2.6f,.78f),Cedar);
                m.Block(V(2.31f,6.31f,1.3f),V(.92f,.25f,.92f),Snow);
                break;
            case "RedGate": case "BlueGate":
                Color flag=name=="RedGate"?Red:new Color(.05f,.37f,.93f);
                m.Rail(V(0,-.02f,0),V(0,2.48f,0),.071f,.060f,flag);
                m.Rail(V(0,2.388f,0),V(0,2.50f,0),.083f,.083f,Snow);
                m.Block(V(.504f,2.026f,0),V(1,.73f,.042f),flag);
                m.Block(V(.725f,2.026f,0),V(.134f,.729f,.049f),Snow);
                break;
            case "TrailSign":
                m.Rail(V(0,-.10f,0),V(0,2.69f,0),.108f,.105f,Ink);
                m.Block(V(0,2.05f,.097f),V(2.8f,1.02f,.18f),Pine);
                for(int i=-1;i<=1;i+=2)m.Block(V(.43f,i*.15f+2.05f,.208f),V(.54f,.135f,.07f),Gold,-i*39);
                m.Block(V(-.29f,2.05f,.208f),V(1.54f,.135f,.07f),Snow);
                break;
            case "LiftTower":
                m.Rail(V(0,-1,0),V(0,7.89f,0),.42f,.26f,Ink);
                m.Block(V(0,7.8f,0),V(5,.4f,.49f),Marine);
                for(int i=-1;i<=1;i+=2)m.Rail(V(0,5.8f,0),V(i*1.95f,7.78f,0),.111f,.134f,Ink);
                break;
            case "LiftCabin":
                m.Rail(V(0,.83f,0),V(0,2.34f,0),.084f,.084f,Ink);
                m.Block(V(0,0,0),V(2.46f,2.1f,2.1f),Red);
                m.Block(V(0,.27f,0),V(2.56f,.98f,2.22f),Marine);
                m.Block(V(0,1.05f,0),V(2.63f,.24f,2.23f),Snow);
                break;
            case "CourseBoulder":
                m.Ellipsoid(V(0,.33f,0),V(1,.62f,1),Ink);
                m.Ellipsoid(V(0,.754f,0),V(.865f,.296f,.865f),Snow);
                break;
            case "CourseLog":
                m.Rail(V(-1,.429f,0),V(1,.429f,0),.412f,.35f,Cedar,9);
                m.Ellipsoid(V(0,.773f,0),V(.991f,.211f,.365f),Snow);
                break;
            case "CourseFence":
                for(int i=-1;i<=1;i+=2)m.Block(V(i*.934f,.487f,0),V(.12f,1.01f,.265f),Ink);
                m.Block(V(0,.654f,0),V(2,.57f,.29f),Red);
                for(int i=-2;i<=2;i++)m.Block(V(i*.373f,.654f,0),V(.15f,.534f,.306f),Snow,-26);
                break;
            case "Massif":
                for(int i=-1;i<=1;i++) {
                    float h=i==0?1:i<0?.74f:.548f;
                    float dx=i*.568f;
                    m.Rail(V(dx,-.33f,0),V(dx,h,0),.97f,.035f,Ink,7,.12f);
                    m.Rail(V(dx,h*.42f,0),V(dx,h+.025f,0),.513f,.028f,Frost,7,.115f);
                }
                break;
            case "SnowCliff": case "IceCliff":
                m.Rail(V(0,-.066f,0),V(.052f,.95f,0),.607f,.459f,name=="IceCliff"?Glass:Ink,7,.14f);
                m.Ellipsoid(V(.05f,.931f,0),V(.486f,.075f,.494f),Snow);
                break;
            case "FrozenFalls":
                for(int i=-4;i<=4;i++) {
                    float h=19+6*Mathf.Cos(i*1.174f);
                    m.Rail(V(i*1.03f,-2,0),V(i*1.03f,h,0),.27f,1.23f,i%2==0?Glass:Frost,7);
                    m.Ellipsoid(V(i*1.03f,h,0),V(1.35f,.99f,1.27f),Snow);
                }
                break;
            case "IceArch":
                for(int i=-1;i<=1;i+=2)m.Rail(V(i*5,-3,0),V(i*3.4f,10,0),2.12f,1.38f,Glass,7,.06f);
                m.Rail(V(-3.8f,9.6f,0),V(3.8f,9.6f,0),1.41f,1.41f,Frost,8);
                m.Ellipsoid(V(0,10.63f,0),V(5.35f,.827f,1.77f),Snow);
                break;
            default: throw new ArgumentException("Unknown landscape model: "+name);
        }
    }
}

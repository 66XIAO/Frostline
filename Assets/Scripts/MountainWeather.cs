using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

public sealed class MountainWeather
{
    public const int MaxFlakes=1536;
    static readonly string[] Names={"Auto","Clear","Snow","Heavy snow","Blizzard"};
    static readonly int SnowMotion=Shader.PropertyToID("_SnowMotion");
    readonly Transform cloud;
    readonly Mesh mesh;
    readonly Material sky,snow;
    int mode,drawn=-1;
    float intensity,clock,drift,fall;
    public string Setting => Names[mode];
    public string Condition => intensity<.17f?"CLEAR":intensity<.51f?"SNOW":Whiteout<.32f?"HEAVY SNOW":"BLIZZARD";
    public float Whiteout => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,intensity));
    public float Wind => intensity;
    public const float DayLength=240;
    public int TimeMode {get;private set;}
    public float Daylight {get;private set;}=1;
    public Vector3 KeyDirection {get;private set;}=new Vector3(0,1,.44f).normalized;
    float dayPhase=.29f;
    public void NextTime(){
        TimeMode=(TimeMode+1)%3;
        PlayerPrefs.SetInt("mountainTimeMode",TimeMode);PlayerPrefs.Save();
    }
    void Illuminate(float dt,float snowLevel,ref Color haze){
        if(TimeMode==0)dayPhase=Mathf.Repeat(dayPhase+dt/DayLength,1);
        float phase=TimeMode==1?.25f:TimeMode==2?.75f:dayPhase;
        float angle=phase*2*Mathf.PI,altitude=Mathf.Sin(angle);
        Daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.19f,.30f,altitude));
        float twilight=1-Mathf.SmoothStep(0,1,Mathf.Abs(altitude)/.48f);
        var sun=new Vector3(Mathf.Cos(angle),altitude,.44f).normalized;
        var key=altitude>=0?sun:-sun;
        KeyDirection=key;
        var tint=Color.Lerp(new Color(.45f,.57f,.78f),Color.white,Daylight);
        tint=Color.Lerp(tint,new Color(1,.76f,.64f),twilight*(1-.7f*snowLevel)*.65f);
        haze=Color.Lerp(new Color(.12f,.17f,.28f),haze,Daylight);
        haze=Color.Lerp(haze,new Color(.90f,.53f,.40f),twilight*(1-.8f*snowLevel)*.77f);
        Shader.SetGlobalColor("_AlpineTint",tint);
        Shader.SetGlobalVector("_AlpineKey",key);
        sky.SetVector("_SunDir",sun);sky.SetFloat("_Daylight",Daylight);
    }

    public MountainWeather(Transform parent){
        TimeMode=Mathf.Clamp(PlayerPrefs.GetInt("mountainTimeMode",0),0,2);
        mode=Mathf.Clamp(PlayerPrefs.GetInt("weatherMode",0),0,4);
        sky=new Material(Resources.Load<Shader>("WeatherSky"));
        RenderSettings.skybox=sky;
        snow=new Material(Resources.Load<Shader>("CrystalSnow"));
        var go=new GameObject("Layered crystal snowfall");cloud=go.transform;cloud.SetParent(parent,false);
        mesh=MakeField();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=snow;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }

    public void Dispose(){
        if(RenderSettings.skybox==sky)RenderSettings.skybox=null;
        Object.Destroy(sky);Object.Destroy(snow);Object.Destroy(mesh);
    }

    static Mesh MakeField(){
        var vertices=new Vector3[MaxFlakes*4];
        var corners=new Vector2[vertices.Length];
        var particles=new List<Vector4>(vertices.Length);
        var indices=new int[MaxFlakes*6];
        var rng=new System.Random(7846);
        float Unit()=>(float)rng.NextDouble();
        for(int i=0;i<MaxFlakes;i++){
            Vector3 seed=new Vector3(Unit(),Unit(),Unit());
            int layer=i%6==0?0:i%6<4?1:2;
            float radius=layer==0?Mathf.Lerp(.046f,.106f,Unit()):Mathf.Lerp(.04f,.087f,Unit());
            int tile=layer==2?3:rng.Next(3);
            Vector4 particle=new Vector4(layer,radius,tile,Unit()*Mathf.PI*2);
            for(int j=0;j<4;j++){
                int v=i*4+j;vertices[v]=seed;particles.Add(particle);
                corners[v]=new Vector2(j==1 || j==2?1:0,j>=2?1:0);
            }
            int k=i*6,start=i*4;
            indices[k]=start;indices[k+1]=start+1;indices[k+2]=start+2;
            indices[k+3]=start;indices[k+4]=start+2;indices[k+5]=start+3;
        }
        var field=new Mesh{name="Seeded snow billboards"};
        field.vertices=vertices;field.uv=corners;field.SetUVs(1,particles);field.triangles=indices;
        field.bounds=new Bounds(Vector3.zero,new Vector3(56,28,56));
        return field;
    }

    public void Next(){mode=(mode+1)%Names.Length;PlayerPrefs.SetInt("weatherMode",mode);PlayerPrefs.Save();}

    public static float AutoIntensity(long distance,float runSeconds){
        float phase=distance%1200;
        float incoming=Mathf.SmoothStep(0,1,Mathf.InverseLerp(120,680,phase));
        float clearing=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(800,1160,phase));
        float peak=Mathf.Lerp(.58f,1,Mathf.Clamp01(runSeconds/150f));
        return peak*incoming*clearing;
    }

    public void Update(long distance,Camera camera,float dt,bool snap,float runSeconds){
        float target=mode==0?AutoIntensity(distance,runSeconds):mode==1?0:mode==2?.32f:mode==3?.72f:1;
        intensity=snap?target:Mathf.MoveTowards(intensity,target,dt*(target<intensity?.046f:.036f));
        float front=Whiteout, snowLevel=Mathf.Clamp01(intensity/.72f);
        RenderSettings.fogStartDistance=Mathf.Lerp(Mathf.Lerp(90,44,snowLevel),2.5f,front);
        RenderSettings.fogEndDistance=Mathf.Lerp(Mathf.Lerp(265,148,snowLevel),23,front);
        sky.SetFloat("_Storm",snowLevel);
        var haze=Color.Lerp(new Color(.90f,.85f,.78f),new Color(.60f,.68f,.75f),snowLevel);
        haze=Color.Lerp(haze,new Color(.80f,.85f,.88f),front);
        Illuminate(dt,snowLevel,ref haze);
        RenderSettings.fogColor=haze;sky.SetColor("_Horizon",haze);
        int count=Mathf.RoundToInt(MaxFlakes*snowLevel*snowLevel);
        if(count!=drawn){
            drawn=count;
            cloud.gameObject.SetActive(count>0);
            if(count>0){
                var range=new SubMeshDescriptor(0,count*6){bounds=mesh.bounds,vertexCount=count*4};
                mesh.SetSubMesh(0,range,MeshUpdateFlags.DontRecalculateBounds);
            }
        }
        if(count==0)return;
        clock=Mathf.Repeat(clock+dt,1000);
        drift=Mathf.Repeat(drift+dt*(.8f+6.5f*snowLevel+front*(13+3*Mathf.Sin(clock*.85f))),20358);
        fall=Mathf.Repeat(fall+dt*(1.25f+intensity),24480);
        cloud.position=camera.transform.position+camera.transform.forward*5;
        snow.SetVector(SnowMotion,new Vector4(drift,fall,clock,intensity));
    }
}

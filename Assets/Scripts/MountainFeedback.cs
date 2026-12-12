using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class DownhillRun
{
    readonly MountBurst[] mountBursts=new MountBurst[2];
    MountBurst previewBurst;
    RenderTexture previewTexture;
    Camera previewCamera;
    int nextBurst;
    MountainEncounters.Ride PreviewRide=>testRide==MountainEncounters.Ride.None?MountainEncounters.Ride.Yeti:testRide;

    Quaternion DisplayedTrickRotation {
        get {
            if(!stunt)return trickRotation;
            float t=Mathf.Clamp01(turnTime/TurnDuration);
            float eased=Mathf.SmoothStep(0,1,t);
            if(trickStyle==0)eased=t*t*t*(t*(t*6-15)+10);
            else if(trickStyle==1)eased=Mathf.SmoothStep(0,1,t-.10f*Mathf.Sin(t*Mathf.PI));
            else eased=Mathf.SmoothStep(0,1,t+.12f*Mathf.Sin(t*Mathf.PI));
            return Quaternion.AngleAxis(360*eased,turnAxis);
        }
    }

    void TrickBodyPose(out float tuck,out float twist,out float reach){
        tuck=grab?.85f:0;twist=reach=0;
        if(!stunt)return;
        float t=Mathf.Clamp01(turnTime/TurnDuration), envelope=Mathf.Sin(Mathf.PI*t);
        float sign=Mathf.Sign(turnAxis.x+turnAxis.y+turnAxis.z);
        if(trickStyle==0){
            tuck=Mathf.Min(1,1.55f*envelope*envelope);
        }else if(trickStyle==1){
            tuck=.5f*envelope;
            twist=sign*envelope*Mathf.Sin(2*Mathf.PI*t+.45f);
        }else{
            reach=envelope*(1-Mathf.SmoothStep(0,1,(t-.36f)/.42f));
            tuck=envelope*Mathf.SmoothStep(0,1,(t-.36f)/.32f);
        }
    }

    void EmitMountChange(MountainEncounters.Ride previous,MountainEncounters.Ride current){
        if((current & ~previous)==0)return;
        var burst=mountBursts[nextBurst]??(mountBursts[nextBurst]=new MountBurst(transform,false));
        nextBurst=(nextBurst+1)%mountBursts.Length;
        burst.Begin(mountVfxStyle,current);
        sound.Mount(mountSoundStyle,current);
    }

    void PreviewMountSound()=>sound.Mount(mountSoundStyle,PreviewRide,true);
    void PreviewTrickSound()=>sound.Trick(trickSoundStyle,true);

    void PreviewMountEffect(){
        if(!previewCamera){
            // The isolated camera renders the same burst mesh as the snow course.
            previewCamera=new GameObject("Mount effect audition").AddComponent<Camera>();
            previewCamera.transform.SetParent(transform,false);
            previewCamera.transform.localPosition=new Vector3(0,1024,-5);
            previewCamera.transform.localRotation=Quaternion.Euler(14,0,0);
            previewCamera.enabled=false;
            previewCamera.cullingMask=1<<30;
            previewCamera.orthographic=true;previewCamera.orthographicSize=2.05f;
            previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=15;
            previewCamera.clearFlags=CameraClearFlags.SolidColor;
            previewCamera.backgroundColor=new Color(.075f,.14f,.19f,1);
            previewCamera.allowHDR=false;previewCamera.allowMSAA=false;
            previewTexture=new RenderTexture(256,208,16){name="Mount effect preview"};
            previewCamera.targetTexture=previewTexture;
            previewBurst=new MountBurst(transform,true);
        }
        previewBurst.Begin(mountVfxStyle,PreviewRide);
        RenderMountPreview(0);
    }

    void RenderMountPreview(float dt){
        Vector3 centre=transform.TransformPoint(new Vector3(0,1022.48f,0));
        previewBurst.Step(dt,centre,transform.rotation,previewCamera);
        previewCamera.Render();
    }

    void DrawMountPreview(Rect bounds){
        if(previewTexture)GUI.DrawTexture(bounds,previewTexture,ScaleMode.ScaleToFit,false);
    }

    void LateUpdate(){
        if(previewBurst!=null && previewBurst.Active)
            RenderMountPreview(Mathf.Min(Time.unscaledDeltaTime,.06f));
        foreach(var burst in mountBursts){
            if(burst==null || !burst.Active)continue;
            if(stage==Stage.Paused)continue;
            if(stage!=Stage.Skiing){burst.Stop();continue;}
            Vector3 feet=course.At(x,z)+Vector3.up*(h+.32f);
            burst.Step(Mathf.Min(Time.deltaTime,.05f),feet,Quaternion.Euler(0,heading,0),chase);
        }
    }

    void OnDestroy(){
        encounters?.Dispose();
        aurora?.Dispose();
        sound?.Dispose();
        weather?.Dispose();
        wake?.Dispose();
        if (disc) Destroy(disc);
        if (trailSign) Destroy(trailSign);
        if (courseMaterial) Destroy(courseMaterial);
        wreck?.Dispose();
        foreach(var burst in mountBursts)burst?.Dispose();
        previewBurst?.Dispose();
        if(previewCamera)previewCamera.targetTexture=null;
        if(previewTexture){previewTexture.Release();Destroy(previewTexture);}
    }

    sealed class MountBurst
    {
        const int Count=64;
        readonly Transform root;
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        readonly Vector3[] vertices=new Vector3[Count*4];
        readonly Color32[] colors=new Color32[Count*4];
        readonly Vector3[] variation=new Vector3[Count];
        float age,scale,duration;
        int style,visible;
        public bool Active=>renderer.enabled;

        public MountBurst(Transform parent,bool preview){
            var go=new GameObject(preview?"Preview snow burst":"Mount snow burst");
            root=go.transform;root.SetParent(parent,false);
            if(preview)go.layer=30;
            mesh=new Mesh{name="Pooled mount flakes"};mesh.MarkDynamic();
            var uv=new Vector2[vertices.Length];
            var faces=new int[Count*6];
            var random=new System.Random(944);
            for(int i=0;i<Count;i++){
                variation[i]=new Vector3((float)random.NextDouble(),(float)random.NextDouble(),(float)random.NextDouble());
                int j=i*4,k=i*6;
                uv[j]=Vector2.zero;uv[j+1]=Vector2.right;uv[j+2]=Vector2.one;uv[j+3]=Vector2.up;
                faces[k]=j;faces[k+1]=j+1;faces[k+2]=j+2;
                faces[k+3]=j;faces[k+4]=j+2;faces[k+5]=j+3;
            }
            mesh.vertices=vertices;mesh.uv=uv;mesh.colors32=colors;mesh.triangles=faces;
            mesh.bounds=new Bounds(Vector3.up,Vector3.one*12);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(Resources.Load<Shader>("MountBurst"));
            renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;
        }

        public void Begin(int choice,MountainEncounters.Ride ride){
            age=0;style=Mathf.Clamp(choice,0,2);
            bool light=ride==MountainEncounters.Ride.Penguin,duo=ride==MountainEncounters.Ride.Both;
            scale=light?.75f:duo?1.25f:1;
            duration=light?.47f:duo?.66f:.55f;
            visible=light?36:duo?Count:48;
            System.Array.Clear(vertices,0,vertices.Length);
            material.SetFloat("_Crystal",style==1?1:0);
            renderer.enabled=true;
        }

        public void Stop()=>renderer.enabled=false;
        public void Dispose(){Object.Destroy(mesh);Object.Destroy(material);}

        public void Step(float dt,Vector3 centre,Quaternion yaw,Camera camera){
            age+=dt;
            if(age>=duration){Stop();return;}
            root.SetPositionAndRotation(centre,yaw);
            Vector3 right=root.InverseTransformDirection(camera.transform.right);
            Vector3 up=root.InverseTransformDirection(camera.transform.up);
            float t=age/duration,spread=1-(1-t)*(1-t);
            for(int i=0;i<visible;i++){
                Vector3 r=variation[i],at,width,height;
                float angle=2*Mathf.PI*(i+r.x*.35f)/visible;
                Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Color color;
                if(style==1){
                    // A low horizontal crystal wreath with a second row of upright splinters.
                    int pairs=visible/2;
                    angle=2*Mathf.PI*(i/2)/pairs;
                    radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    at=radial*(.45f+1.32f*spread)+Vector3.up*(.16f+.42f*Mathf.Sin(t*Mathf.PI));
                    if(i%2==0){
                        width=Vector3.Cross(Vector3.up,radial)*(.53f+1.32f*spread)*Mathf.PI/pairs;
                        height=up*.075f;
                    }else{
                        at+=Vector3.up*(.11f+.34f*r.y*spread);
                        width=right*(.045f+.04f*r.x);
                        height=(up+right*(r.z-.5f)*.6f)*(.14f+.16f*r.y);
                    }
                    color=Color.Lerp(new Color(.27f,.78f,.98f),Color.white,r.z);
                }else if(style==2){
                    float side=i%2==0?-1:1;
                    Vector3 fan=new Vector3(side*(.9f+r.x*1.55f),.45f+1.5f*r.y,-.6f+r.z*.85f);
                    at=new Vector3(side*.33f,.08f,0)+fan*spread-Vector3.up*(.76f*t*t);
                    Vector3 ray=(right*side+up*(.20f+r.y*.68f)).normalized;
                    width=ray*(.12f+.29f*r.z)*(1-.40f*t);
                    height=(up*(Vector3.Dot(right,ray))-right*Vector3.Dot(up,ray))*(.07f+.09f*r.y);
                    color=Color.Lerp(new Color(.56f,.82f,.93f),Color.white,r.y);
                }else{
                    at=radial*(.24f+(.52f+1.19f*r.x)*spread)+Vector3.up*((.46f+1.50f*r.y)*spread-.83f*t*t);
                    float size=(.10f+.18f*r.z)*(.80f+spread*.80f);
                    width=right*size;height=up*(size*.86f);
                    color=Color.Lerp(new Color(.61f,.80f,.9f),Color.white,r.z);
                }
                color.a=(1-Mathf.SmoothStep(0,1,(t-.17f)/.83f))*(style==1?.93f:.65f);
                int j=i*4;
                vertices[j]=(at-width-height)*scale;vertices[j+1]=(at+width-height)*scale;
                vertices[j+2]=(at+width+height)*scale;vertices[j+3]=(at-width+height)*scale;
                colors[j]=colors[j+1]=colors[j+2]=colors[j+3]=color;
            }
            mesh.vertices=vertices;mesh.colors32=colors;
        }
    }
}

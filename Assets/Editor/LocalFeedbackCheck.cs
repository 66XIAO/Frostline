using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class LocalFeedbackCheck {
    const string Key="Frostline.FeedbackBuild", Request="Builds/.playtest-and-build", Log="Builds/verify.txt";
    static LocalFeedbackCheck(){EditorApplication.update+=Tick;}
    public static void Batch()=>Queue("build");
    [MenuItem("Frostline/Audit descent")]
    public static void Audit()=>Queue("audit");
    static void Queue(string mode){Directory.CreateDirectory("Builds");File.WriteAllText(Request,mode);}
    static void Note(string s)=>File.AppendAllText(Log,DateTime.Now.ToString("HH:mm:ss")+" "+s+"\n");
    static void Check(bool ok,string title){if(!ok)throw new Exception(title);Note(title);}
    internal static Color32[] Capture(Camera camera,string file,int width=960,int height=540){
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return null;
        var previous=camera.targetTexture;var active=RenderTexture.active;
        var target=RenderTexture.GetTemporary(width,height,24);
        var photo=new Texture2D(width,height,TextureFormat.RGB24,false);
        try{
            camera.targetTexture=target;
            camera.Render();
            RenderTexture.active=target;photo.ReadPixels(new Rect(0,0,width,height),0,0);
            if(file==null)return photo.GetPixels32();
            photo.Apply();
            File.WriteAllBytes(file,photo.EncodeToPNG());
            int min=765,max=0,magenta=0;
            foreach(var pixel in photo.GetPixels32()){
                int light=pixel.r+pixel.g+pixel.b;
                min=Math.Min(min,light);max=Math.Max(max,light);
                if(pixel.r>220 && pixel.g<30 && pixel.b>220)magenta++;
            }
            Check(max-min>45 && magenta<16,$"{file} contrast {max-min}, possible shader-error pixels {magenta}");
            return null;
        }finally{
            camera.targetTexture=previous;RenderTexture.active=active;
            UnityEngine.Object.DestroyImmediate(photo);RenderTexture.ReleaseTemporary(target);
        }
    }
    static void VerifyRiderFrame(Transform animal){
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        const int isolatedLayer=30;
        var nodes=animal.GetComponentsInChildren<Transform>(true);
        var originalLayers=Array.ConvertAll(nodes,node=>node.gameObject.layer);
        var probe=new GameObject("Rider color check").AddComponent<Camera>();probe.enabled=false;
        bool fog=RenderSettings.fog;
        try{
            Bounds bounds=new Bounds(animal.position,Vector3.zero);
            foreach(var skin in animal.GetComponentsInChildren<Renderer>())if(skin.enabled)bounds.Encapsulate(skin.bounds);
            foreach(var node in nodes)node.gameObject.layer=isolatedLayer;
            RenderSettings.fog=false;
            probe.clearFlags=CameraClearFlags.SolidColor;probe.backgroundColor=Color.green;probe.cullingMask=1<<isolatedLayer;
            probe.orthographic=true;probe.orthographicSize=bounds.extents.magnitude;
            Vector3 eye=bounds.center+new Vector3(1,.28f,1)*bounds.size.magnitude;
            probe.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));
            int visible=0,magenta=0;
            foreach(var pixel in Capture(probe,null,128,128)){
                if(pixel.r<32 && pixel.g>220 && pixel.b<32)continue;
                visible++;
                if(pixel.r>180 && pixel.g<75 && pixel.b>170)magenta++;
            }
            if(visible<100 || magenta!=0)throw new Exception($"{animal.name} rendered {visible} model pixels, {magenta} magenta pixels");
        }finally{
            RenderSettings.fog=fog;
            for(int i=0;i<nodes.Length;i++)nodes[i].gameObject.layer=originalLayers[i];
            UnityEngine.Object.Destroy(probe.gameObject);
        }
    }
    static void Tick(){
        if(EditorApplication.isUpdating || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)return;
        try{
            string state=SessionState.GetString(Key,"");
            if(state=="" && File.Exists(Request) && !EditorApplication.isPlayingOrWillChangePlaymode){
                // A background editor can receive a build request before its next focus-based import.
                // Keep the request on disk across the script reload and consume it on the following tick.
                if(!SessionState.GetBool(Key+".refreshed",false)){
                    SessionState.SetBool(Key+".refreshed",true);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return;
                }
                SessionState.EraseBool(Key+".refreshed");
                bool audit=File.ReadAllText(Request).Trim()=="audit";
                File.Delete(Request);Note("Starting checks");CompanionBuildCheck.Run();
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=AndroidBuild.Scene){
                    for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
                        if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                            throw new Exception("Save the open scene before opening Downhill for the trial.");
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(AndroidBuild.Scene);
                }
                SessionState.SetString(Key,audit?"audit":"play");EditorApplication.isPlaying=true;
            }else if((state=="play" || state=="audit") && !EditorApplication.isPlayingOrWillChangePlaymode){
                // A failed script import can cancel the queued play-mode transition.
                SessionState.EraseString(Key);
                if(EditorUtility.scriptCompilationFailed)throw new Exception("Play mode cancelled by script compilation errors.");
                Queue(state=="play"?"build":"audit");
            }else if((state=="play" || state=="audit") && EditorApplication.isPlaying){
                var run=UnityEngine.Object.FindAnyObjectByType<DownhillRun>();if(!run)return;
                const BindingFlags f=BindingFlags.Instance|BindingFlags.NonPublic;
                var type=run.GetType();
                void Set(string n,object v)=>type.GetField(n,f).SetValue(run,v);
                object Get(string n)=>type.GetField(n,f).GetValue(run);
                void Call(string n,params object[] v)=>type.GetMethod(n,f).Invoke(run,v);
                var animals=(MountainEncounters)Get("encounters");
                var course=(AlpineCourse)Get("course");
                var leftPad=(Vector2)type.GetProperty("LeftPad",f).GetValue(run);
                Check(!(bool)type.GetMethod("OrbitArea",f).Invoke(run,new object[]{leftPad+Vector2.right*55}),"Left stick drag starts outside camera input");
                foreach(string cue in new[]{"UiPress","UiRelease","UiSnow"}){
                    TrailCollectionCheck.CheckSound(cue);
                }
                void CheckRiders(MountainEncounters.Ride ride){
                    var place=course.ResortActive?"Chairlift":"Original course";
                    Check(animals.Companion==ride,place+" appearance state: "+ride);
                    for(int i=0;i<2;i++){
                        var animal=animals.AnimalRoot(i);
                        if(!animal.gameObject.activeInHierarchy)throw new Exception($"{animal.name} inactive at {place}/{ride}");
                        CompanionBuildCheck.CheckAppearance(animal,i==1);
                        VerifyRiderFrame(animal);
                    }
                    var rider=(Transform)Get("rider");
                    bool mounted=ride!=MountainEncounters.Ride.None;
                    Check(rider.Find("RaceSkis").gameObject.activeInHierarchy==!mounted && rider.Find("RaceSeatedLegs").gameObject.activeInHierarchy==mounted,"Equipment "+place+"/"+ride);
                    foreach(var m in rider.GetComponentsInChildren<MeshFilter>(true))
                        if(m.name.StartsWith("RacePole"))Check(m.gameObject.activeInHierarchy==!mounted,"Pole "+m.name+" "+ride);
                    Check(animals.Sled.gameObject.activeInHierarchy==(ride==MountainEncounters.Ride.Both),"Sled visibility "+ride);
                    if(ride==MountainEncounters.Ride.Both){
                        var sled=animals.Sled;
                        var driver=sled.InverseTransformPoint(rider.Find("Hips").position);
                        var bird=sled.InverseTransformPoint(animals.AnimalRoot(0).position);
                        var yeti=sled.InverseTransformPoint(animals.AnimalRoot(1).position);
                        Check(driver.z>bird.z+1 && bird.z>yeti.z+1,"Three seats front to back");
                    }
                    var resort=UnityEngine.Object.FindAnyObjectByType<ChairliftMountain>();
                    if(resort && course.ResortActive)typeof(ChairliftMountain).GetMethod("LateUpdate",f).Invoke(resort,null);
                    RideViewCheck.Run((Camera)Get("chase"),course,animals,Check);
                    RideViewCheck.Shadows((Camera)Get("chase"),ride,Check);
                    Capture((Camera)Get("chase"),"Builds/"+Application.version+"-"+(course.ResortActive?"resort":"original")+"-"+ride+".png");
                    Note(place+" "+ride+": companion materials verified");
                }
                if(state=="audit") EngineeringCheck.Measure(run,course,animals,Note);
                course.SetResort(false);float original=course.Ground(0,0);
                Set("testRide",MountainEncounters.Ride.None);Set("testResort",true);
                Call("ApplyTrial",true);
                Check(course.ResortActive && course.markers.Count==0 && course.Ground(course.Center(0),0)>200,"Chairlift mountain loaded");
                CheckRiders(MountainEncounters.Ride.None);
                for(int i=0;i<240;i++)Call("Simulate",SkiPhysics.Step,0f,false,Vector2.zero,false);
                Call("Pose",0f,true);
                var camera=(Camera)Get("chase");
                Check(camera.transform.position.z<(float)Get("z") && Mathf.Abs(camera.transform.position.x-(float)Get("x"))<2,"Chase camera behind skier");
                var mountain=UnityEngine.Object.FindAnyObjectByType<ChairliftMountain>();
                typeof(ChairliftMountain).GetMethod("LateUpdate",f).Invoke(mountain,null);
                Capture(camera,"Builds/Chairlift-trial.png");
                Set("z",ChairliftMountain.RunLength-.01f);
                Call("Simulate",SkiPhysics.Step,0f,false,Vector2.zero,false);
                Check((float)Get("z")<1 && course.ResortActive,"Resort trial loops at the base");
                var rides=new[]{MountainEncounters.Ride.Penguin,MountainEncounters.Ride.Yeti,MountainEncounters.Ride.Both};
                foreach(var ride in rides){Set("testRide",ride);Call("ApplyTrial",true);CheckRiders(ride);}
                Set("testRide",MountainEncounters.Ride.None);Set("testResort",false);Call("ApplyTrial",true);
                Check(!course.ResortActive && course.markers.Count>0 && course.Ground(0,0)==original,"Original course restored");
                CheckRiders(MountainEncounters.Ride.None);
                foreach(var ride in rides){
                    Set("handling",SkiPhysics.Handling.QuickClassic);Set("testRide",ride);Set("testPace",2);
                    Call("ApplyTrial",true);
                    CheckRiders(ride);
                    for(int i=0;i<325;i++){Call("Simulate",SkiPhysics.Step,0f,false,Vector2.zero,false);if(i%4==0)Call("Pose",1f/30,false);}
                    Check(animals.Companion==ride,"Ride "+ride+" actual speed "+Get("speed")+" m/s");
                    if(ride==MountainEncounters.Ride.Yeti){
                        var audio=(AlpineAudio)Get("sound");audio.Mix(true,false,false,false,48,.6f,false,90,0,1,ride);
                        foreach(string n in new[]{"snow","blade"})Check(((AudioSource)typeof(AlpineAudio).GetField(n,f).GetValue(audio)).volume==0,"Solo yeti silent "+n);
                    }
                    Call("Jump",16f);
                    var stick=ride==MountainEncounters.Ride.Both?new Vector2(1,-1):new Vector2(1,1);
                    for(int n=0;n<650 && (bool)Get("airborne");n++){
                        Call("Simulate",SkiPhysics.Step,0f,false,n<4?Vector2.zero:stick,false);
                        if(n%4==0)Call("Pose",1f/30,false);
                    }
                    Check(!(bool)Get("airborne") && (int)Get("score")>0 && ((string)Get("feedback")).StartsWith(ride==MountainEncounters.Ride.Both?"BARREL ROLL":"CORK 360"),"Landed trick "+Get("feedback"));
                }
                SnowDetailCheck.Stream(course,run.transform,Check);
                AuroraCheck.Run(run,course,animals,Check);
                EngineeringCheck.Run(run,course,Check);
                EngineeringCheck.CheckTurnRadii(run,course,animals,Check,Note);
                SnowContactCheck.Run(run,course,animals,Check);
                ResortRaceCheck.Run(run,course,animals,Check);
                FallRecoveryCheck.Run(run,course,animals,Check);
                RiderPostureCheck.Run(run,course,animals,Check);
                SessionState.SetString(Key,state=="audit"?"done":"build");EditorApplication.isPlaying=false;
            }else if(state=="done" && !EditorApplication.isPlayingOrWillChangePlaymode){
                SessionState.EraseString(Key);Note("AUDIT COMPLETE");if(Application.isBatchMode)EditorApplication.Exit(0);
            }else if(state=="build" && !EditorApplication.isPlayingOrWillChangePlaymode){
                SessionState.EraseString(Key);Note("Building Android");Note("APK COMPLETE "+AndroidBuild.BuildVerified());if(Application.isBatchMode)EditorApplication.Exit(0);
            }
        }catch(Exception e){SessionState.EraseString(Key);Note("FAILED "+e);Debug.LogException(e);if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;if(Application.isBatchMode)EditorApplication.Exit(1);}
    }
}

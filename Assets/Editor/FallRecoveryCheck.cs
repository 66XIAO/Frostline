using System;
using System.Reflection;
using UnityEngine;

static class FallRecoveryCheck
{
    public static void Run(DownhillRun run, AlpineCourse course, MountainEncounters animals, Action<bool,string> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(DownhillRun);
        T Get<T>(string n)=>(T)type.GetField(n,flags).GetValue(run);
        void Set(string n,object v)=>type.GetField(n,flags).SetValue(run,v);
        void Call(string n,params object[] args)=>type.GetMethod(n,flags).Invoke(run,args);
        var trial=Get<MountainEncounters.Ride>("testRide");
        var map=Get<bool>("testResort");
        bool hadRecord=PlayerPrefs.HasKey("bestDistance");
        string record=PlayerPrefs.GetString("bestDistance");
        try {
            Set("testRide",MountainEncounters.Ride.Both);Set("testResort",false);Call("ApplyTrial",true);
            // All four events enter the same impact handler as a rock contact during play.
            void Hit(){Set("grace",0f);Call("Stumble","IMPACT  /  RECOVER");Call("Pose",.016f,false);}
            Hit();
            check(!animals.Sled.gameObject.activeSelf && animals.Companion==MountainEncounters.Ride.Yeti &&
                !animals.YetiProne && !Get<bool>("fallen"),"Duo crash removes the sled and penguin only");
            Call("TickRideLoss",.09f);
            var wreck=run.transform.Find("Broken rescue sled");
            check(wreck && wreck.gameObject.activeInHierarchy && wreck.childCount>=8,"Visible wreck has separate runners, benches and hull sections");
            long indices=0,vertices=0;
            foreach(var part in wreck.GetComponentsInChildren<MeshFilter>()){
                indices+=part.sharedMesh.GetIndexCount(0);
                vertices+=part.sharedMesh.vertexCount;
            }
            var whole=animals.Sled.GetComponent<MeshFilter>().sharedMesh;
            check(indices==whole.GetIndexCount(0) && vertices<indices/2,
                $"Wreck retains {indices/3} triangles with {vertices} indexed vertices");
            Call("Stumble","IMPACT  /  RECOVER");
            check(!animals.YetiProne,"One contact cannot consume the next protection");
            Hit();
            check(animals.YetiProne && !Get<bool>("fallen"),"Yeti catches first solo fall and slides prone");
            Hit();
            check(animals.Companion==MountainEncounters.Ride.None && !Get<bool>("fallen"),"Yeti catches second solo fall and leaves");
            Set("grace",0f);Set("trickRotation",Quaternion.Euler(90,0,0));Call("Land",8f);
            check(Get<bool>("fallen"),"An uneven landing with no mount starts a fall");
            float initial=Get<float>("speed"),gap=animals.Gap;
            for(int i=0;i<110;i++) Call("Simulate",SkiPhysics.Step,1f,false,Vector2.one,false);
            check(Get<float>("speed")<initial && gap==110 && animals.Gap==110 && Get<bool>("fallen"),"Fallen trial skier decelerates with avalanche pinned to 110 m");
            Call("Struggle");Call("Struggle");
            check(Get<bool>("fallen") && Get<int>("struggles")==2,"Two presses keep the skier down");
            Call("PauseRun");Call("Struggle");
            check(Get<int>("struggles")==2,"Pause preserves recovery progress");
            Call("ResumeRun");Call("Struggle");
            check(!Get<bool>("fallen") && Get<float>("queuedJump")==0 && Get<float>("grace")>0,"Third press returns to skiing with no queued jump");
            Set("testRide",MountainEncounters.Ride.Penguin);Call("ApplyTrial",true);Hit();
            check(animals.Companion==MountainEncounters.Ride.None && !Get<bool>("fallen"),"Solo penguin catches exactly one fall");
            Hit();Set("practice",false);
            for(int i=0;i<1300 && Get<object>("stage").ToString()=="Skiing";i++)
                Call("Simulate",SkiPhysics.Step,0f,false,Vector2.zero,false);
            check(Get<object>("stage").ToString()=="Rescue" && Get<string>("rescueCause")=="Caught by avalanche",
                "Avalanche can catch a skier who stays down");
        } finally {
            if(hadRecord)PlayerPrefs.SetString("bestDistance",record);else PlayerPrefs.DeleteKey("bestDistance");
            PlayerPrefs.Save();
            Set("testRide",trial);Set("testResort",map);Call("ApplyTrial",true);
        }
    }
}

using System;
using System.Reflection;
using UnityEngine;

static class ResortRaceCheck
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    internal static void Run(DownhillRun run,AlpineCourse course,MountainEncounters animals,Action<bool,string> check)
    {
        var type=typeof(DownhillRun);
        T Get<T>(string name)=>(T)type.GetField(name,Private).GetValue(run);
        void Set(string name,object value)=>type.GetField(name,Private).SetValue(run,value);
        void Call(string name,params object[] args)=>type.GetMethod(name,Private).Invoke(run,args);
        SkiPhysics.Handling CurrentHandling()=>(SkiPhysics.Handling)type.GetProperty("CurrentHandling",Private).GetValue(run);
        long Distance()=>(long)type.GetProperty("Distance",Private).GetValue(run);

        string[] integerKeys={"lodgeResort","riderLeanDegrees","riderMobilityPercent","mountVfxStyle","mountSoundStyle","trickStyle","trickSoundStyle"};
        int[] originalInts=Array.ConvertAll(integerKeys,key=>PlayerPrefs.GetInt(key));
        bool[] hadInts=Array.ConvertAll(integerKeys,PlayerPrefs.HasKey);
        string[] recordKeys={"bestDistance","bestResortDistance"};
        string[] originalRecords=Array.ConvertAll(recordKeys,key=>PlayerPrefs.GetString(key));
        bool[] hadRecords=Array.ConvertAll(recordKeys,PlayerPrefs.HasKey);
        string[] trialFields={"testRide","testResort","testPace","handling"};
        object[] originalTrial=Array.ConvertAll(trialFields,name=>Get<object>(name));

        try{
            PlayerPrefs.SetString("bestDistance","601");
            PlayerPrefs.SetString("bestResortDistance","515");
            int[] settings={0,13,73,2,1,0,2};
            for(int i=0;i<integerKeys.Length;i++)PlayerPrefs.SetInt(integerKeys[i],settings[i]);
            Call("LoadRideSettings");
            check(Get<float>("poseLean")==13 && Mathf.Abs(Get<float>("poseMobility")-.73f)<.0001f &&
                Get<int>("mountVfxStyle")==2 && Get<int>("mountSoundStyle")==1 &&
                Get<int>("trickStyle")==0 && Get<int>("trickSoundStyle")==2,"Pose, mount and trick choices reload independently");

            Set("testRide",MountainEncounters.Ride.Both);Set("testResort",false);
            Set("testPace",3);Set("handling",SkiPhysics.Handling.Drift);
            Call("ApplyTrial",true);
            Set("score",890);Set("z",980f);Call("PauseRun");
            check(Get<bool>("practice") && CurrentHandling()==SkiPhysics.Handling.Drift &&
                PlayerPrefs.GetString("bestDistance")=="601","Trial handling and trial distance stay local");
            Call("ReturnToLodge");
            Call("SelectMountain",true);
            check(course.ResortActive && Get<long>("bestDistance")==515 && PlayerPrefs.GetInt("lodgeResort")==1,
                "Lodge selects Chairlift and its own record");
            Call("Launch");Call("AnimateLaunch",1.4f);
            check(Get<object>("stage").ToString()=="Skiing" && !Get<bool>("practice") &&
                CurrentHandling()==SkiPhysics.Handling.QuickClassic && animals.Companion==MountainEncounters.Ride.None &&
                Get<int>("score")==0 && Distance()==0,"Formal descent clears the trial mount, handling and score");
            Set("grace",0f);Call("Stumble","IMPACT  /  RECOVER");
            check(Get<bool>("fallen"),"A formal unmounted skier falls on impact after leaving trials");
            Call("Struggle");Call("Struggle");Call("Struggle");
            check(!Get<bool>("fallen"),"Three struggles bring the skier back up");
            Vector3 lodge=course.At(33,815);
            check(course.HitSolid(lodge,lodge,.38f) && !course.HitSolid(lodge+Vector3.up*20,lodge+Vector3.up*20,.38f),
                "The valley lodge has a solid footprint and can be cleared above its roof");
            Vector3 villagePass=course.At(course.Center(815),815);
            check(!course.HitSolid(villagePass,villagePass,.85f),"The base village has a clear downhill passage");
            float blockedX=lodge.x,blockedZ=lodge.z;
            course.ClearSolid(ref blockedX,ref blockedZ,.38f);
            Vector3 cleared=course.At(blockedX,blockedZ);
            check(!course.HitSolid(cleared,cleared,.38f) && Mathf.Abs(blockedX-course.Center(blockedZ))<=12.2f,
                "Recovery places the skier on clear snow within the village trail");
            foreach(float seam in new[]{800f,1000f,1100f}){
                Vector3 before=course.At(course.Center(seam-.03f),seam-.03f);
                Vector3 after=course.At(course.Center(seam+.03f),seam+.03f);
                check((after-before).magnitude<.2f,"Snow and lane continue at "+seam+" m");
            }

            // Pick up both normal runners so each receives its finite gameplay lifetime.
            for(int i=0;i<2;i++){
                animals.Present(0,0,course.Center(0),0,0,false);
                Vector3 at=animals.AnimalRoot(i).position;
                animals.Present(0,at.z,at.x,0,0,true);
            }
            check(animals.Companion==MountainEncounters.Ride.Both && CurrentHandling()==SkiPhysics.Handling.QuickClassic,
                "Formal pickups produce the duo with normal handling");
            animals.Advance(17.9f,13.6f,ChairliftMountain.RunLength-1);
            float originalGap=animals.Gap;
            const float dt=SkiPhysics.Step;
            const float z=ChairliftMountain.RunLength-.05f;
            float x=course.Center(z)+3.2f;
            var velocity=new Vector2(1.5f,21);
            Set("checkpoint",800L);Set("z",z);Set("x",x);Set("velocity",velocity);Set("speed",velocity.magnitude);
            Set("score",517);Set("heading",23f);Set("time",17.9f);
            Call("Jump",10f);
            Set("h",2.8f);
            Call("AnimateTrick",.19f,Vector2.right,false);
            var orbit=Get<RiderChase>("orbit");orbit.Begin(Vector2.zero);orbit.Move(new Vector2(80,10),600);
            Call("Pose",0f,true);
            Camera camera=Get<Camera>("chase");
            Vector3 eye=camera.transform.position;Quaternion rotation=camera.transform.rotation;
            var wake=Get<SnowWake>("wake");
            var particles=(Vector3[])typeof(SnowWake).GetField("particles",Private).GetValue(wake);
            var life=(float[])typeof(SnowWake).GetField("life",Private).GetValue(wake);
            int flake=Array.FindIndex(life,l=>l>0);
            Vector3 powder=particles[flake];
            float vy=Get<float>("vy");
            float nextZ=z+velocity.y*dt,nextX=x+velocity.x*dt;
            float nextH=2.8f+(vy-.5f*SkiPhysics.Gravity*dt)*dt-(course.Ground(nextX,nextZ)-course.Ground(x,z));
            float nextLane=nextX-course.Center(nextZ);
            Call("Simulate",dt,0f,false,Vector2.zero,false);
            float localZ=Get<float>("z");
            check(Get<long>("origin")==ChairliftMountain.RunLength && localZ>=0 && localZ<1 && Distance()==ChairliftMountain.RunLength &&
                Mathf.Abs(Get<float>("x")-course.Center(localZ)-nextLane)<.005f,"Lap keeps total mileage and the skier's lane");
            check(Get<Vector2>("velocity")==velocity && Get<float>("heading")==23 &&
                Mathf.Abs(Get<float>("speed")-velocity.magnitude)<.0001f &&
                Get<bool>("airborne") && Mathf.Abs(Get<float>("h")-nextH)<.002f &&
                Mathf.Abs(Get<float>("vy")-(vy-SkiPhysics.Gravity*dt))<.002f,"The linked slope preserves velocity, heading and airborne clearance");
            check(Get<bool>("stunt") && Mathf.Abs(Get<float>("turnTime")-(.19f+dt))<.0001f &&
                Get<string>("activeTrick")=="SPIN 360" && Get<int>("score")==517,
                "An in-progress spin and score survive the lap");
            float expectedGap=originalGap+(velocity.y-MountainEncounters.Pursuit(17.9f+dt)-Mathf.Max(0,originalGap-72)*.06f)*dt;
            Call("Pose",dt,false);
            check(Mathf.Abs(animals.Gap-expectedGap)<.005f && animals.Companion==MountainEncounters.Ride.Both &&
                orbit.Held && Vector3.Distance(camera.transform.position+ChairliftMountain.SectionStep,eye)<.7f &&
                Quaternion.Angle(rotation,camera.transform.rotation)<4,"Pursuit, both mounts and the held camera orbit continue through rebasing");
            check(life[flake]>0 && Vector3.Distance(particles[flake]+ChairliftMountain.SectionStep,powder)<.002f,
                "Powder already in flight retains its world-space continuity");
            orbit.End();
            animals.Advance(.15f,21,ChairliftMountain.RunLength);
            check(animals.Companion==MountainEncounters.Ride.Yeti,"Penguin expires on the original timer after crossing");
            animals.Advance(3.2f,21,ChairliftMountain.RunLength);
            check(animals.Companion==MountainEncounters.Ride.None,"Yeti expires independently after crossing");

            Call("PauseRun");
            check(PlayerPrefs.GetString("bestResortDistance")==ChairliftMountain.RunLength.ToString() && PlayerPrefs.GetString("bestDistance")=="601",
                "Chairlift record updates without overwriting the legacy original record");
            Call("ReturnToLodge");Call("SelectMountain",false);Call("Launch");Call("AnimateLaunch",1.4f);
            check(!course.ResortActive && Get<long>("bestDistance")==601,"Original route restores its legacy record");
            Set("z",902f);Call("PauseRun");
            check(PlayerPrefs.GetString("bestDistance")=="902" && PlayerPrefs.GetString("bestResortDistance")==ChairliftMountain.RunLength.ToString(),
                "Original record updates independently of Chairlift");
        }finally{
            for(int i=0;i<integerKeys.Length;i++){
                if(hadInts[i])PlayerPrefs.SetInt(integerKeys[i],originalInts[i]);else PlayerPrefs.DeleteKey(integerKeys[i]);
            }
            for(int i=0;i<recordKeys.Length;i++){
                if(hadRecords[i])PlayerPrefs.SetString(recordKeys[i],originalRecords[i]);else PlayerPrefs.DeleteKey(recordKeys[i]);
            }
            for(int i=0;i<trialFields.Length;i++)Set(trialFields[i],originalTrial[i]);
            PlayerPrefs.Save();Call("LoadRideSettings");Call("ReturnToLodge");
        }
    }
}

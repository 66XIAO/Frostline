using System;
using System.Reflection;
using UnityEngine;

static class AuroraCheck
{
    internal static void Run(DownhillRun run,AlpineCourse course,MountainEncounters animals,Action<bool,string> check) {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var type=typeof(DownhillRun);
        T Get<T>(string field)=>(T)type.GetField(field,flags).GetValue(run);
        void Set(string field,object value)=>type.GetField(field,flags).SetValue(run,value);
        void Call(string name,params object[] args)=>type.GetMethod(name,flags).Invoke(run,args);
        var line=Get<AuroraLine>("aurora");
        check(AuroraLine.Contact(false,1.32f,0) && !AuroraLine.Contact(false,1.33f,0) &&
              !AuroraLine.Contact(true,0,1) && AuroraLine.Contact(true,0,1.05f) &&
              !AuroraLine.Contact(true,0,4.81f),"Crystal radius and jump window");
        foreach(bool resort in new[]{false,true}) {
            course.SetResort(resort);
            int length=resort?ChairliftMountain.RunLength:AlpineCourse.Cycle;
            long origin=(long)length*1000003;
            long index=(origin-AuroraLine.First+AuroraLine.Spacing-1)/AuroraLine.Spacing;
            float z=AuroraLine.First+index*AuroraLine.Spacing-origin;
            course.Stream(origin,0);
            line.Reset(origin);
            float x=course.Center(z)+AuroraLine.Lane(index),height=AuroraLine.High(index)?2:0;
            var before=new Vector3(x-4,height,z-3);
            var after=new Vector3(x+4,height,z+3);
            int award=AuroraLine.High(index)?2:1;
            check(line.Cross(origin,before,after,true)==award && line.Cross(origin,before,after,true)==0,
                  "One swept pickup at long distance, resort="+resort);
            line.Reset(origin);
            check(line.Cross(origin,before,after,false)==0 && line.Cross(origin,before,after,true)==0,
                  "No fallen pickup or replay, resort="+resort);
            line.Reset(origin+(long)z);
            check(line.Cross(origin,before,after,true)==0,"Checkpoint excludes a previous pickup");
        }
        Call("ReturnToLodge");
        Call("Launch");Call("AnimateLaunch",1.4f);
        float gap=animals.Gap;
        Call("Reward",75,1,"CRYSTAL");Call("Reward",150,2,"SKY CRYSTAL");
        check(line.Active && line.Charge==0 && animals.Gap==gap+12 && Get<int>("score")==225,
            "Three charges rescue twelve metres and start a bonus");
        Call("PauseRun");
        check(line.Remaining==AuroraLine.Duration,"Pause does not spend the bonus");
        Call("ResumeRun");Call("Reward",100,1,"BULLSEYE");
        check(Get<int>("score")==425 && line.Charge==0,"No recursive charging while doubling");
        line.Tick(AuroraLine.Duration);
        check(!line.Active && line.Multiplier==1,"Bonus ends at the time limit");
        line.Earn(3);
        Set("grace",0f);Call("Stumble","IMPACT  /  RECOVER");
        check(!line.Active && line.Charge==0,"A crash clears the line");
        Set("fallen",true);Call("OnGateContact",false);
        check(Get<int>("score")==425,"Sliding through a gate after a fall earns no points");
        Call("Respawn");
        check(!line.Active && Get<int>("score")==0,"Restart clears unbanked rewards");
        Call("ReturnToLodge");
    }
}

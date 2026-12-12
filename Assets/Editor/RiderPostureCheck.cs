using System;
using System.Reflection;
using UnityEngine;

static class RiderPostureCheck
{
    // Independently intersect the rendered dorsal skin after Unity has applied
    // the clip and procedural joints. The runtime queries its imported section.
    static float SkinHeight(Transform animal,Vector3 seat,Mesh baked){
        float highest=float.NegativeInfinity;
        void Intersect(Transform transform, Mesh mesh) {
            var vertices=mesh.vertices;var tris=mesh.triangles;
            var matrix=animal.worldToLocalMatrix*transform.localToWorldMatrix;
            for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
            for(int i=0;i<tris.Length;i+=3){
                var a=vertices[tris[i]];var ab=vertices[tris[i+1]]-a;var ac=vertices[tris[i+2]]-a;var d=seat-a;
                float det=ab.x*ac.z-ac.x*ab.z;
                if(Mathf.Abs(det)<.0000001f)continue;
                float u=(d.x*ac.z-ac.x*d.z)/det,v=(ab.x*d.z-d.x*ab.z)/det;
                if(u>=-.0001f && v>=-.0001f && u+v<=1.0001f)highest=Mathf.Max(highest,a.y+u*ab.y+v*ac.y);
            }
        }
        foreach(var skin in animal.GetComponentsInChildren<SkinnedMeshRenderer>()){
            if(!skin.enabled || skin.name.StartsWith("Acc_") || skin.name.StartsWith("Prop_"))continue;
            skin.BakeMesh(baked);
            Intersect(skin.transform,baked);
        }
        foreach(var part in animal.GetComponentsInChildren<MeshFilter>())
            if(part.name=="BearBody" || part.name=="TrailBirdBody")Intersect(part.transform,part.sharedMesh);
        return highest;
    }

    internal static void Run(DownhillRun run,AlpineCourse course,MountainEncounters animals,Action<bool,string> check){
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var type=typeof(DownhillRun);
        void Set(string n,object v)=>type.GetField(n,flags).SetValue(run,v);
        object Get(string n)=>type.GetField(n,flags).GetValue(run);
        void Pose(float dt)=>type.GetMethod("Pose",flags).Invoke(run,new object[]{dt,true});
        void Trial(MountainEncounters.Ride ride){
            Set("testRide",ride);Set("testResort",false);
            type.GetMethod("ApplyTrial",flags).Invoke(run,new object[]{true});
        }
        var skier=(Transform)Get("rider");var pelvis=skier.Find("Hips");var baked=new Mesh();
        try{
            foreach(var ride in new[]{MountainEncounters.Ride.Penguin,MountainEncounters.Ride.Yeti}){
                Trial(ride);
                Transform animal=animals.AnimalRoot(ride==MountainEncounters.Ride.Yeti?1:0);
                foreach(bool flight in new[]{false,true}){
                    Set("airborne",flight);Set("h",flight?2f:0f);Set("vy",flight?2f:0f);
                    foreach(float time in new[]{.09f,.27f,.53f}){
                        Set("airTime",time);
                        for(int k=0;k<10;k++){
                            animals.Advance(.02f,26,0);Pose(.02f);
                        }
                        var p=animal.InverseTransformPoint(pelvis.position);
                        float gap=p.y-SkinHeight(animal,p,baked);
                        check(gap>=.075f && gap<=.22f,$"Mounted pelvis {ride}, flight={flight}, t={time}: skin distance {gap:F3} m");
                    }
                }
            }
        }finally{UnityEngine.Object.DestroyImmediate(baked);}
        if(!AnimalRig.LegacyPacks){
            Trial(MountainEncounters.Ride.Both);Pose(1f);
            for(int i=0;i<2;i++) {
                var rider=animals.AnimalRoot(i);
                var head=rider.Find("Downhill alignment").Find(i==0?"TrailBirdBody":"BearBody")
                    .Find(i==0?"TrailBirdHead":"BearHead");
                check(Vector3.Dot(head.forward,rider.forward)>.95f,"Passenger faces downhill on the sled, "+rider.name);
            }
        }
        Trial(MountainEncounters.Ride.None);
        Vector2 Glide(float tuck,bool brake=false) => SkiPhysics.Slide(Vector2.up*21,30,.7f,.24f,brake,false,
            SkiPhysics.Step,streamline:tuck);
        check(Glide(1).magnitude>Glide(0).magnitude && Glide(1).x<Glide(0).x &&
            (Glide(1,true)-Glide(0,true)).sqrMagnitude<1e-9f,"Tuck trades grip for speed and brake cancels it");
        void Invoke(string method,params object[] args)=>type.GetMethod(method,flags).Invoke(run,args);
        Invoke("Jump",13f);
        Invoke("EndFlick",Vector2.one,false);
        check((Vector2)Get("pendingFlick")==Vector2.zero,"Cancelled touch queues no trick");
        Invoke("EndFlick",Vector2.one,true);
        Invoke("AnimateTrick",SkiPhysics.Step,Vector2.zero,false);
        check((bool)Get("stunt") && (string)Get("activeTrick")=="CORK 360" &&
              (Vector2)Get("pendingFlick")==Vector2.zero,"Short release survives a frame without a physics tick");
        Invoke("EndFlick",Vector2.one,true);
        check((Vector2)Get("pendingFlick")==Vector2.zero,"A held trick cannot queue another on release");
        Trial(MountainEncounters.Ride.None);
        var gaze=pelvis.Find("Gaze");
        var left=skier.Find("Ankle L");var right=skier.Find("Ankle R");
        var oldMobility=(float)Get("poseMobility");
        try {
            Set("poseMobility",1f);Set("steer",-1f);Pose(1f);
            var look=gaze.localRotation;
            var start=pelvis.localPosition;
            float drift=0;
            Set("steer",1f);
            for(int i=0;i<60;i++){
                Pose(1f/120);
                drift=Mathf.Max(drift,Vector3.Distance(left.localPosition,new Vector3(-.22f,.27f,0)));
                drift=Mathf.Max(drift,Vector3.Distance(right.localPosition,new Vector3(.22f,.27f,0)));
            }
            float yaw=Quaternion.Angle(look,gaze.localRotation);
            float shift=pelvis.localPosition.x-start.x;
            check(yaw>40 && shift>.24f && drift<.002f,
                $"Edge reversal: gaze {yaw:F1}°, pelvis {shift:F3} m, boot drift {drift:F4} m");
            Set("steer",0f);Pose(1f);
            float height=pelvis.localPosition.y;
            Set("streamline",1f);Pose(1f);
            check(height-pelvis.localPosition.y>.12f,"Tuck compresses legs without moving bindings");
        } finally {
            Set("poseMobility",oldMobility);Set("streamline",0f);
            Trial(MountainEncounters.Ride.None);
        }
        Set("poleStrength",1f);Set("polePhase",.18f);Pose(.02f);
        var shaft=skier.Find("RacePoleL joint");var tip=shaft.Find("Pole tip L");
        Set("polePhase",.23f);Pose(.02f);
        var anchor=tip.position;
        check(Mathf.Abs(anchor.y-course.SnowHeight(anchor.x,anchor.z))<.015f,"Pole tip reaches rendered snow on plant");
        var before=skier.InverseTransformPoint(shaft.position);
        Set("z",(float)Get("z")+.24f);Set("polePhase",.42f);Pose(.02f);
        float tipDrift=Vector3.Distance(anchor,tip.position);
        float handStroke=Vector3.Distance(before,skier.InverseTransformPoint(shaft.position));
        check(tipDrift<.018f && handStroke>.07f,
            $"Pole push: planted tip drift {tipDrift:F3} m, grip stroke relative to skier {handStroke:F3} m");
        Set("polePhase",.76f);Pose(.02f);
        var released=tip.position;
        check(released.y-course.SnowHeight(released.x,released.z)>.025f,"Pole clears snow during arm recovery");
        Trial(MountainEncounters.Ride.None);
    }
}

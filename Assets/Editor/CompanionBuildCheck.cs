using System;
using UnityEditor;
using UnityEngine;

public static class CompanionBuildCheck
{
    [MenuItem("Frostline/Check companions and weather assets")]
    public static void Run()
    {
        TrailCollectionCheck.Run();
        SnowDetailCheck.Geometry();
        if(Resources.Load<Shader>("WeatherSky")==null)
            throw new Exception("Missing WeatherSky shader");
        GameObject root=new GameObject("Temporary companion verification");
        var material=new Material(Resources.Load<Shader>("SnowColor"));
        MountainEncounters encounters=null;
        try {
            var course=new AlpineCourse(material,root.transform);
            encounters=new MountainEncounters(material,root.transform,course);
            encounters.Reset();
            encounters.Present(0,38,course.Center(38)+1.4f,0,0,true);
            Expect(encounters.Has(MountainEncounters.Ride.Penguin) && encounters.SpeedBonus==6,"Penguin pickup");
            encounters.Present(0,115,course.Center(115)-2.8f,0,0,true);
            Expect(encounters.Companion==MountainEncounters.Ride.Both && encounters.SpeedBonus==14,"Dual pickup");
            var pivot=new GameObject("Rotation pivot").transform;pivot.SetParent(root.transform,false);
            pivot.position=new Vector3(0,10,0);
            var bird=root.transform.Find("Emperor penguin");
            var yeti=root.transform.Find("Frostback yeti");
            CheckAppearance(bird,false);
            CheckAppearance(yeti,true);
            CheckLocomotion(bird,"slate-orange","Flap");
            CheckLocomotion(yeti,"yeti","Jump");
            encounters.SampleMounted(true,0);
            encounters.MountPose(pivot,.87f,encounters.Seat);
            Vector3 arm=bird.position-pivot.position;
            Vector3 relative=yeti.position-bird.position;
            pivot.rotation=Quaternion.Euler(130,42,23);
            encounters.MountPose(pivot,.87f,encounters.Seat);
            Expect(Vector3.Distance(bird.position-pivot.position,pivot.rotation*arm)<.001f,"Penguin rotation");
            Expect(Vector3.Distance(yeti.position-bird.position,pivot.rotation*relative)<.001f,"Stacked rotation");
            encounters.AbsorbHit(115);
            Expect(encounters.Companion==MountainEncounters.Ride.Yeti && !encounters.YetiProne,"Penguin leaves broken sled first");
            encounters.AbsorbHit(117);
            Expect(encounters.Companion==MountainEncounters.Ride.Yeti && encounters.YetiProne,"First solo impact puts yeti on its belly");
            encounters.Advance(22,20,350);
            Expect(encounters.Companion==MountainEncounters.Ride.None,"Independent expiry");
            encounters.Reset();
            encounters.Present(0,115,course.Center(115)-2.8f,0,0,true);
            Expect(encounters.SpeedBonus==8,"Solo yeti boost");
            CheckGates(root.transform,material,encounters,pivot,course);
            CheckStormCycle();
            CheckAlpineAssets();
            CheckTrials(encounters);
            CheckWhiteoutAndDrops(course);
            encounters.Reset();encounters.Present(0,0,0,0,0,false);
            float before=bird.position.z;
            encounters.Advance(1,17,17);encounters.Present(0,17,0,0,0,false);
            Expect(bird.position.z>before+5,"Penguin flees downhill");
            Expect(MountainEncounters.Pursuit(150)>24 && MountainEncounters.SpawnLead(1,150)<60,"Late pursuit and respawn");
            float crest=course.Ground(course.Center(215.99f),215.99f);
            Expect(crest-course.Ground(course.Center(240),240)>24,"Cornice relief");
            for(int i=-80;i<400;i+=7){
                float x=course.Center(i);
                Expect(Mathf.Abs(course.Ground(x,i)-course.Ground(x,i+AlpineCourse.Cycle)-AlpineCourse.MeanGrade*AlpineCourse.Cycle)<.005f,"Origin shift");
            }
            Font font=Resources.Load<Font>("MountainType");
            Expect(font!=null && font.HasCharacter('雪') && font.HasCharacter('A'),"Chinese and Latin glyphs");
            Debug.Log($"Frostline {Application.version}: companion, gate clearance and weather checks passed.");
        } finally {
            encounters?.Dispose();
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                if(f.sharedMesh!=null && !EditorUtility.IsPersistent(f.sharedMesh))UnityEngine.Object.DestroyImmediate(f.sharedMesh);
            UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);
        }
    }
    internal static void CheckAppearance(Transform animal,bool yeti)
    {
        if(!AnimalRig.LegacyPacks || !Resources.Load<GameObject>(yeti?"Riders/yeti":"Riders/slate-orange")){
            var parts=animal.GetComponentsInChildren<MeshFilter>(true);
            Expect(parts.Length==(yeti?6:4),animal.name+" articulated parts");
            foreach(var part in parts) {
                var r=part.GetComponent<MeshRenderer>();
                var mesh=part.sharedMesh;
                Expect(r && r.enabled && r.sharedMaterial && mesh && mesh.colors32.Length==mesh.vertexCount,
                    animal.name+" painted mesh "+part.name);
            }
            return;
        }
        var shader=Resources.Load<Shader>("Rider");
        var coat=Resources.Load<Texture2D>("Riders/T_Yeti_BaseColor");
        bool foundPalette=false;
        var block=new MaterialPropertyBlock();
        foreach(var skin in animal.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(!skin.enabled)continue;
            var materials=skin.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                var material=materials[i];
                Expect(shader && material && material.shader==shader,$"{animal.name}/{skin.name}/{material?.name}: missing Rider shader binding");
                if(!yeti && material.name=="team"){
                    Color color=material.color;
                    Expect(Mathf.Abs(color.r-1)<.002f && Mathf.Abs(color.g-.25415f)<.002f && Mathf.Abs(color.b-.03190f)<.002f,"Penguin orange palette");
                    foundPalette=true;
                }else if(yeti && (material.name=="Fur" || material.name=="Skin")){
                    skin.GetPropertyBlock(block,i);
                    Expect(coat && block.GetTexture("_MainTex")==coat && material.color==Color.white,"Yeti original coat texture and tint");
                    foundPalette=true;
                }
            }
        }
        Expect(foundPalette,animal.name+" original visible material");
    }

    static void CheckLocomotion(Transform root,string modelName,string action)
    {
        if(!AnimalRig.LegacyPacks || !Resources.Load<GameObject>("Riders/"+modelName)){
            var rig=new AnimalRig(modelName=="yeti",root,root.GetComponentInChildren<MeshRenderer>().sharedMaterial);
            try {
                var limb=rig.PawPosition(0);
                rig.Animate(.1f,false,true,0,15);
                var tip=rig.PawPosition(0);
                var parts=rig.Root.GetComponentsInChildren<MeshFilter>();
                Expect((tip-limb).sqrMagnitude>.00001f ||
                    Quaternion.Angle(parts[2].transform.localRotation,Quaternion.identity)>10,"Procedural "+action);
            } finally { UnityEngine.Object.DestroyImmediate(rig.Root.gameObject); }
            return;
        }
        var model=root.GetComponentInChildren<Animation>(true).gameObject;
        var clip=Array.Find(Resources.LoadAll<AnimationClip>("Riders/"+modelName),item=>item.name==action);
        var bones=model.GetComponentsInChildren<SkinnedMeshRenderer>(true)[0].bones;
        clip.SampleAnimation(model,0);
        var initial=Array.ConvertAll(bones,b=>b.localRotation);
        clip.SampleAnimation(model,clip.length*.35f);
        for(int i=0;i<bones.Length;i++)
            if(Quaternion.Angle(initial[i],bones[i].localRotation)>1f)return;
        throw new Exception("No animated bone rotation for "+action);
    }
    static void CheckGates(Transform root,Material material,MountainEncounters animals,Transform pivot,AlpineCourse course)
    {
        var skier=AlpineArt.Skier(material,pivot);skier.localPosition=Vector3.down*.87f;
        var contact=new GateContact(skier,animals);
        var marker=new AlpineCourse.Marker{kind=AlpineCourse.Feature.Gate,width=AlpineCourse.GateHalfWidth};
        var markers=new System.Collections.Generic.List<AlpineCourse.Marker>{marker};
        Renderer Pole(float across){
            var go=AlpineModels.Place("RedGateNear",material,root,Vector3.right*across);
            go.localRotation=Quaternion.Euler(0,across<0?180:0,0);
            return go.GetComponent<Renderer>();
        }
        marker.leftPole=Pole(-marker.width);marker.rightPole=Pole(marker.width);
        foreach(MountainEncounters.Ride ride in Enum.GetValues(typeof(MountainEncounters.Ride))){
            animals.Reset();
            if((ride & MountainEncounters.Ride.Penguin)!=0)
                animals.Present(0,38,course.Center(38)+1.4f,0,0,true);
            if((ride & MountainEncounters.Ride.Yeti)!=0)
                animals.Present(0,115,course.Center(115)-2.8f,0,0,true);
            foreach(float across in new[]{0f,-marker.width,marker.width}){
                contact.Reset();marker.used=false;marker.RestoreGate();
                int passes=0,hits=0;
                void Sample(float oldZ,float z){
                    pivot.position=new Vector3(across,animals.Saddle+.945f,z);
                    pivot.rotation=Quaternion.Euler(10,12,0);
                    animals.SampleMounted(false,0);
                    animals.MountPose(pivot,.87f,animals.Seat);
                    contact.Update(markers,ride,across,oldZ,across,z,false,hit=>{if(hit)hits++;else passes++;});
                }
                Sample(-8,-7);Sample(-7,7);Sample(7,8);
                Expect(across==0?passes==1 && hits==0:passes==0 && hits==1,"Gate sweep "+ride+" / "+across);
            }
        }
        var pole=marker.leftPole.bounds;
        var above=new Bounds(pole.center+Vector3.up*9,Vector3.one);
        Expect(!GateContact.SweptOverlap(above,above,pole),"Jump clear over pennant");
          var sled=animals.Sled;
          sled.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,45,0));
          var probe=GameObject.CreatePrimitive(PrimitiveType.Cube);
          try{
              var target=probe.GetComponent<Renderer>();
              marker.leftPole=target;marker.rightPole.enabled=false;
              probe.transform.localScale=new Vector3(.10f,1,.10f);
              void ProbeAt(Vector3 position,bool expectedHit){
                  marker.used=false;target.enabled=true;contact.Reset();
                  probe.transform.position=position;
                  bool hit=false;
                  contact.Update(markers,MountainEncounters.Ride.Both,0,0,0,0,true,impact=>hit|=impact);
                  Expect(hit==expectedHit,"Rotated sled contact at "+position);
              }
              ProbeAt(new Vector3(1.6f,.45f,-1.6f),false);
              ProbeAt(sled.TransformPoint(new Vector3(.59f,.42f,2.12f)),true);
          }finally{UnityEngine.Object.DestroyImmediate(probe);}
    }
    static void CheckAlpineAssets(){
        foreach(string name in new[]{"SnowFir","SnowSpruce","BaseChalet","SummitChalet","CourseBoulder","TrailSign","LiftTower","RedGate","BlueGate","SnowCliff","IceCliff","CourseLog","CourseFence","LiftCabin","Massif","FrozenFalls","IceArch"}){
            var near=AlpineModels.Get(name+"Near"); var far=AlpineModels.Get(name+"Far");
            Expect(near.colors32.Length==near.vertexCount && near.vertexCount>0,"Vertex paint "+name);
            Expect(far.triangles.Length<near.triangles.Length,"Detail reduction "+name);
        }
        foreach(var name in new[]{"Window","Forest","AfterSnow"}){
            var track=Resources.Load<AudioClip>("Audio/"+name);
            if(track)Expect(track.length>120 && track.loadType==AudioClipLoadType.Streaming,"Streamed score "+name);
            else TrailCollectionCheck.CheckSound(name);
        }
        var ensemble=Resources.Load<AudioClip>("Audio/HighPass");
        if(ensemble)Expect(ensemble.channels==2 && ensemble.length>50 && ensemble.loadType==AudioClipLoadType.Streaming,"Ensemble soundtrack");
        else TrailCollectionCheck.CheckSound("HighPass");
        foreach(var name in new[]{"Palm","Push","Lift","HeavyLanding","Lodge","Descent","Carve","Wind","Edge",
            "Avalanche","Paw","UiPress","UiRelease","UiSnow","Landing","Impact","Gate"})
            TrailCollectionCheck.CheckSound(name);
        foreach(var style in new[]{"Natural","Arcade","Cartoon"})
        foreach(var cue in new[]{"Penguin","Yeti","Sled","Rotate","Settle","PenguinExit","YetiExit","SledBreak","Pole"})
            TrailCollectionCheck.CheckSound(style+cue);
        foreach(var name in new[]{"SnowContact","WeatherSky","Rider","SnowColor","MountBurst","CrystalSnow","RideShadowMask"}){
            var shader=Resources.Load<Shader>(name);
            Expect(shader && !ShaderUtil.ShaderHasError(shader),"Shader compilation "+name);
        }
        var skier=AlpineModels.Get("Racer").bounds;
        var pole=AlpineModels.Get("RedGateNear").bounds;
        Expect(skier.max.y>1.6f && skier.max.y<1.85f && skier.size.z>2,"Racer metres and axes");
        Expect(Mathf.Abs(pole.max.y-2.5f)<.02f && pole.max.x>.8f && pole.min.x>-.12f,"Outward pennant");
        foreach(var pair in new[]{("slate-orange","SteerLeft"),("yeti","Jump")}){
            if(!AnimalRig.LegacyPacks || !Resources.Load<GameObject>("Riders/"+pair.Item1))continue;
            var clips=Resources.LoadAll<AnimationClip>("Riders/"+pair.Item1);
            Expect(Array.Exists(clips,c=>c.name==pair.Item2 && c.length>.1f),"Author animation "+pair.Item1);
        }
    }
    static void CheckTrials(MountainEncounters animals){
        float Slip(SkiPhysics.Handling mode){
            var velocity=Vector2.up*17;float yaw=0;
            for(int i=0;i<90;i++){
                yaw=SkiPhysics.BoardHeading(mode,yaw,0,1,velocity.magnitude,SkiPhysics.Step);
                velocity=SkiPhysics.Slide(velocity,yaw,1,.21f,false,false,SkiPhysics.Step,0,mode);
            }
            return yaw-Mathf.Atan2(velocity.x,velocity.y)*Mathf.Rad2Deg;
        }
        Expect(Slip(SkiPhysics.Handling.Drift)>Slip(SkiPhysics.Handling.Carve)+8,"Distinct drift and carve");
        float TurnTime(SkiPhysics.Handling mode){
            float edge=0,yaw=0;var velocity=Vector2.up*18;
            for(int i=1;i<=240;i++){
                edge=Mathf.MoveTowards(edge,1,SkiPhysics.Step*(mode==SkiPhysics.Handling.QuickClassic?10.5f:5.8f));
                yaw=SkiPhysics.BoardHeading(mode,yaw,0,edge,velocity.magnitude,SkiPhysics.Step);
                velocity=SkiPhysics.Slide(velocity,yaw,edge,.21f,false,false,SkiPhysics.Step,0,mode);
                if(Mathf.Atan2(velocity.x,velocity.y)*Mathf.Rad2Deg>=28)return i*SkiPhysics.Step;
            }
            throw new Exception("Turn threshold");
        }
        float original=TurnTime(SkiPhysics.Handling.Classic),quick=TurnTime(SkiPhysics.Handling.QuickClassic);
        Expect(quick<.70f*original,"Quick original shortens turn");
        Debug.Log($"Frostline turn 28 degrees at 18 m/s: classic {original:F3}s, quick {quick:F3}s");
        float Radius(SkiPhysics.Handling mode,float boost){
            bool yeti=boost>6;float yaw=0,edge=0,distance=0,angle=0,dt=SkiPhysics.Step;
            Vector2 velocity=Vector2.up*(18+boost);
            const float goal=25*Mathf.Deg2Rad;
            for(int i=0;i<240;i++){
                edge=Mathf.MoveTowards(edge,1,dt*(mode==SkiPhysics.Handling.QuickClassic?10.5f:5.8f));
                yaw=SkiPhysics.BoardHeading(mode,yaw,0,edge,velocity.magnitude,dt,yeti);
                velocity=SkiPhysics.Slide(velocity.normalized*(velocity.magnitude-boost),yaw,edge,.21f,false,false,dt,0,mode,yeti);
                velocity+=velocity.normalized*boost;
                float next=Mathf.Atan2(velocity.x,velocity.y);
                if(next>=goal)return (distance+velocity.magnitude*dt*(goal-angle)/(next-angle))/goal;
                distance+=velocity.magnitude*dt;angle=next;
            }
            throw new Exception("Could not measure turn radius");
        }
        foreach(float boost in new[]{0f,6f,12.4f,18.4f}){
            float d=Radius(SkiPhysics.Handling.QuickClassic,boost),b=Radius(SkiPhysics.Handling.Carve,boost),c=Radius(SkiPhysics.Handling.Drift,boost);
            Debug.Log($"Frostline 1.9 radius, boost {boost:F1} m/s: D {d:F3}, carve {b:F3}, drift {c:F3} m");
            if(boost<=6)Expect(Mathf.Max(d,b,c)<(boost==0?9.3f:12f),"Tight light-rider turns");
            else{
                Expect(Mathf.Abs(d-(boost<15?24.363f:29.193f))<.02f,"Preserved mounted quick turn");
                Expect(Mathf.Abs(b/d-1)<.05f && Mathf.Abs(c/d-1)<.05f,"Matched mounted arcs");
            }
        }
        animals.Reset();
        animals.SetTestRide(MountainEncounters.Ride.Yeti,0,true);
        animals.SetPace(1.55f);
        animals.Advance(.05f,22,0);animals.SampleMounted(false,0);
        Expect(Mathf.Abs(animals.SpeedBonus-12.4f)<.01f && animals.ContactCount==4,"Four-legged sprint at Fast pace");
        animals.SetPace(1);
        animals.Reset();
    }
    static void CheckWhiteoutAndDrops(AlpineCourse course){
        foreach(float lip in new[]{216f,980f}){
            float before=course.Ground(course.Center(lip-.01f),lip-.01f);
            float after=course.Ground(course.Center(lip),lip);
            Expect(Mathf.Abs(before-after-(lip==216?32:42))<.02f,"Vertical escarpment "+lip);
            foreach(float speed in new[]{5f,18f,41f}){
                float height=before, vy=-.21f*speed,z=lip;
                int count=0;
                while(height>course.Ground(course.Center(z),z) && count++<600){
                    z+=speed*SkiPhysics.Step;
                    height+=(vy-.5f*SkiPhysics.Gravity*SkiPhysics.Step)*SkiPhysics.Step;
                    vy-=SkiPhysics.Gravity*SkiPhysics.Step;
                }
                Expect(count>100 && z-lip<115 && count<600,"Clear landing at "+speed);
            }
        }
        Vector2 heavy=Vector2.up*18,blizzard=heavy;
        for(int i=0;i<2400;i++){
            heavy=SkiPhysics.Slide(heavy,0,0,.21f,false,false,SkiPhysics.Step);
            blizzard=SkiPhysics.Slide(blizzard,0,0,.21f,false,false,SkiPhysics.Step,1);
        }
        Expect(heavy.y-blizzard.y>6,"Whiteout ground speed");
        Debug.Log($"Frostline 1.9.0 reference grade: heavy snow {heavy.y:F2} m/s, blizzard {blizzard.y:F2} m/s.");
    }

    static void CheckStormCycle(){
        Expect(Resources.Load<Shader>("CrystalSnow")!=null,"Procedural crystal shader");
        Expect(MountainWeather.AutoIntensity(0,0)==0,"Clear start");
        float first=MountainWeather.AutoIntensity(720,36);
        float late=MountainWeather.AutoIntensity(1920,180);
        Expect(first>.55f && late>first && late>.95f,"Stronger snow later");
        Expect(MountainWeather.AutoIntensity(1200,90)==0,"Sheltered checkpoint");
        float prev=0;
        for(int d=0;d<2400;d++){
            float next=MountainWeather.AutoIntensity(d,d/18f);
            Expect(Mathf.Abs(next-prev)<.006f,"Continuous weather front");prev=next;
        }
    }
    static void Expect(bool result,string name){if(!result)throw new Exception("Frostline check failed: "+name);}
}

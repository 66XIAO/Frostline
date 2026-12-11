using System;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;

static class EngineeringCheck
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static T Field<T>(object owner, string field) => (T)owner.GetType().GetField(field, Private).GetValue(owner);

    static void Time(string name, int count, Action step, Action<string> note, int warmup = 256)
    {
        for (int i = 0; i < warmup; i++) step();
        var times = new double[5];
        for (int sample = 0; sample < times.Length; sample++)
        {
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < count; i++) step();
            times[sample] = watch.Elapsed.TotalMilliseconds * 1000 / count;
        }
        Array.Sort(times);
        note($"{name}: {times[2]:F3} us/call (median of 5 x {count})");
    }

    internal static void Measure(DownhillRun run, AlpineCourse course, MountainEncounters animals, Action<string> note)
    {
        var gate = Field<GateContact>(run, "gateContact");
        var wake = Field<SnowWake>(run, "wake");
        Action<bool> ignore = _ => {};
        Time("Gate sweep away from flags", 20000, () =>
            gate.Update(course.markers, MountainEncounters.Ride.Both, 0, 0, 0, 0, false, ignore), note);
        var noMarkers = new System.Collections.Generic.List<AlpineCourse.Marker>();
        Time("Gate sweep with no flags", 20000, () =>
            gate.Update(noMarkers, MountainEncounters.Ride.Both, 0, 0, 0, 0, false, ignore), note);
        Time("Unchanged snow contacts", 3000, () => wake.Tick(Vector3.zero, false, 0, 0, 1f / 60, animals), note);
        wake.Reset();
        float z = 0;
        Time("Moving two-ski trace", 3000, () =>
        {
            z += .55f;
            if (z >= 108) z = 0;
            wake.Tick(course.At(course.Center(z), z), true, 0, 0, 1f / 60, animals);
        }, note);
        wake.Reset();
        animals.SetTestRide(MountainEncounters.Ride.Both, 0, false);
        animals.Present(0, 0, 0, 0, 0, false);
        Time("Airborne duo with no powder", 3000, () => wake.Tick(Vector3.zero, false, 0, 0, 1f / 60, animals), note);
        animals.Reset();
        int sector = 0;
        Time("Stream one sector", 12, () =>
        {
            sector = 1 - sector;
            course.Stream(0, sector * 80);
        }, note, warmup: 4);
    }

    internal static void Run(DownhillRun run, AlpineCourse course, Action<bool, string> check)
    {
        var root = new GameObject("Independent course verification");
        var material = new Material(Resources.Load<Shader>("SnowColor"));
        try
        {
            var other = new AlpineCourse(material, root.transform);
            course.SetResort(true);
            check(!other.SetResort(false), "A separate course remains on the original mountain");
            check(course.SetResort(false), "The original course still owns its resort state");
            CheckWake(run, course, check);
            CheckCheckpoint(run, course, check);
            CheckLaunch(run, check);
        }
        finally
        {
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(material);
        }
    }

    static void CheckWake(DownhillRun run, AlpineCourse course, Action<bool, string> check)
    {
        var animals = Field<MountainEncounters>(run, "encounters");
        var wake = Field<SnowWake>(run, "wake");
        var mesh = run.transform.Find("Snow grooves, prints and powder").GetComponent<MeshFilter>().sharedMesh;
        wake.Reset();
        animals.Reset();
        for (int i = 0; i <= 181; i++)
        {
            float z = i * .50f;
            wake.Tick(course.At(course.Center(z), z), true, 0, 0, 1f / 60, animals);
        }
        var vertices = mesh.vertices;
        check(vertices[0].z > 88 && vertices[4].z > 88 && vertices[8].z < 3,
            "Both ski marks wrap without overwriting the next slot");
        wake.Spray(course.At(0, 12), 1, 0);
        wake.Tick(Vector3.zero, false, 0, 0, .02f, animals);
        int firstPowder = mesh.vertexCount - 90 * 4;
        vertices = mesh.vertices;
        int powder = firstPowder;
        while (powder < vertices.Length && vertices[powder] == vertices[powder + 1]) powder += 4;
        check(powder < vertices.Length && mesh.uv2[powder].x == 4, "Powder reaches the rendered mesh");
        wake.Tick(Vector3.zero, false, 0, 0, 1f, animals);
        vertices = mesh.vertices;
        check(vertices[powder] == vertices[powder + 1], "Expired powder no longer has a visible quad");
        wake.Reset();
        check(mesh.vertices[0] == Vector3.zero && mesh.vertices[powder] == Vector3.zero, "World reset clears tracks and powder");
    }

    static void CheckLaunch(DownhillRun run, Action<bool, string> check)
    {
        void Call(string method, params object[] args) => typeof(DownhillRun).GetMethod(method, Private).Invoke(run, args);
        Call("Launch");
        Call("AnimateLaunch", .4f);
        Call("PauseRun");
        Call("ResumeRun");
        check(Field<object>(run, "stage").ToString() == "Launch", "Resuming preserves the unfinished launch animation");
        Call("AnimateLaunch", 1f);
        Call("PauseRun");
        Call("ResumeRun");
        check(Field<object>(run, "stage").ToString() == "Skiing", "Resuming a descent returns to skiing");
    }

    static void CheckCheckpoint(DownhillRun run, AlpineCourse course, Action<bool, string> check)
    {
        void Set(string field, object value) => typeof(DownhillRun).GetField(field, Private).SetValue(run, value);
        void Call(string method, params object[] args) => typeof(DownhillRun).GetMethod(method, Private).Invoke(run, args);
        Set("checkpoint", 2000L);
        Set("checkpointScore", 800);
        Set("checkpointGates", 8);
        Call("Respawn");
        check(Field<float>(run,"z")==2000 && Field<int>(run,"score")==800 && !Field<bool>(run,"fallen"),
            "Checkpoint restores position, score and standing posture");
        float before=AlpineCourse.Cycle-.05f;
        Set("z",before);
        Set("x",course.Center(before));
        course.Stream(0,before);
        Call("Simulate",SkiPhysics.Step,0f,false,Vector2.zero,false);
        float after=Field<float>(run,"z");
        check(Field<long>(run,"origin")==AlpineCourse.Cycle && after>=0 && after<1 && Field<long>(run,"checkpoint")==2400,
            "Endless descent crosses the origin seam and records the checkpoint");
        check(course.markers.Count>0 && course.markers.TrueForAll(marker=>Mathf.Abs(marker.z)<500),
            "Collision markers stay in local coordinates after the seam");
    }

    internal static void CheckTurnRadii(DownhillRun run, AlpineCourse course, MountainEncounters animals,
        Action<bool, string> check, Action<string> note)
    {
        const string key = "trialTurnRadii";
        int migration=PlayerPrefs.GetInt("ridingRadiusVersion",-1);
        bool hadPreference = PlayerPrefs.HasKey(key);
        string previousPreference = PlayerPrefs.GetString(key);
        void Set(string name, object value) => typeof(DownhillRun).GetField(name, Private).SetValue(run, value);
        void Call(string name, params object[] args) => typeof(DownhillRun).GetMethod(name, Private).Invoke(run, args);
        var simulate = (Action<float,float,bool,Vector2,bool>)typeof(DownhillRun).GetMethod("Simulate", Private)
            .CreateDelegate(typeof(Action<float,float,bool,Vector2,bool>), run);
        var radii = Field<int[]>(run, "turnRadii");
        var weather = Field<MountainWeather>(run, "weather");
        var weatherMode = typeof(MountainWeather).GetField("mode", Private);
        int previousWeather = (int)weatherMode.GetValue(weather);

        void Start(MountainEncounters.Ride ride, SkiPhysics.Handling handling)
        {
            Set("testRide", ride);Set("testPace", 2);Set("testResort", true);Set("handling", handling);
            Call("ApplyTrial", true);
            float heading = Mathf.Atan2(course.Center(2)-course.Center(-2),4)*Mathf.Rad2Deg;
            float yaw = heading*Mathf.Deg2Rad, speed = 18+animals.SpeedBonus;
            Set("heading", heading);Set("speed", speed);Set("rideBoost", animals.SpeedBonus);
            Set("velocity", new Vector2(Mathf.Sin(yaw),Mathf.Cos(yaw))*speed);
        }

        float Radius(MountainEncounters.Ride ride, SkiPhysics.Handling handling, int percent)
        {
            Start(ride, handling);
            // Change the active trial in place after establishing the same initial motion.
            Call("SetTurnRadius", (int)ride, percent);
            float startYaw = Field<float>(run, "heading"), travelled = 0, previousAngle = 0;
            var previous = new Vector2(Field<float>(run,"x"),0);
            for (int i=0;i<360;i++){
                simulate(SkiPhysics.Step,1,false,Vector2.zero,false);
                var p = new Vector2(Field<float>(run,"x"),Field<float>(run,"z"));
                var velocity = Field<Vector2>(run,"velocity");
                float step = Vector2.Distance(p,previous);
                float angle = Mathf.DeltaAngle(startYaw,Mathf.Atan2(velocity.x,velocity.y)*Mathf.Rad2Deg);
                if(angle>=25) return (travelled+step*(25-previousAngle)/(angle-previousAngle))/(25*Mathf.Deg2Rad);
                previous=p;previousAngle=angle;travelled+=step;
            }
            throw new Exception($"The trial never turned 25 degrees: {ride}/{handling}/{percent}%");
        }

        try {
            weatherMode.SetValue(weather,1);
            Call("ResetTurnRadii");
            for(int i=0;i<4;i++)Call("SetTurnRadius",i,65+15*i);
            Array.Clear(radii,0,radii.Length);
            Call("LoadTurnRadii");
            check(radii[0]==100 && radii[1]==80 && radii[2]==95 && radii[3]==110,"Four independent radius preferences reload");
            Call("ResetTurnRadii");
            check(!PlayerPrefs.HasKey(key) && radii[0]==112 && radii[1]==100 && radii[2]==100 && radii[3]==100,"Restoring defaults restores 112/100/100/100");
            foreach(MountainEncounters.Ride ride in Enum.GetValues(typeof(MountainEncounters.Ride))) {
                foreach(SkiPhysics.Handling handling in Enum.GetValues(typeof(SkiPhysics.Handling))) {
                    int mid=ride==MountainEncounters.Ride.None?112:100, low=ride==MountainEncounters.Ride.None?100:75, high=ride==MountainEncounters.Ride.None?120:150;
                    float normal=Radius(ride,handling,mid),tight=Radius(ride,handling,low),wide=Radius(ride,handling,high);
                    check(tight<normal && normal<wide,$"Radius {ride}/{handling} {mid}% {normal:F2} m; {low}% {tight:F2} m; {high}% {wide:F2} m");
                    foreach(float scale in new[]{2f,1f,100f/150}) {
                        var top=SkiPhysics.Slide(Vector2.up*27,0,0,.58f,false,false,SkiPhysics.Step,0,handling,(ride&MountainEncounters.Ride.Yeti)!=0,scale);
                        if(Mathf.Abs(top.magnitude-27)>.0001f)throw new Exception($"Speed cap changed: {ride}/{handling}/{scale}");
                    }
                }
                float RunStraight(int percent) {
                    Start(ride,SkiPhysics.Handling.QuickClassic);
                    Call("SetTurnRadius",(int)ride,percent);
                    float peak=0;
                    for(int i=0;i<240;i++){
                        simulate(SkiPhysics.Step,0,false,Vector2.zero,false);
                        peak=Mathf.Max(peak,Field<float>(run,"speed"));
                    }
                    return peak;
                }
                bool skis=ride==MountainEncounters.Ride.None;
                int standard=skis?112:100,minimum=skis?100:50,maximum=skis?120:150;
                float standardSpeed=RunStraight(standard),tightSpeed=RunStraight(minimum),wideSpeed=RunStraight(maximum);
                check(Mathf.Abs(standardSpeed-tightSpeed)<.001f && Mathf.Abs(standardSpeed-wideSpeed)<.001f,
                    $"{ride} unchanged straight-line peak {standardSpeed:F2} m/s at {minimum}%, {standard}% and {maximum}%");
            }
            note("Turn radius measured from travel distance to 25° of movement heading on clear Chairlift snow; entry speed 18 m/s plus Fast mount bonus");
        } finally {
            if(migration<0)PlayerPrefs.DeleteKey("ridingRadiusVersion");else PlayerPrefs.SetInt("ridingRadiusVersion",migration);
            if(hadPreference)PlayerPrefs.SetString(key,previousPreference);else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();Call("LoadTurnRadii");
            weatherMode.SetValue(weather,previousWeather);
        }
    }
}

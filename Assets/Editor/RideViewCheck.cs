using System;
using UnityEngine;
using UnityEngine.Rendering;

static class RideViewCheck
{
    internal static void Run(Camera camera, AlpineCourse course, MountainEncounters animals, Action<bool,string> check)
    {
        var ride = animals.Companion;
        var savedEye = camera.transform.position;
        var savedRotation = camera.transform.rotation;
        float savedFov = camera.fieldOfView;
        var orbit = new RiderChase();
        float end = course.ResortActive ? ChairliftMountain.RunLength : AlpineCourse.Cycle;
        Vector3 support = course.At(course.Center(end),end);
        Vector3 shift = course.ResortActive ? -ChairliftMountain.SectionStep : new Vector3(0,AlpineCourse.MeanGrade*end,-end);
        void Frame(Vector3 at, float dt, bool snap) => orbit.Frame(camera,course,at,ride,animals.Saddle,18,dt,snap);
        try {
            Frame(support,0,true);
            Vector3 rear = camera.transform.position;
            Vector3 forward = Vector3.forward;
            check(Vector3.Dot(rear-support,forward)<-4 && rear.y>support.y+2, "Elevated rear view for "+ride);
            orbit.Begin(Vector2.zero);
            orbit.Move(new Vector2(375,75),500);
            Frame(support,0,false);
            check(Vector3.Dot(camera.transform.position-support,forward)>2 && orbit.Pitch< -10, "Front view with vertical orbit for "+ride);
            orbit.Move(new Vector2(750,75),500);
            Frame(support,0,false);
            check(Mathf.Abs(orbit.Yaw)<.01f && Vector3.Dot(camera.transform.position-support,forward)<-2, "Full orbit for "+ride);
            orbit.Move(new Vector2(875,75),500);
            Frame(support,0,false);
            Vector3 eye = camera.transform.position;
            Quaternion look = camera.transform.rotation;
            Frame(support+shift,0,false);
            check(Vector3.Distance(camera.transform.position,eye+shift)<.015f && Quaternion.Angle(camera.transform.rotation,look)<.1f,
                "Held orbit crosses "+(course.ResortActive?"resort":"original")+" seam for "+ride);
            orbit.End();
            Frame(support,.50f,false);
            Frame(support,3f,false);
            check(Mathf.Abs(orbit.Yaw-60)<.01f && orbit.Pitch<0 && Vector3.Distance(camera.transform.position,eye)<.01f,
                "Released free look holds the chosen angle for "+ride);
            orbit.Reset();
            Frame(support,0,true);
            check(Vector3.Distance(camera.transform.position,rear)<.01f,"New run starts above and behind");
        } finally {
            camera.transform.SetPositionAndRotation(savedEye,savedRotation);
            camera.fieldOfView=savedFov;
        }
    }

    internal static void Shadows(Camera camera, MountainEncounters.Ride ride, Action<bool,string> check)
    {
        Material receiver = Resources.Load<Material>("SnowReceiver");
        check(receiver && receiver.IsKeywordEnabled("RIDE_SNOW_SHADOWS"),"Snow material receives silhouettes");
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
        var lit = LocalFeedbackCheck.Capture(camera,null,480,270);
        var atlas = camera.GetComponent<RideShadows>().Atlas;
        var previous = RenderTexture.active;
        var tex = new Texture2D(atlas.width,atlas.height,TextureFormat.RGBA32,false,true);
        try {
            RenderTexture.active=atlas;
            tex.ReadPixels(new Rect(0,0,atlas.width,atlas.height),0,0);
            var pixels=tex.GetPixels32();
            int[] counts=new int[4];
            for(int y=0;y<atlas.height;y++)for(int x=0;x<atlas.width;x++) {
                if(pixels[y*atlas.width+x].r>64)counts[x/RideShadows.TileSize]++;
            }
            check(counts[0]>30 && counts[1]>30 && counts[2]>30 && (ride==MountainEncounters.Ride.Both?counts[3]>30:counts[3]==0),
                "Visible rider, animal and sled mask pixels for "+ride+" = "+string.Join(", ",counts));
        } finally {
            RenderTexture.active=previous;
            UnityEngine.Object.DestroyImmediate(tex);
        }
        Color32[] plain;
        try {
            receiver.DisableKeyword("RIDE_SNOW_SHADOWS");
            plain=LocalFeedbackCheck.Capture(camera,null,480,270);
        } finally { receiver.EnableKeyword("RIDE_SNOW_SHADOWS"); }
        int darker=0;
        for(int i=0;i<lit.Length;i++)if(plain[i].r-lit[i].r>3 && plain[i].g-lit[i].g>3)darker++;
        check(darker>=8,"Projected shadow darkens visible snow for "+ride+" ("+darker+" pixels)");
    }
}

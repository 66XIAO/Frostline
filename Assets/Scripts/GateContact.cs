using System;
using System.Collections.Generic;
using UnityEngine;

// Sample the same posed meshes that will be drawn this frame, including skis, flippers and horns.
public sealed class GateContact
{
    sealed class Part {
        public Renderer mesh;
        public MountainEncounters.Ride owner;
        public Bounds last,now;
        public bool active,section;
        public Bounds local;
        public Matrix4x4 previousPose,pose;
    }
    readonly List<Part> parts=new List<Part>();
    bool sampled;
    public bool Centered {get;private set;}
    public bool HitShaft {get;private set;}
    public GateContact(Transform skier,MountainEncounters animals){
        // The tapered nose and rails can cross the pole diagonally. Keep their intervals
        // separate so the empty corners of a world-aligned box cannot brush a flag.
        var sled=animals.Sled.GetComponent<Renderer>();
        float[] stations={-2.71f,-2.15f,-1.4f,-.65f,.1f,.85f,1.62f,2.31f,2.80f};
        for(int i=1;i<stations.Length;i++){
            float near=stations[i-1],far=stations[i];
            float width=near>=2.31f?.65f:.91f;
            parts.Add(new Part{mesh=sled,owner=MountainEncounters.Ride.Both,section=true,
                local=new Bounds(new Vector3(0,.40f,(near+far)*.5f),new Vector3(2*width,.90f,far-near))});
        }
        Register(skier,MountainEncounters.Ride.None);
        Register(animals.AnimalRoot(0),MountainEncounters.Ride.Penguin);
        Register(animals.AnimalRoot(1),MountainEncounters.Ride.Yeti);
    }
    void Register(Transform root,MountainEncounters.Ride owner){
        foreach(var mesh in root.GetComponentsInChildren<Renderer>(true))
            if(mesh.enabled) parts.Add(new Part{mesh=mesh,owner=owner});
    }
    public void Reset()=>sampled=false;

    // Intersect the time intervals for six separating planes of two boxes.
    static bool Clip(float a,float b,ref float enter,ref float exit){
        if(a>=0 && b>=0)return true;
        if(a<0 && b<0)return false;
        float t=a/(a-b);
        if(a<0)enter=Mathf.Max(enter,t);else exit=Mathf.Min(exit,t);
        return enter<=exit;
    }
    public static bool SweptOverlap(Bounds from,Bounds to,Bounds obstacle){
        Vector3 a=from.min,b=to.min,c=from.max,d=to.max,lo=obstacle.min,hi=obstacle.max;
        float enter=0,exit=1;
        for(int axis=0;axis<3;axis++)
            if(!Clip(c[axis]-lo[axis],d[axis]-lo[axis],ref enter,ref exit) ||
               !Clip(hi[axis]-a[axis],hi[axis]-b[axis],ref enter,ref exit))return false;
        return true;
    }
    static Vector3 Extents(Matrix4x4 m,Vector3 e)=>new Vector3(
        Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z,
        Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z,
        Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z);
    static float Project(Matrix4x4 m,Vector3 e,Vector3 axis)=>
        Mathf.Abs(Vector3.Dot(axis,m.GetColumn(0)))*e.x+Mathf.Abs(Vector3.Dot(axis,m.GetColumn(1)))*e.y+
        Mathf.Abs(Vector3.Dot(axis,m.GetColumn(2)))*e.z;
    static bool SledOverlap(Part part,Bounds target){
        float enter=0,exit=1;
        for(int i=0;i<6;i++){
            Vector3 axis=i<3?Vector3.zero:(Vector3)part.pose.GetColumn(i-3);
            if(i<3)axis[i]=1;
            float r=Vector3.Dot(target.extents,new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)));
            float d0=Vector3.Dot(part.last.center-target.center,axis),d1=Vector3.Dot(part.now.center-target.center,axis);
            float r0=r+Project(part.previousPose,part.local.extents,axis);
            float r1=r+Project(part.pose,part.local.extents,axis);
            if(!Clip(r0+d0,r1+d1,ref enter,ref exit)||!Clip(r0-d0,r1-d1,ref enter,ref exit))return false;
        }
        return true;
    }
    static bool Overlaps(Part part,Bounds target)=>SweptOverlap(part.last,part.now,target) && (!part.section || SledOverlap(part,target));
    bool ReleaseIfHit(Renderer pole){
        if(!pole.enabled)return false;
        Bounds target=pole.bounds;
        var shaft=target;
        var basePosition=pole.transform.position;
        shaft.center=new Vector3(basePosition.x,target.center.y,basePosition.z);
        shaft.size=new Vector3(.14f,target.size.y,.14f);
        var cloth=target;var lo=cloth.min;lo.y+=target.size.y*.63f;cloth.SetMinMax(lo,target.max);
        bool brushed=false;
        foreach(var part in parts){
            if(!part.active || !SweptOverlap(part.last,part.now,target))continue;
            if(Overlaps(part,shaft)){
                brushed=true;
                if(!part.mesh.name.StartsWith("RacePole")){HitShaft=true;break;}
            }else if(Overlaps(part,cloth))brushed=true;
        }
        if(brushed)pole.enabled=false;
        return brushed;
    }
    public void Update(List<AlpineCourse.Marker> markers,MountainEncounters.Ride ride,
                       float oldX,float oldZ,float x,float z,bool shifted,Action<bool> notify){
        // Include the approach frame before any visible part can reach a pole.
        int first=0;
        while(first<markers.Count && !WithinSweep(markers[first],oldZ,z))first++;
        if(first==markers.Count){Reset();return;}
        float back=z;
        foreach(var part in parts){
            bool wasActive=sampled && part.active && !shifted;
            part.active=part.mesh.gameObject.activeInHierarchy && (ride & part.owner)==part.owner;
            if(!part.active)continue;
            part.last=part.now;
            if(part.section){
                part.previousPose=part.pose;part.pose=part.mesh.localToWorldMatrix;
                if(!wasActive)part.previousPose=part.pose;
                part.now=new Bounds(part.pose.MultiplyPoint3x4(part.local.center),2*Extents(part.pose,part.local.extents));
            }else part.now=part.mesh.bounds;
            if(!wasActive)part.last=part.now;
            back=Mathf.Min(back,part.now.min.z);
        }
        sampled=true;
        for(int i=first;i<markers.Count;i++){
            var gate=markers[i];
            if(!WithinSweep(gate,oldZ,z))continue;
            HitShaft=Centered=false;
            bool hitLeft=ReleaseIfHit(gate.leftPole),hitRight=ReleaseIfHit(gate.rightPole);
            if(gate.used)continue;
            if(hitLeft || hitRight){gate.used=true;notify(true);continue;}
            if(oldZ<gate.z && z>=gate.z){
                float crossX=Mathf.Lerp(oldX,x,Mathf.InverseLerp(oldZ,z,gate.z));
                gate.crossed=Mathf.Abs(crossX-gate.x)<gate.width;
                gate.centered=Mathf.Abs(crossX-gate.x)<=.65f;
            }
            if(back>gate.z+.12f){gate.used=true;if(gate.crossed){Centered=gate.centered;notify(false);}}
        }
    }

    static bool WithinSweep(AlpineCourse.Marker gate,float oldZ,float z)=>
        gate.kind==AlpineCourse.Feature.Gate && oldZ<=gate.z+10 && z>=gate.z-10;
}

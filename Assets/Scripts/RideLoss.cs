using System.Collections.Generic;
using UnityEngine;

public sealed partial class DownhillRun
{
    readonly AnimalEscape[] escapes={new AnimalEscape(),new AnimalEscape()};
    SledWreck wreck;
    float wreckAge;
    long lossOrigin,lastMountPoseOrigin;
#if UNITY_EDITOR
    public int VisibleWreckPieces=>wreck!=null && wreck.Active?wreck.Count:0;
    public Vector3 WreckPiecePosition(int index)=>wreck.Position(index);
    public MountainEncounters.Ride EscapingAnimals=>(escapes[0].active?MountainEncounters.Ride.Penguin:MountainEncounters.Ride.None)
        |(escapes[1].active?MountainEncounters.Ride.Yeti:MountainEncounters.Ride.None);
#endif

    sealed class AnimalEscape {
        public bool active;
        public float age,vertical;
        public Vector3 position,motion;
        public Quaternion rotation;
    }

    void PlayRideLoss(MountainEncounters.Ride before,bool lostYeti){
        RebaseRideLoss();
        // A second fixed step can collide after a seam but before this frame's MountPose.
        Vector3 poseShift=RideLossShift(lastMountPoseOrigin);
        int index=lostYeti?1:0;
        var animal=encounters.AnimalRoot(index);
        var escape=escapes[index];
        escape.age=0;escape.active=true;escape.vertical=3.7f;
        escape.position=animal.position+poseShift;escape.rotation=animal.rotation;
        float side=x>course.Center(z)?-1:1;
        escape.motion=new Vector3(velocity.x+side*7,0,Mathf.Max(7,velocity.y*.86f));
        encounters.ReserveEscape(index,true);
        if(before==MountainEncounters.Ride.Both){
            var sled=encounters.Sled;
            if(wreck==null)wreck=new SledWreck(sled,transform);
            wreck.Begin(sled,new Vector3(velocity.x,0,velocity.y),poseShift);wreckAge=0;
            wake.Spray(sled.position+poseShift,30,steer);
        }
    }

    void TickRideLoss(float dt){
        RebaseRideLoss();
        lastMountPoseOrigin=origin;
        for(int i=0;i<escapes.Length;i++){
            var escape=escapes[i];
            if(!escape.active)continue;
            var animal=encounters.AnimalRoot(i);
            bool remounted=encounters.Has((MountainEncounters.Ride)(i+1));
            escape.age+=dt;
            if(escape.age>=1.18f || remounted){
                EndEscape(i);
                continue;
            }
            escape.vertical-=17*dt;
            escape.position+=(escape.motion+Vector3.up*escape.vertical)*dt;
            float ground=course.SnowHeight(escape.position.x,escape.position.z)+.08f;
            bool hopping=escape.position.y>ground+.05f;
            if(escape.position.y<=ground){escape.position.y=ground;escape.vertical=0;}
            var facing=SnowSupport.Orientation(course,new Vector3(escape.position.x,ground,escape.position.z),
                Mathf.Atan2(escape.motion.x,escape.motion.z)*Mathf.Rad2Deg);
            float cry=Mathf.Sin(Mathf.PI*Mathf.Clamp01(escape.age/.30f));
            animal.SetPositionAndRotation(escape.position,Quaternion.Slerp(escape.rotation,facing,
                Mathf.SmoothStep(0,1,escape.age/.30f))*Quaternion.Euler(-20*cry,0,0));
            encounters.SampleEscape(i,hopping);
            animal.localScale=Vector3.one*(1-Mathf.SmoothStep(0,1,(escape.age-.87f)/.31f));
        }
        if(wreck==null || !wreck.Active)return;
        wreckAge+=dt;
        if(wreckAge>=2.1f)wreck.Stop();
        else wreck.Step(dt,wreckAge,course);
    }

    void EndEscape(int index){
        escapes[index].active=false;
        encounters.ReserveEscape(index,false);
        var animal=encounters.AnimalRoot(index);
        animal.localScale=Vector3.one;
        if(!encounters.Has((MountainEncounters.Ride)(index+1)))animal.gameObject.SetActive(false);
    }
    void ResetRideLoss(){
        for(int i=0;i<escapes.Length;i++)if(escapes[i].active)EndEscape(i);
        wreck?.Stop();lossOrigin=lastMountPoseOrigin=origin;
    }
    Vector3 RideLossShift(long previous){
        float dz=previous-origin;
        return course.ResortActive?ChairliftMountain.SectionStep*(dz/ChairliftMountain.RunLength)
            :new Vector3(0,-AlpineCourse.MeanGrade*dz,dz);
    }
    void RebaseRideLoss(){
        if(lossOrigin==origin)return;
        Vector3 shift=RideLossShift(lossOrigin);
        foreach(var escape in escapes)if(escape.active)escape.position+=shift;
        if(wreck!=null && wreck.Active)wreck.Shift(shift);
        lossOrigin=origin;
    }

    // Keep the original paint, geometry and local joint positions from the RidingKit catalogue.
    sealed class SledWreck {
        static readonly string[] Names={"Left runner","Right runner","Left rail","Right rail",
            "Rear bench","Middle bench","Front bench","Tail plank","Deck plank","Bow plank","Nose plank"};
        readonly Transform root;
        readonly Material material;
        static readonly int FadeId=Shader.PropertyToID("_WreckVisibility");
        readonly Piece[] pieces;
        public bool Active=>root.gameObject.activeSelf;
        public int Count=>pieces.Length;
        public Vector3 Position(int index)=>pieces[index].part.position;
        public void Shift(Vector3 shift){
            foreach(var piece in pieces)piece.part.position+=shift;
        }
        sealed class Piece {
            public Transform part;
            public Mesh mesh;
            public Vector3 centre,velocity,spin;
            public float thickness;
            public bool settled;
        }

        public SledWreck(Transform sled,Transform parent){
            root=new GameObject("Broken rescue sled").transform;root.SetParent(parent,false);
            var model=sled.GetComponent<MeshFilter>().sharedMesh;
            var vertices=model.vertices;var normals=model.normals;var colors=model.colors32;
            // Basis witnesses in the catalogue importer put these four painted joints in game metres.
            Color32 Paint(Vector3 joint){
                int closest=0;
                for(int i=1;i<vertices.Length;i++)
                    if((vertices[i]-joint).sqrMagnitude<(vertices[closest]-joint).sqrMagnitude)closest=i;
                return colors[closest];
            }
            var hull=Paint(new Vector3(-.85f,.35f,-2.15f));
            var rail=Paint(new Vector3(-.84f,.73f,-1.7f));
            var pad=Paint(new Vector3(-.495f,.52f,-1.875f));
            var trim=Paint(new Vector3(-.49f,.745f,-1.91f));
            var groups=new List<int>[Names.Length];
            for(int i=0;i<groups.Length;i++)groups[i]=new List<int>();
            var indices=model.triangles;
            for(int i=0;i<indices.Length;i+=3){
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                Vector3 centre=(vertices[a]+vertices[b]+vertices[c])/3;
                int side=centre.x<0?0:1,part=side;
                if(colors[a].Equals(hull))part=centre.z< -2.16f?7:centre.z<1.63f?8:centre.z<2.32f?9:10;
                else if(colors[a].Equals(rail))part=2+side;
                else if(colors[a].Equals(pad) || colors[a].Equals(trim))part=centre.z<-.78f?4:centre.z<.66f?5:6;
                groups[part].Add(a);groups[part].Add(b);groups[part].Add(c);
            }
            material=new Material(sled.GetComponent<MeshRenderer>().sharedMaterial){name="Rescue sled fragments"};
            material.EnableKeyword("FROSTLINE_WRECK");
            var fragments=new List<Piece>();
            for(int i=0;i<groups.Length;i++){
                var group=groups[i];
                if(group.Count==0)continue;
                var points=new Vector3[group.Count];var shading=new Vector3[group.Count];
                var paint=new Color32[group.Count];var triangles=new int[group.Count];
                var bounds=new Bounds(vertices[group[0]],Vector3.zero);
                for(int j=0;j<group.Count;j++)bounds.Encapsulate(vertices[group[j]]);
                for(int j=0;j<group.Count;j++){
                    int k=group[j];points[j]=vertices[k]-bounds.center;shading[j]=normals[k];
                    paint[j]=colors[k];triangles[j]=j;
                }
                var mesh=new Mesh{name=Names[i],indexFormat=group.Count>65535?
                    UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16,
                    vertices=points,normals=shading,colors32=paint,triangles=triangles};
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                var obj=new GameObject(Names[i]);obj.transform.SetParent(root,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=material;
                fragments.Add(new Piece{part=obj.transform,mesh=mesh,centre=bounds.center,thickness=bounds.extents.y});
            }
            pieces=fragments.ToArray();
            Stop();
        }

        public void Begin(Transform sled,Vector3 carry,Vector3 poseShift){
            root.gameObject.SetActive(true);
            material.SetFloat(FadeId,1);
            for(int i=0;i<pieces.Length;i++){
                var p=pieces[i];
                float side=i%2==0?-1:1;
                p.part.SetPositionAndRotation(sled.TransformPoint(p.centre)+poseShift,sled.rotation);
                p.part.localScale=Vector3.one;p.settled=false;
                p.velocity=carry*(.63f+.08f*(i%4))+sled.right*(side*(2.6f+i%3))
                    +Vector3.up*(2.5f+.48f*(i%5))+sled.forward*(p.centre.z*1.25f);
                p.spin=new Vector3(side*(65+13*i),side*(115+9*i),41+17*i);
            }
        }
        public void Step(float dt,float age,AlpineCourse course){
            float scale=1-Mathf.SmoothStep(0,1,(age-1.6f)/.5f);
            foreach(var p in pieces){
                if(!p.settled){
                    p.velocity.y-=16*dt;
                    Vector3 next=p.part.position+p.velocity*dt;
                    float surface=course.SnowHeight(next.x,next.z);
                    if(next.y<=surface+p.thickness && p.velocity.y<0){
                        next.y=surface+p.thickness;
                        p.part.rotation=SnowSupport.Orientation(course,new Vector3(next.x,surface,next.z),p.part.eulerAngles.y);
                        p.settled=true;
                    }else p.part.Rotate(p.spin*dt,Space.Self);
                    p.part.position=next;
                }
            }
            material.SetFloat(FadeId,scale);
        }
        public void Stop()=>root.gameObject.SetActive(false);
        public void Dispose(){
            foreach(var p in pieces)Object.Destroy(p.mesh);
            Object.Destroy(material);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

static class RiderBackImport
{
    public static void Bake(GameObject root,bool yeti)
    {
        var all=root.GetComponentsInChildren<Transform>(true);
        Transform Joint(string name)=>Array.Find(all,t=>t.name==name);
        string limb=yeti?"upperarm":"flipper";
        Vector3 left=Joint(limb+"_L").position,right=Joint(limb+"_R").position;
        var plane=new Plane((right-left).normalized,(right+left)*.5f);
        var bones=new List<Transform>();
        var vertices=new List<RiderSole.Vertex>();
        var section=new List<RiderBack.Segment>();
        foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(skin.name.StartsWith("Acc_") || skin.name.StartsWith("Prop_"))continue;
            var mesh=skin.sharedMesh;
            var coords=mesh.vertices;var tris=mesh.triangles;var weights=mesh.boneWeights;
            if(weights.Length==0)continue;
            var bind=mesh.bindposes;var joints=skin.bones;
            var ids=new Dictionary<int,int>();
            var dist=Array.ConvertAll(coords,p=>plane.GetDistanceToPoint(skin.transform.TransformPoint(p)));
            bool Trunk(int i){
                var bone=joints[weights[i].boneIndex0].name;
                return bone=="body" || bone=="spine" || bone=="hips" || bone=="chest" || bone=="tail";
            }
            int Vertex(int index){
                if(ids.TryGetValue(index,out int id))return id;
                var w=weights[index];
                RiderSole.Influence Bind(int j,float weight){
                    if(weight==0)return default;
                    int bone=bones.IndexOf(joints[j]);
                    if(bone<0){bone=bones.Count;bones.Add(joints[j]);}
                    return new RiderSole.Influence{bone=bone,weight=weight,offset=bind[j].MultiplyPoint3x4(coords[index])};
                }
                id=vertices.Count;ids.Add(index,id);
                vertices.Add(new RiderSole.Vertex{a=Bind(w.boneIndex0,w.weight0),b=Bind(w.boneIndex1,w.weight1),
                    c=Bind(w.boneIndex2,w.weight2),d=Bind(w.boneIndex3,w.weight3)});
                return id;
            }
            for(int i=0;i<tris.Length;i+=3){
                if(!Trunk(tris[i]) && !Trunk(tris[i+1]) && !Trunk(tris[i+2]))continue;
                var s=new RiderBack.Segment();int count=0;
                for(int j=0;j<3;j++){
                    int a=tris[i+j],b=tris[i+(j+1)%3];
                    if((dist[a]<0)==(dist[b]<0))continue;
                    var e=new RiderBack.Edge{a=Vertex(a),b=Vertex(b),t=dist[a]/(dist[a]-dist[b])};
                    if(count++==0)s.from=e;else s.to=e;
                }
                if(count==2)section.Add(s);
            }
        }
        if(section.Count==0)throw new InvalidOperationException("Missing saddle section on "+root.name);
        var back=root.AddComponent<RiderBack>();
        back.bones=bones.ToArray();back.vertices=vertices.ToArray();back.section=section.ToArray();
    }
}

using System.Collections.Generic;
using UnityEngine;

public sealed class SectorDetail : MonoBehaviour
{
    public sealed class Item {
        public Vector3 position,scale;
        public Quaternion rotation;
        public Mesh high,low;
        public MeshFilter filter;
    }
    Mesh terrain,distantMesh;
    List<Item> items;
    GameObject nearRoot,distantRoot;
    Material material;
    SnowPatch[] patches;
    public void AttachSnow(SnowPatch[] snow,Material receiver){
        patches=snow;
        foreach(var patch in patches)patch.Attach(transform,receiver);
    }

    public void Init(List<Item> models,Mesh combined,Material paint) {
        terrain=GetComponent<MeshFilter>().sharedMesh;
        distantMesh=combined;
        material=paint;
        items=models;
        distantRoot=new GameObject("Distant furniture");
        distantRoot.transform.SetParent(transform,false);
        distantRoot.AddComponent<MeshFilter>().sharedMesh=combined;
        distantRoot.AddComponent<MeshRenderer>().sharedMaterial=paint;
    }
    public void SetNear(bool close,float z) {
        if(close && !nearRoot) {
            nearRoot=new GameObject("Shared scenery");
            nearRoot.transform.SetParent(transform,false);
            foreach(var item in items) {
                var piece=new GameObject(item.high.name);
                piece.transform.SetParent(nearRoot.transform,false);
                piece.transform.localPosition=item.position;
                piece.transform.localRotation=item.rotation;
                piece.transform.localScale=item.scale;
                item.filter=piece.AddComponent<MeshFilter>();
                piece.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
        }
        if(nearRoot && nearRoot.activeSelf!=close)nearRoot.SetActive(close);
        if(distantRoot.activeSelf==close)distantRoot.SetActive(!close);
        float localZ=z-transform.position.z;
        foreach(var patch in patches)patch.Update(localZ);
        if(!close)return;
        foreach(var item in items) {
            Mesh desired=Mathf.Abs(item.position.z-localZ)<36?item.high:item.low;
            if(item.filter.sharedMesh!=desired)item.filter.sharedMesh=desired;
        }
    }
    void OnDestroy(){
        if(patches!=null)foreach(var patch in patches)patch.Dispose();
        Destroy(terrain);Destroy(distantMesh);
    }
}

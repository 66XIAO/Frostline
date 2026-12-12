using UnityEngine;

// The public art uses rigid joints and the same four footfall phases as the optional skins.
public sealed class TrailCompanion
{
    readonly bool bear;
    readonly Transform body,head;
    readonly Transform[] limbs;
    float bank, proneWeight;
    public Vector3 Seat => body.localPosition + Vector3.up * (bear ? 1.206f : .67f);
    public Transform[] Limbs => limbs;

    public TrailCompanion(bool isBear, Transform root, Material material) {
        bear=isBear;
        body=AlpineModels.Place(bear?"BearBody":"TrailBirdBody",material,root,Vector3.zero);
        head=AlpineModels.Place(bear?"BearHead":"TrailBirdHead",material,body,TrailCollection.Neck(bear));
        limbs=new Transform[bear?4:2];
        for(int i=0;i<limbs.Length;i++)
            limbs[i]=AlpineModels.Place(bear?"BearPaw":"BirdFin",material,root,Vector3.zero);
    }

    public void Animate(float clock,float phase,float dt,float edge,bool flight,bool seated,bool prone,
                        float tuck,float twist,float[] contacts) {
        float response=1-Mathf.Exp(-dt*14);
        bank=Mathf.Lerp(bank,edge*(bear?6:11),response);
        proneWeight=Mathf.MoveTowards(proneWeight,prone?1:0,dt*5);
        float bounce=bear&&!seated&&!flight?.052f*(1-Mathf.Cos(4*Mathf.PI*phase)):0;
        float offset=seated?(bear?.31f:.314f):bounce-(bear?.25f*proneWeight:0);
        body.localPosition=Vector3.up*offset;
        float tilt=seated?(bear?-46:-28):0;
        body.localRotation=Quaternion.Euler(tilt,twist*8,-bank);
        head.localRotation=Quaternion.Euler(-tilt*.96f+(flight?-7:2*Mathf.Sin(clock*4)),
            bank*1.36f,bank*.61f);
        for(int i=0;i<limbs.Length;i++){
            float s=(i&1)==0?-1:1;
            if(!bear) {
                float flap=(flight?33:6)*Mathf.Sin(clock*(flight?15:6));
                limbs[i].localPosition=new Vector3(s*.366f,.31f+offset,seated?-.15f:0);
                limbs[i].localRotation=Quaternion.Euler(0,s<0?180:0,flap-s*bank+7);
                continue;
            }
            float t=Mathf.Repeat(phase-contacts[i],1);
            float move=t<.29f?1-2*t/.29f:2*Mathf.SmoothStep(0,1,(t-.29f)/.71f)-1;
            float raise=t<.29f?0:.315f*Mathf.Sin((t-.29f)*Mathf.PI/.71f);
            float stride=flight || seated?0:1-proneWeight;
            float up=.171f+raise*stride+(flight && !seated?.16f+.13f*tuck:0);
            float z=(i<2?-.526f:.487f)+move*.32f*stride;
            limbs[i].localPosition=seated
                ? new Vector3(s*(i<2?.31f:.495f),i<2?.16f:.59f,i<2?.23f:-.06f)
                : new Vector3(s*(.373f+.165f*proneWeight),up,z);
            limbs[i].localRotation=Quaternion.Euler(-move*stride*27,0,s*proneWeight*32);
        }
    }
}

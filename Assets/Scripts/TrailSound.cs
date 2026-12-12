using System;
using UnityEngine;

// Small mono phrases and foley for a clean checkout. A supplied clip takes precedence per cue.
public static class TrailSound
{
    const int Rate=22050;
    static readonly int[] Notes={0,7,12,16,14,7,9,4,5,12,16,19,17,12,7,2};
    static float Wave(float hz,float seconds)=>Mathf.Sin(2*Mathf.PI*hz*seconds);
    static float Note(int semitone)=>146.8324f*Mathf.Pow(2,semitone/12f);

    public static AudioClip Create(string name) {
        int seed=0;
        foreach(char ch in name)seed=unchecked(seed*31+ch);
        var noise=new System.Random(seed);
        bool score=name=="Lodge" || name=="Window" || name=="Descent" || name=="Forest" ||
                   name=="AfterSnow" || name=="HighPass";
        bool loop=name=="Wind" || name=="Carve" || name=="Avalanche" || name=="Edge";
        bool chime=name=="Gate" || name.StartsWith("Ui") || name.EndsWith("Settle") ||
                   name.EndsWith("Penguin") || name.EndsWith("Sled");
        int count=score?Rate*8:loop?Rate*2:Rate/3;
        var samples=new float[count];
        float smooth=0,slow=0;
        int key=(seed&7)-3;
        float pitch=name=="Gate"?880:chime?520+(seed&255):92+(seed&95);
        for(int i=0;i<count;i++) {
            float t=i/(float)Rate;
            if(score) {
                int beat=(int)(t*2);
                float position=t-beat*.5f;
                float lead=Note(Notes[beat]+key+12);
                float bass=Note(Notes[beat/4*4]+key-12);
                float attack=Mathf.Min(1,position*50);
                samples[i]=attack*(.23f*Wave(lead,position)+.073f*Wave(lead*2,position))*Mathf.Exp(-8*position)
                    +.19f*Wave(bass,t%2)*Mathf.Sin(Mathf.PI*(t%2)/2);
                continue;
            }
            float white=2*(float)noise.NextDouble()-1;
            smooth+=.16f*(white-smooth);
            slow+=.031f*(white-slow);
            float envelope=Mathf.Min(1,Mathf.Min(i,count-1-i)/96f);
            if(loop) {
                float field=name=="Avalanche"?slow*2.85f:name=="Wind"?slow*1.5f:name=="Edge"?smooth:.52f*white;
                samples[i]=envelope*field*(.68f+.18f*Wave(.5f,t));
            }else{
                float sound=chime?.54f*Wave(pitch,t)+.24f*Wave(pitch*1.5f,t):
                    .69f*smooth+.36f*Wave(pitch*(1-.78f*t),t);
                samples[i]=envelope*sound*Mathf.Exp(-(chime?12:18)*t);
            }
        }
        var clip=AudioClip.Create(name,count,1,Rate,false);
        clip.SetData(samples,0);
        return clip;
    }
}
